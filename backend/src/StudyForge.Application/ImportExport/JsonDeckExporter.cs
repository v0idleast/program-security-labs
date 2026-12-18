using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Decks;

namespace StudyForge.Application.ImportExport;

/// <summary>Writes a deck as JSON: title, subject, tags and cards; no ids, owner, schedule, history or materials.</summary>
public sealed class JsonDeckExporter : IDeckExporter
{
    private static readonly JsonWriterOptions Options = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All), // readable Ukrainian instead of escape sequences
    };

    /// <inheritdoc/>
    public DeckFileFormat Format => DeckFileFormat.Json;

    /// <inheritdoc/>
    public string ContentType => "application/json";

    /// <inheritdoc/>
    public string Extension => "json";

    /// <inheritdoc/>
    public byte[] Export(Deck deck, IReadOnlyList<Card> cards, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(cards);
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer, Options))
        {
            json.WriteStartObject();
            json.WriteString("format", JsonDeckFormat.Name);
            json.WriteNumber("version", JsonDeckFormat.Version);
            json.WriteString("exportedAt", now);
            json.WriteStartObject("deck");
            json.WriteString("title", deck.Title);
            WriteOptional(json, "subject", deck.Subject);
            WriteList(json, "tags", deck.Tags);
            json.WriteEndObject();
            json.WriteStartArray("cards");
            foreach (var card in cards)
            {
                WriteCard(json, card);
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }

    private static void WriteCard(Utf8JsonWriter json, Card card)
    {
        json.WriteStartObject();
        json.WriteString("kind", card.Kind.ToString());
        switch (card)
        {
            case BasicCard basic:
                json.WriteString("question", basic.Question);
                json.WriteString("answer", basic.Answer);
                break;
            case ClozeCard cloze:
                json.WriteString("text", cloze.Text);
                break;
            case MultipleChoiceCard choice:
                json.WriteString("question", choice.Question);
                WriteList(json, "options", choice.Options);
                json.WriteNumber("correctIndex", choice.CorrectIndex);
                break;
            default:
                throw new NotSupportedException($"Card type {card.GetType().Name} cannot be exported.");
        }

        WriteOptional(json, "explanation", card.Explanation);
        json.WriteString("status", CardRecord.StatusToExport(card).ToString());
        json.WriteString("origin", card.Origin.ToString());
        WriteOptional(json, "provider", card.Provider?.ToString());
        WriteOptional(json, "model", card.Model);
        json.WriteEndObject();
    }

    private static void WriteOptional(Utf8JsonWriter json, string name, string? value)
    {
        if (value is not null)
        {
            json.WriteString(name, value);
        }
    }

    private static void WriteList(Utf8JsonWriter json, string name, IEnumerable<string> values)
    {
        json.WriteStartArray(name);
        foreach (var value in values)
        {
            json.WriteStringValue(value);
        }

        json.WriteEndArray();
    }
}
