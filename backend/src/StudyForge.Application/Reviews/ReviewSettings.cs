using StudyForge.Domain.Reviews;

namespace StudyForge.Application.Reviews;

/// <summary>Review options from the <c>Review</c> configuration section.</summary>
public sealed class ReviewSettings
{
    /// <summary>Configuration section name.</summary>
    public const string SectionName = "Review";

    /// <summary>Scheduling algorithm (<c>Sm2</c> or <c>Leitner</c>).</summary>
    public ReviewSchedulerKind Scheduler { get; set; } = ReviewSchedulerKind.Sm2;

    /// <summary>How many never-reviewed cards a student starts per day of their own calendar.</summary>
    public int NewCardsPerDay { get; set; } = 20;

    /// <summary>Maximum number of already-learnt cards returned in one review queue.</summary>
    public int MaxDueCards { get; set; } = 200;
}
