using StudyForge.Application.Cards;
using StudyForge.Application.Generation;
using StudyForge.Domain.Cards;
using StudyForge.Domain.Generation;

namespace StudyForge.Infrastructure.Generation;

/// <summary>
/// Makes cards from definitions found by fixed patterns; no AI involved. Deterministic, instant and always available.
/// It makes question-and-answer and fill-the-gap cards; a request for multiple choice gets gaps, because plausible
/// wrong options cannot be made by rules.
/// </summary>
public sealed class RuleBasedCardGenerator : ICardGenerator
{
    public Task<CardGenerationResult> GenerateAsync(CardGenerationRequest request, CancellationToken cancellationToken)
    {
        var basic = request.Kinds.Contains(CardKind.Basic);
        var cloze = request.Kinds.Any(k => k != CardKind.Basic);
        var cards = new List<GeneratedCard>();
        foreach (var section in request.Passage.Sections)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var definition in DefinitionFinder.Find(section.Text))
            {
                // Alternate the kinds when both are wanted; a sentence that only names a term suits a gap alone.
                var asQuestion = definition.Body is not null && basic && (!cloze || cards.Count % 2 == 0);
                if (asQuestion || cloze)
                {
                    cards.Add(new GeneratedCard(asQuestion ? Question(definition) : Gap(definition), null, section.ChunkId));
                }
            }
        }

        return Task.FromResult(new CardGenerationResult([.. cards.Where(IsValid)], GenerationProvider.RuleBased));
    }

    private static BasicCardContent Question(Definition definition)
    {
        var isCyrillic = definition.Term.Any(c => c is >= 'а' and <= 'я' or >= 'А' and <= 'Я' or 'і' or 'ї' or 'є' or 'ґ');
        var verb = isCyrillic ? "Що таке" : definition.IsPlural ? "What are" : "What is";
        var body = definition.Body!;
        return new BasicCardContent($"{verb} {definition.Term}?", char.ToUpperInvariant(body[0]) + body[1..]);
    }

    private static ClozeCardContent Gap(Definition definition)
    {
        var start = definition.Sentence.IndexOf(definition.Term, StringComparison.OrdinalIgnoreCase);
        var end = start + definition.Term.Length;
        return new ClozeCardContent($"{definition.Sentence[..start]}{{{{c1::{definition.Sentence[start..end]}}}}}{definition.Sentence[end..]}");
    }

    private static bool IsValid(GeneratedCard card)
    {
        try
        {
            card.Content.CreateCard(Guid.NewGuid(), CardOrigin.Rule, null, DateTimeOffset.UnixEpoch);
            return true;
        }
        catch (Domain.Exceptions.DomainException)
        {
            return false;
        }
    }
}
