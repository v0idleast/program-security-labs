namespace StudyForge.Domain.Quizzes;

/// <summary>Chooses the cards of a quiz at random, preferring the ones the student finds hard.</summary>
/// <param name="random">Source of randomness; a seeded one makes the quiz reproducible.</param>
public sealed class QuizBuilder(Random random)
{
    /// <summary>
    /// Returns up to <paramref name="count"/> questions in random order, at most one per card. Cards that are not
    /// reviewable (draft, rejected, suspended) are left out; with too few cards the quiz is shorter.
    /// </summary>
    public IReadOnlyList<QuizQuestion> Build(IEnumerable<QuizCandidate> candidates, int count)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

        // Weighted sampling without replacement (Efraimidis–Spirakis): the highest u^(1/weight) win.
        var chosen = candidates
            .Where(c => c.Card.IsReviewable)
            .Select(c => (c.Card, Key: Math.Pow(random.NextDouble(), 1 / c.Weight)))
            .OrderByDescending(c => c.Key)
            .Take(count)
            .Select(c => c.Card)
            .ToArray();

        random.Shuffle(chosen); // otherwise the hardest cards would tend to come first
        return [.. chosen.Select(card => card.CreateQuizQuestion(random))];
    }
}
