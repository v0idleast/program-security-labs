using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Domain.Tests.Generation;

public sealed class CardSourceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private static BasicCard NewCard(CardOrigin origin) => BasicCard.Create(Guid.NewGuid(), origin, "Q?", "A", null, Now);

    [Fact]
    public void Provenance_SurvivesAcceptanceEditingAndReview()
    {
        var card = NewCard(CardOrigin.Ai);
        var chunk = Guid.NewGuid();
        card.SetSource(GenerationProvider.Ollama, "qwen3:8b", chunk);

        card.Accept(Now);
        card.Edit("Other?", "B", null, Now);
        card.RecordReview(30, false, Now);

        card.Should().BeEquivalentTo(new { Origin = CardOrigin.Ai, Provider = GenerationProvider.Ollama, Model = "qwen3:8b", ChunkId = chunk, Status = CardStatus.Mature });
    }

    [Fact]
    public void SetSource_WorksOnce_OnlyOnDrafts_AndMustMatchTheOrigin()
    {
        var ai = NewCard(CardOrigin.Ai);
        ai.Invoking(c => c.SetSource(GenerationProvider.RuleBased, null, null)).Should().Throw<ArgumentException>();
        ai.SetSource(GenerationProvider.Claude, "m", null);
        ai.Invoking(c => c.SetSource(GenerationProvider.Ollama, "x", null)).Should().Throw<InvalidStateTransitionException>();

        NewCard(CardOrigin.Rule).Invoking(c => c.SetSource(GenerationProvider.Ollama, "x", null)).Should().Throw<ArgumentException>();
        NewCard(CardOrigin.Manual).Invoking(c => c.SetSource(GenerationProvider.Ollama, "x", null)).Should().Throw<InvalidStateTransitionException>();
    }
}
