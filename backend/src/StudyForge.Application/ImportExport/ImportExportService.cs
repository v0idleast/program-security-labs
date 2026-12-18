using System.Text;
using System.Text.RegularExpressions;
using StudyForge.Application.Abstractions;
using StudyForge.Application.Cards;
using StudyForge.Application.Decks;
using StudyForge.Application.Documents;
using StudyForge.Application.Exceptions;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.ImportExport;

/// <summary>Takes the signed-in student's own decks out of StudyForge as files, and brings files in.</summary>
/// <remarks>
/// Importing skips wrong and repeated records and saves all others in one transaction. A file that cannot be read as a whole, or has
/// nothing new in it, changes nothing.
/// </remarks>
public sealed partial class ImportExportService(
    IDeckRepository decks,
    ICardRepository cards,
    IEnumerable<IDeckExporter> exporters,
    IEnumerable<IDeckImporter> importers,
    ICurrentUser currentUser,
    IClock clock)
{
    /// <summary>Largest file that can be imported.</summary>
    public const int MaxFileBytes = 5 * 1024 * 1024;

    /// <summary>Shown for larger files.</summary>
    public const string TooLargeMessage = "The file is larger than 5 MB.";

    private const int ShownProblems = 50;
    private const int ShownCards = 3;

    /// <summary>Writes one of the caller's decks to a file: every card that is not rejected, without learning progress.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    public async Task<ExportedFile> ExportAsync(Guid deckId, DeckFileFormat format, CancellationToken cancellationToken)
    {
        var deck = await DeckService.GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);
        var content = (await cards.ListByDeckAsync(deck.Id, null, cancellationToken))
            .Where(c => c.Status != CardStatus.Rejected)
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)
            .ToList();
        var exporter = exporters.Single(e => e.Format == format);
        return new ExportedFile(
            $"{FileNameSanitizer.Sanitize(deck.Title, fallback: "deck")}.{exporter.Extension}", exporter.ContentType, exporter.Export(deck, content, clock.UtcNow));
    }

    /// <summary>Imports cards from a file into a new deck or one of the caller's own, or only checks what would happen.</summary>
    /// <exception cref="EntityNotFoundException">No such deck of the caller.</exception>
    /// <exception cref="InvalidStateTransitionException">The deck is archived.</exception>
    /// <exception cref="RequestValidationException">The file cannot be read, or there is nothing new to import.</exception>
    public async Task<ImportResultDto> ImportAsync(ImportRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Deck? existing = null;
        if (request.DeckId is { } deckId)
        {
            existing = await DeckService.GetOwnedAsync(decks, currentUser.UserId, deckId, cancellationToken);
            existing.EnsureCardsCanBeChanged();
        }

        var file = await ReadAsync(request.File, cancellationToken);
        var now = clock.UtcNow;
        var deck = existing ?? Deck.Create(currentUser.UserId, TitleFor(request, file), file.Subject, file.Tags, now);
        var known = existing is null
            ? []
            : (await cards.ListByDeckAsync(deck.Id, null, cancellationToken)).Where(c => c.Status != CardStatus.Rejected).Select(KeyOf).ToHashSet();

        var (fresh, duplicates, problems) = Build(file, deck.Id, known, now);
        if (!request.DryRun)
        {
            if (fresh.Count == 0)
            {
                throw Invalid(problems.Count > 0 ? "None of the cards can be imported." : "There are no new cards in this file.");
            }

            if (existing is null)
            {
                decks.Add(deck);
            }

            fresh.ForEach(cards.Add);
            await decks.SaveChangesAsync(cancellationToken);
        }

        return new ImportResultDto(
            request.DryRun,
            request.DryRun && existing is null ? null : deck.Id,
            deck.Title,
            fresh.Count,
            fresh.Count(c => c.Status == CardStatus.Draft),
            duplicates,
            problems.Count,
            [.. problems.Take(ShownProblems)],
            [.. fresh.Take(ShownCards).Select(c => new ImportPreviewDto(c.Kind, c.Front, c.Back))]);
    }

    private static (List<Card> Fresh, int Duplicates, List<ImportProblemDto> Problems) Build(
        DeckFile file, Guid deckId, HashSet<string> known, DateTimeOffset now)
    {
        var fresh = new List<Card>();
        var problems = new List<ImportProblemDto>();
        var duplicates = 0;
        foreach (var record in file.Records)
        {
            try
            {
                // New cards are studied oldest first; slightly apart they keep the order of the file.
                var card = record.CreateCard(deckId, now.AddTicks(fresh.Count * TimeSpan.TicksPerMicrosecond));
                if (known.Add(KeyOf(card)))
                {
                    fresh.Add(card);
                }
                else
                {
                    duplicates++;
                }
            }
            catch (DomainValidationException e)
            {
                problems.Add(new ImportProblemDto(record.Position, record.Error ?? $"{e.Field}: {e.Message}"));
            }
        }

        return (fresh, duplicates, problems);
    }

    /// <summary>Two cards with equal keys have the same kind, front and back, apart from letter case and spacing.</summary>
    private static string KeyOf(Card card) => string.Join(
        '\n',
        new[] { card.Kind.ToString(), card.Front, card.Back }
            .Select(t => Spaces().Replace(t.Normalize(NormalizationForm.FormC), " ").Trim().ToUpperInvariant()));

    private static string TitleFor(ImportRequest request, DeckFile file)
    {
        if (!string.IsNullOrWhiteSpace(request.Title))
        {
            return request.Title;
        }

        if (!string.IsNullOrWhiteSpace(file.Title))
        {
            return file.Title;
        }

        var name = Path.GetFileNameWithoutExtension(FileNameSanitizer.Sanitize(request.File.FileName)).Trim();
        return name.Length == 0 ? "Imported deck" : name.Length <= Deck.TitleMaxLength ? name : name[..Deck.TitleMaxLength];
    }

    private async Task<DeckFile> ReadAsync(UploadedFile file, CancellationToken cancellationToken)
    {
        var importer = FileNameSanitizer.ExtensionOf(FileNameSanitizer.Sanitize(file.FileName)) switch
        {
            "json" => importers.Single(i => i.Format == DeckFileFormat.Json),
            "csv" => importers.Single(i => i.Format == DeckFileFormat.Csv),
            _ => throw Invalid("Choose a .json or .csv file."),
        };
        if (file.Length > MaxFileBytes)
        {
            throw Invalid(TooLargeMessage);
        }

        using var buffer = new MemoryStream();
        await file.Content.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length == 0)
        {
            throw Invalid("The file is empty.");
        }

        try
        {
            var content = importer.Read(buffer.ToArray());
            return content.Records.Count > 0 ? content : throw Invalid("There are no cards in this file.");
        }
        catch (DeckFileException e)
        {
            throw Invalid(e.Message);
        }
    }

    private static RequestValidationException Invalid(string message) =>
        new(new Dictionary<string, string[]> { ["file"] = [message] });

    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
