using System.Globalization;
using System.Text;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;

namespace StudyForge.Application.ImportExport;

/// <summary>
/// Writes the cards of a deck as a table (RFC 4180: commas, every value quoted). UTF-8 with a byte order mark, without which Excel
/// shows Ukrainian text as garbage.
/// </summary>
public sealed class CsvDeckExporter : IDeckExporter
{
    /// <inheritdoc/>
    public DeckFileFormat Format => DeckFileFormat.Csv;

    /// <inheritdoc/>
    public string ContentType => "text/csv; charset=utf-8";

    /// <inheritdoc/>
    public string Extension => "csv";

    /// <inheritdoc/>
    public byte[] Export(Deck deck, IReadOnlyList<Card> cards, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var text = new StringBuilder();
        AppendRow(text, CsvColumns.All);
        foreach (var card in cards)
        {
            var values = ValuesOf(card);
            AppendRow(text, CsvColumns.All.Select(column => CsvFormulaGuard.Protect(values.GetValueOrDefault(column) ?? string.Empty)));
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text.ToString())];
    }

    private static Dictionary<string, string?> ValuesOf(Card card)
    {
        var values = new Dictionary<string, string?>
        {
            [CsvColumns.Kind] = card.Kind.ToString(),
            [CsvColumns.Explanation] = card.Explanation,
            [CsvColumns.Status] = CardRecord.StatusToExport(card).ToString(),
            [CsvColumns.Origin] = card.Origin.ToString(),
            [CsvColumns.Provider] = card.Provider?.ToString(),
            [CsvColumns.Model] = card.Model,
        };
        switch (card)
        {
            case BasicCard basic:
                values[CsvColumns.Question] = basic.Question;
                values[CsvColumns.Answer] = basic.Answer;
                break;
            case ClozeCard cloze:
                values[CsvColumns.Question] = cloze.Text;
                break;
            case MultipleChoiceCard choice:
                values[CsvColumns.Question] = choice.Question;
                values[CsvColumns.Correct] = (choice.CorrectIndex + 1).ToString(CultureInfo.InvariantCulture);
                for (var i = 0; i < choice.Options.Count; i++)
                {
                    values[CsvColumns.Options[i]] = choice.Options[i];
                }

                break;
            default:
                throw new NotSupportedException($"Card type {card.GetType().Name} cannot be exported.");
        }

        return values;
    }

    private static void AppendRow(StringBuilder text, IEnumerable<string> values) =>
        text.AppendJoin(',', values.Select(v => $"\"{v.Replace("\"", "\"\"", StringComparison.Ordinal)}\"")).Append("\r\n");
}
