using StudyForge.Domain.Cards;

namespace StudyForge.Domain.Generation;

/// <summary>
/// Spreads the requested cards over the passages and card kinds. Every step asks for one kind from one passage;
/// the sequence of (passage, kind) pairs depends only on the constructor arguments, so a restarted job simply
/// continues at its step number. A few extra steps make up for cards that were dropped as invalid or duplicate.
/// </summary>
public sealed class GenerationPlan
{
    private const int PreferredCardsPerStep = 3;
    private const int TokensPerCard = 20;

    private readonly List<(int Passage, CardKind Kind, int Repeat)> _pairs = [];
    private readonly IReadOnlyList<Passage> _passages;
    private readonly int _requested;
    private readonly int _plannedSteps;
    private readonly int _maxCardsPerStep;

    /// <summary>Builds the plan.</summary>
    /// <param name="passages">Passages of the document (at least one).</param>
    /// <param name="kinds">Requested kinds (at least one).</param>
    /// <param name="requested">Requested number of cards.</param>
    /// <param name="firstPassage">Passage to start with; the plan continues cyclically from it, at even distances in a long document.</param>
    /// <param name="maxCardsPerStep">Most cards to ask for in one step.</param>
    public GenerationPlan(IReadOnlyList<Passage> passages, IReadOnlyList<CardKind> kinds, int requested, int firstPassage, int maxCardsPerStep)
    {
        ArgumentNullException.ThrowIfNull(passages);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentOutOfRangeException.ThrowIfZero(passages.Count);
        ArgumentOutOfRangeException.ThrowIfZero(kinds.Count);
        ArgumentOutOfRangeException.ThrowIfLessThan(requested, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCardsPerStep, 1);
        _passages = passages;
        _requested = requested;
        _maxCardsPerStep = maxCardsPerStep;

        // Enough steps to reach several passages and every kind, but not so many that each one reads a passage for a single card.
        var fewest = Ceiling(requested, maxCardsPerStep);
        var most = Math.Max(fewest, Ceiling(requested, Math.Min(PreferredCardsPerStep, maxCardsPerStep)));
        _plannedSteps = Math.Min(requested, Math.Max(Math.Min(kinds.Count, requested), Math.Clamp(passages.Count, fewest, most)));
        MaxSteps = _plannedSteps + Math.Max(1, Ceiling(_plannedSteps, 2));
        AddPairs(kinds, firstPassage);
    }

    /// <summary>Upper limit of steps, including the extra ones.</summary>
    public int MaxSteps { get; }

    /// <summary>The step with the given number, or <c>null</c> when nothing is left to do.</summary>
    /// <param name="index">Step number, from 0.</param>
    /// <param name="remaining">Cards still missing.</param>
    public GenerationStep? StepAt(int index, int remaining)
    {
        if (remaining <= 0 || index < 0 || index >= MaxSteps)
        {
            return null;
        }

        var (passage, kind, repeat) = _pairs[index];
        var share = index < _plannedSteps
            ? (_requested / _plannedSteps) + (index < _requested % _plannedSteps ? 1 : 0)
            : remaining;
        var supported = Math.Max(1, _passages[passage].TokenEstimate / TokensPerCard);
        return new GenerationStep(passage, kind, Math.Min(Math.Min(share, remaining), Math.Min(supported, _maxCardsPerStep)), repeat);
    }

    private static int Ceiling(int value, int divisor) => (value + divisor - 1) / divisor;

    /// <summary>
    /// How far behind the first passage a step reads. A document with more passages than steps is read at even distances, so the cards cover
    /// all of it and not only its beginning; the extra steps go in between. The next job starts one passage later and so meets other text.
    /// </summary>
    private int OffsetOf(int step)
    {
        if (_passages.Count <= _plannedSteps)
        {
            return step;
        }

        var distance = _passages.Count / _plannedSteps;
        return step < _plannedSteps
            ? (int)((long)step * _passages.Count / _plannedSteps)
            : (int)((long)(step - _plannedSteps) * _passages.Count / _plannedSteps) + Math.Max(1, distance / 2);
    }

    private void AddPairs(IReadOnlyList<CardKind> kinds, int firstPassage)
    {
        var pairUse = new Dictionary<(int, CardKind), int>();
        var kindUse = kinds.ToDictionary(k => k, _ => 0);
        for (var i = 0; i < MaxSteps; i++)
        {
            var passage = (firstPassage + OffsetOf(i)) % _passages.Count;
            var kind = kinds.MinBy(k => (pairUse.GetValueOrDefault((passage, k)), kindUse[k]));
            var repeat = pairUse.GetValueOrDefault((passage, kind));
            _pairs.Add((passage, kind, repeat));
            pairUse[(passage, kind)] = repeat + 1;
            kindUse[kind]++;
        }
    }
}
