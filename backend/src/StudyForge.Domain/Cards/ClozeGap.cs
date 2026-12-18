namespace StudyForge.Domain.Cards;

/// <summary>One deletion of a cloze text, written as <c>{{c1::answer}}</c> or <c>{{c1::answer::hint}}</c>.</summary>
/// <param name="Number">Gap number (the <c>1</c> in <c>c1</c>).</param>
/// <param name="Answer">Hidden text the student has to recall.</param>
/// <param name="Hint">Optional hint shown in place of the gap.</param>
public sealed record ClozeGap(int Number, string Answer, string? Hint);
