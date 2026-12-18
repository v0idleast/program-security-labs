using StudyForge.Domain.Cards;
using StudyForge.Domain.Reviews;

namespace StudyForge.Domain.Quizzes;

/// <summary>A card that may become a quiz question.</summary>
/// <param name="Card">The card.</param>
/// <param name="State">Its review history; <c>null</c> for a card that was never reviewed. Only read, never changed.</param>
public sealed record QuizCandidate(Card Card, ReviewState? State)
{
    /// <summary>
    /// How likely the card is to be picked, from 1 (new or well known) to 6: up to +2 for a low ease factor,
    /// +0.5 for every lapse (at most +2), and +1 when the last review was a lapse.
    /// </summary>
    public double Weight
    {
        get
        {
            if (State is null)
            {
                return 1;
            }

            const double initial = SchedulingState.InitialEaseFactor;
            var difficulty = Math.Clamp((initial - State.EaseFactor) / (initial - SchedulingState.MinEaseFactor), 0, 1) * 2;
            var lapses = Math.Min(State.Lapses * 0.5, 2);
            var justForgotten = State is { Lapses: > 0, Repetitions: 0 } ? 1 : 0;
            return 1 + difficulty + lapses + justForgotten;
        }
    }
}
