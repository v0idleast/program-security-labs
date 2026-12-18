namespace StudyForge.Domain.Generation;

/// <summary>A term found by <see cref="DefinitionFinder"/> together with the sentence that introduces it.</summary>
/// <param name="Term">The term, exactly as written in the sentence.</param>
/// <param name="Body">What the term is; <c>null</c> when the sentence only names it ("… is called X").</param>
/// <param name="Sentence">The whole sentence.</param>
/// <param name="IsPlural">Whether an English question needs "are".</param>
public sealed record Definition(string Term, string? Body, string Sentence, bool IsPlural);
