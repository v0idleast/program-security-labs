using StudyForge.Domain.Cards;
using StudyForge.Domain.Exceptions;
using StudyForge.Domain.Generation;

namespace StudyForge.Domain.Tests.Generation;

public sealed class GenerationJobTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    private static GenerationJob NewJob(int count = 10) =>
        GenerationJob.Create(Guid.NewGuid(), Guid.NewGuid(), count, [CardKind.Basic, CardKind.Basic, CardKind.Cloze], RequestedGenerator.Auto, GenerationProvider.Ollama, "qwen3:8b", Now);

    private static GenerationJob InState(GenerationJobStatus status)
    {
        var job = NewJob();
        if (status is GenerationJobStatus.Queued)
        {
            return job;
        }

        job.Start(0, Now);
        switch (status)
        {
            case GenerationJobStatus.Succeeded:
                job.Complete(Now);
                break;
            case GenerationJobStatus.FallbackUsed:
                job.NoteFallback("x", true, Now);
                job.Complete(Now);
                break;
            case GenerationJobStatus.Failed:
                job.Fail("x", Now);
                break;
            case GenerationJobStatus.Cancelled:
                job.Cancel(Now);
                break;
        }

        return job;
    }

    [Fact]
    public void Create_QueuesTheJob_WithDistinctKinds()
    {
        var job = NewJob();

        job.Status.Should().Be(GenerationJobStatus.Queued);
        job.Kinds.Should().Equal(CardKind.Basic, CardKind.Cloze);
        job.IsActive.Should().BeTrue();
        job.RemainingCards.Should().Be(10);
    }

    [Fact]
    public void Create_RejectsBadInput()
    {
        FluentActions.Invoking(() => NewJob(0)).Should().Throw<DomainValidationException>().Which.Field.Should().Be("count");
        FluentActions.Invoking(() => GenerationJob.Create(Guid.NewGuid(), Guid.NewGuid(), 1, [], RequestedGenerator.Auto, GenerationProvider.Ollama, null, Now))
            .Should().Throw<DomainValidationException>().Which.Field.Should().Be("kinds");
        FluentActions.Invoking(() => GenerationJob.Create(Guid.Empty, Guid.NewGuid(), 1, [CardKind.Basic], RequestedGenerator.Auto, GenerationProvider.Ollama, null, Now))
            .Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Steps_AccumulateProgress_AndCompleteAsSucceeded()
    {
        var job = NewJob();
        job.Start(2, Now);
        job.RecordStep(4, 0, 1, 500, 300, Now);
        job.RecordStep(6, 0, 0, 400, 200, Now);

        job.Should().BeEquivalentTo(new { FirstPassage = 2, NextStep = 2, AiCards = 10, RuleCards = 0, DiscardedCards = 1, InputTokens = 900, OutputTokens = 500, RemainingCards = 0 });

        job.Complete(Now.AddMinutes(1));
        job.Status.Should().Be(GenerationJobStatus.Succeeded);
        job.FinishedAt.Should().Be(Now.AddMinutes(1));
        job.IsActive.Should().BeFalse();
    }

    [Fact]
    public void AFallback_IsRememberedWithItsFirstReason()
    {
        var job = InState(GenerationJobStatus.Running);
        job.NoteFallback("Bad answer.", stopAi: false, Now);
        job.AiStopped.Should().BeFalse();
        job.NoteFallback("Ollama is not running.", stopAi: true, Now);
        job.NoteFallback("Again.", stopAi: false, Now);

        job.AiStopped.Should().BeTrue();
        job.FallbackReason.Should().Be("Bad answer.");
        job.Complete(Now);
        job.Status.Should().Be(GenerationJobStatus.FallbackUsed);
    }

    [Fact]
    public void Requeue_KeepsProgressAndStartingPoint_AndCountsAttemptsOnlyWithoutProgress()
    {
        var job = NewJob();
        job.Start(3, Now);
        job.Requeue(Now);
        job.Start(0, Now.AddMinutes(1));
        job.Attempts.Should().Be(2);
        job.RecordStep(2, 0, 0, 0, 0, Now);
        job.Attempts.Should().Be(1);
        job.Requeue(Now);

        job.Should().BeEquivalentTo(new { Status = GenerationJobStatus.Queued, FirstPassage = 3, NextStep = 1, AiCards = 2 });
        job.StartedAt.Should().Be(Now);
    }

    [Fact]
    public void Fail_ShortensTheMessage()
    {
        var job = InState(GenerationJobStatus.Running);
        job.Fail(new string('x', 2000), Now);
        job.ErrorMessage.Should().HaveLength(GenerationJob.MessageMaxLength);
    }

    [Fact]
    public void EveryChange_RaisesTheConcurrencyVersion()
    {
        var job = NewJob();
        var versions = new List<int> { job.Version };
        job.Start(0, Now);
        versions.Add(job.Version);
        job.RecordStep(1, 0, 0, 0, 0, Now);
        versions.Add(job.Version);
        job.Cancel(Now);
        versions.Add(job.Version);
        versions.Should().OnlyHaveUniqueItems().And.BeInAscendingOrder();
    }

    [Theory]
    [InlineData(GenerationJobStatus.Running, "Start")]
    [InlineData(GenerationJobStatus.Queued, "Complete")]
    [InlineData(GenerationJobStatus.Queued, "RecordStep")]
    [InlineData(GenerationJobStatus.Queued, "Requeue")]
    [InlineData(GenerationJobStatus.Queued, "NoteFallback")]
    [InlineData(GenerationJobStatus.Succeeded, "Start")]
    [InlineData(GenerationJobStatus.Succeeded, "Cancel")]
    [InlineData(GenerationJobStatus.FallbackUsed, "Cancel")]
    [InlineData(GenerationJobStatus.Failed, "Cancel")]
    [InlineData(GenerationJobStatus.Cancelled, "Complete")]
    [InlineData(GenerationJobStatus.Cancelled, "Fail")]
    [InlineData(GenerationJobStatus.Cancelled, "RecordStep")]
    public void InvalidTransitions_Throw(GenerationJobStatus from, string action)
    {
        var job = InState(from);
        Action act = action switch
        {
            "Start" => () => job.Start(0, Now),
            "Complete" => () => job.Complete(Now),
            "RecordStep" => () => job.RecordStep(1, 0, 0, 0, 0, Now),
            "Requeue" => () => job.Requeue(Now),
            "NoteFallback" => () => job.NoteFallback("x", true, Now),
            "Fail" => () => job.Fail("x", Now),
            _ => () => job.Cancel(Now),
        };

        act.Should().Throw<InvalidStateTransitionException>().Which.Action.Should().Be(action);
        job.Status.Should().Be(from);
    }
}
