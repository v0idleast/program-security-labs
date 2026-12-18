namespace StudyForge.Api.Monitoring;

/// <summary>Something the operator should look at.</summary>
/// <param name="Name">Short name of the indicator.</param>
/// <param name="Text">What was found and what is normal.</param>
public sealed record Alert(string Name, string Text);
