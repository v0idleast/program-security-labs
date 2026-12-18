using System.Text.Json;
using System.Text.RegularExpressions;
using StudyForge.Application.Cards;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Application.Generation;

/// <summary>
/// Reads the JSON answer of a language model. The answer is untrusted even though a schema was sent: every card
/// is checked against the card rules and against the passage it should come from; bad cards are dropped.
/// </summary>
public static partial class CardAnswerParser
{
    private const double MinAnswerGrounding = 0.5;
    private const double MinCardGrounding = 0.5;

    private static readonly JsonDocumentOptions Lenient = new() { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 16 };

    /// <summary>Reads at most <c>request.Count</c> cards; an unreadable answer gives an empty result.</summary>
    public static ParsedCards Parse(string answer, CardGenerationRequest request)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(request);
        using var document = ReadJson(answer);
        if (document is null || !TryGetCards(document.RootElement, out var items))
        {
            return new ParsedCards([], 0);
        }

        var cards = new List<GeneratedCard>();
        var discarded = 0;
        var source = WordSet.Of(request.Passage.Text);
        var index = 0;
        foreach (var item in items.EnumerateArray())
        {
            if (cards.Count == request.Count)
            {
                break;
            }

            var card = item.ValueKind == JsonValueKind.Object ? Read(item, request, source, request.Seed + index) : null;
            index++;
            if (card is null)
            {
                discarded++;
            }
            else
            {
                cards.Add(card);
            }
        }

        return new ParsedCards(cards, discarded);
    }

    private static JsonDocument? ReadJson(string answer)
    {
        // Some models wrap the JSON in a code fence or in text despite the schema.
        var start = answer.IndexOf('{', StringComparison.Ordinal);
        var end = answer.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            return null;
        }

        try
        {
            return JsonDocument.Parse(answer[start..(end + 1)], Lenient);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool TryGetCards(JsonElement root, out JsonElement items) =>
        root.TryGetProperty("cards", out items) && items.ValueKind == JsonValueKind.Array;

    private static GeneratedCard? Read(JsonElement item, CardGenerationRequest request, WordSet source, int seed)
    {
        var candidate = request.Kind switch
        {
            CardKind.Basic => ReadBasic(item),
            CardKind.Cloze => ReadCloze(item),
            _ => ReadMultipleChoice(item, seed),
        };
        if (candidate is not var (content, answer))
        {
            return null;
        }

        Card card;
        try
        {
            card = content.CreateCard(Guid.NewGuid(), CardOrigin.Ai, null, DateTimeOffset.UnixEpoch);
        }
        catch (DomainException)
        {
            return null;
        }

        var explanation = Text(item, "explanation");
        explanation = explanation is null || explanation.Length > Card.ExplanationMaxLength || IsSuspicious(explanation, request.Passage.Text) ? null : explanation;
        var text = card is ClozeCard ? card.Back : $"{card.Front} {card.Back}";
        if (IsSuspicious(AllText(content), request.Passage.Text) || !IsGrounded(text, answer, source, request.Passage.Text))
        {
            return null;
        }

        return new GeneratedCard(content, explanation, request.Passage.FindSource(text).ChunkId);
    }

    private static (CardContent Content, string Answer)? ReadBasic(JsonElement item) =>
        Text(item, "question") is { } question && Text(item, "answer") is { } answer && !SameText(question, answer)
            ? (new BasicCardContent(question, answer), answer)
            : null;

    private static (CardContent Content, string Answer)? ReadCloze(JsonElement item)
    {
        if (Text(item, "sentence") is not { } sentence || Text(item, "gap") is not { } gap
            || sentence.Contains("::", StringComparison.Ordinal) || sentence.AsSpan().ContainsAny('{', '}') || sentence.Contains("___", StringComparison.Ordinal))
        {
            return null;
        }

        // The gap must be a whole word (or words) that occurs exactly once; its case may differ.
        var matches = Regex.Matches(sentence, $@"(?<![\p{{L}}\p{{N}}]){Regex.Escape(gap)}(?![\p{{L}}\p{{N}}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        if (matches.Count != 1 || matches[0].Length > sentence.Length * 0.7)
        {
            return null;
        }

        var found = matches[0];
        return (new ClozeCardContent($"{sentence[..found.Index]}{{{{c1::{found.Value}}}}}{sentence[(found.Index + found.Length)..]}"), found.Value);
    }

    private static (CardContent Content, string Answer)? ReadMultipleChoice(JsonElement item, int seed)
    {
        if (Text(item, "question") is not { } question
            || !item.TryGetProperty("options", out var list) || list.ValueKind != JsonValueKind.Array
            || !item.TryGetProperty("correctIndex", out var position) || position.ValueKind != JsonValueKind.Number || !position.TryGetInt32(out var correct))
        {
            return null;
        }

        var options = list.EnumerateArray().Select(o => o.ValueKind == JsonValueKind.String ? Clean(o.GetString()) : null).ToList();
        if (options.Count < 3 || options.Exists(o => o is null) || correct < 0 || correct >= options.Count
            || options.Select(o => Comparable(o!)).Distinct().Count() != options.Count)
        {
            return null;
        }

        // Models favour the first positions, so the order is shuffled here.
        var answer = options[correct]!;
        var shuffled = options.Select(o => o!).ToArray();
        new Random(seed).Shuffle(shuffled);
        return (new MultipleChoiceCardContent(question, shuffled, Array.IndexOf(shuffled, answer)), answer);
    }

    /// <summary>Most words of the card and of its answer, and every number in the answer, must occur in the passage.</summary>
    private static bool IsGrounded(string card, string answer, WordSet source, string passage)
    {
        var answerWords = WordSet.Of(answer);
        if (answerWords.Count > 0 ? answerWords.CoveredBy(source) < MinAnswerGrounding : !passage.Contains(answer, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return WordSet.Of(card).CoveredBy(source) >= MinCardGrounding
            && answerWords.Numbers.All(n => passage.Contains(n, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Signs of a wrong language, of an injected instruction or of a card that makes no sense without the lecture.</summary>
    private static bool IsSuspicious(string text, string passage) =>
        (RussianLetter().IsMatch(text) && !RussianLetter().IsMatch(passage))
        || IsCyrillic(text) != IsCyrillic(passage) && !IsMostlySymbols(text)
        || UnwantedScript().IsMatch(text) && !UnwantedScript().IsMatch(passage)
        || Link().Matches(text).Any(m => !passage.Contains(m.Value, StringComparison.OrdinalIgnoreCase))
        || MentionsLecture().IsMatch(text);

    private static bool IsCyrillic(string text) => text.Count(c => c is >= '\u0400' and <= '\u04FF') * 2 > text.Count(char.IsLetter);

    private static bool IsMostlySymbols(string text) => text.Count(char.IsLetter) < 12;

    private static string AllText(CardContent content) => content switch
    {
        BasicCardContent b => $"{b.Question} {b.Answer}",
        ClozeCardContent c => c.Text,
        MultipleChoiceCardContent m => $"{m.Question} {string.Join(' ', m.Options)}",
        _ => string.Empty,
    };

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? Clean(value.GetString()) : null;

    private static string? Clean(string? text)
    {
        if (text is null)
        {
            return null;
        }

        var cleaned = Invisible().Replace(text, string.Empty).Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static bool SameText(string a, string b) => Comparable(a) == Comparable(b);

    private static string Comparable(string text) => Spaces().Replace(text, " ").Trim().TrimEnd('.', '?', '!').ToLowerInvariant();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[\p{Cf}\p{Co}\p{Cs}\uFFFD]|[\p{Cc}-[\n\t]]", RegexOptions.CultureInvariant)]
    private static partial Regex Invisible();

    [GeneratedRegex("[ыэёъ]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RussianLetter();

    [GeneratedRegex(@"[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}\p{IsHangulSyllables}]", RegexOptions.CultureInvariant)]
    private static partial Regex UnwantedScript();

    [GeneratedRegex(@"(?:https?://|www\.)\S+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Link();

    [GeneratedRegex(@"\b(?:according to|stated in|mentioned in|described in|as per) (?:the|this) (?:lecture|text|passage)|(?:the|this) (?:lecture|passage|text) (?:states|says|mentions|describes)|(?:згідно з|відповідно до|у|в) (?:цим |цій |цьому |цієї |цього )?(?:лекції|лекцією|тексті|текстом|тексту)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MentionsLecture();
}
