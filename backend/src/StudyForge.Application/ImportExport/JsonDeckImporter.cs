using System.Text;
using System.Text.Json;
using StudyForge.Application.Cards;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.ImportExport;

/// <summary>Reads the JSON files that <see cref="JsonDeckExporter"/> writes.</summary>
public sealed class JsonDeckImporter : IDeckImporter
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly JsonDocumentOptions Options = new() { MaxDepth = 8 };

    /// <inheritdoc/>
    public DeckFileFormat Format => DeckFileFormat.Json;

    /// <inheritdoc/>
    public DeckFile Read(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        using var document = Parse(content);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || ValueOf(root, "format") is not { ValueKind: JsonValueKind.String } format
            || format.GetString() != JsonDeckFormat.Name)
        {
            throw new DeckFileException("This JSON file is not a StudyForge deck.");
        }

        if (ValueOf(root, "version") is not { ValueKind: JsonValueKind.Number } version || !version.TryGetInt32(out var number)
            || number != JsonDeckFormat.Version)
        {
            throw new DeckFileException($"This deck file has another version of the format; only version {JsonDeckFormat.Version} can be imported.");
        }

        if (ValueOf(root, "deck") is not { ValueKind: JsonValueKind.Object } deck || ValueOf(root, "cards") is not { ValueKind: JsonValueKind.Array } cards)
        {
            throw new DeckFileException("The file has no deck or no list of cards.");
        }

        if (cards.GetArrayLength() > DeckFile.MaxRecords)
        {
            throw DeckFile.TooMany();
        }

        try
        {
            return new DeckFile(TextOf(deck, "title"), TextOf(deck, "subject"), TextsOf(deck, "tags"), [.. cards.EnumerateArray().Select(ReadCard)]);
        }
        catch (FormatException e)
        {
            throw new DeckFileException($"The deck details cannot be read: {e.Message}");
        }
    }

    private static JsonDocument Parse(byte[] content)
    {
        try
        {
            var start = content is [0xEF, 0xBB, 0xBF, ..] ? 3 : 0;
            return JsonDocument.Parse(StrictUtf8.GetString(content, start, content.Length - start), Options);
        }
        catch (DecoderFallbackException)
        {
            throw new DeckFileException("The file is not saved as UTF-8 text.");
        }
        catch (JsonException e)
        {
            throw new DeckFileException(e.LineNumber is { } line ? $"The file is not valid JSON (problem in line {line + 1})." : "The file is not valid JSON.");
        }
    }

    private static CardRecord ReadCard(JsonElement card, int index)
    {
        var record = new CardRecord($"Card {index + 1}");
        try
        {
            if (card.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("This is not a card.");
            }

            var kindName = TextOf(card, "kind") ?? throw new FormatException("“kind” is missing.");
            if (!CardKinds.TryParse(kindName, out var kind))
            {
                throw new FormatException(CardKinds.Unknown(kindName));
            }

            return record with
            {
                Content = kind switch
                {
                    CardKind.Basic => new BasicCardContent(TextOf(card, "question")!, TextOf(card, "answer")!),
                    CardKind.Cloze => new ClozeCardContent(TextOf(card, "text")!),
                    _ => new MultipleChoiceCardContent(TextOf(card, "question")!, TextsOf(card, "options"), IndexOf(card)),
                },
                Explanation = TextOf(card, "explanation"),
                Status = TextOf(card, "status"),
                Origin = TextOf(card, "origin"),
                Provider = TextOf(card, "provider"),
                Model = TextOf(card, "model"),
            };
        }
        catch (FormatException e)
        {
            return record with { Error = e.Message };
        }
    }

    private static JsonElement? ValueOf(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value : null;

    private static string? TextOf(JsonElement element, string name) => ValueOf(element, name) is { } value ? Text(value, name) : null;

    private static string Text(JsonElement value, string name)
    {
        try
        {
            return value.ValueKind == JsonValueKind.String ? value.GetString()! : throw new FormatException($"“{name}” must be text.");
        }
        catch (InvalidOperationException)
        {
            throw new FormatException($"“{name}” contains broken characters."); // e.g. half of a surrogate pair
        }
    }

    private static List<string> TextsOf(JsonElement element, string name) => ValueOf(element, name) switch
    {
        null => [],
        { ValueKind: JsonValueKind.Array } list => [.. list.EnumerateArray().Select(v => Text(v, name))],
        _ => throw new FormatException($"“{name}” must be a list of texts."),
    };

    /// <summary>Anything but a whole number becomes -1, which the card refuses.</summary>
    private static int IndexOf(JsonElement card) =>
        ValueOf(card, "correctIndex") is { ValueKind: JsonValueKind.Number } value && value.TryGetInt32(out var index) ? index : -1;
}
