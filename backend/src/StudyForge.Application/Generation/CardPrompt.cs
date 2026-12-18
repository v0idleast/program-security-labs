namespace StudyForge.Application.Generation;

/// <summary>A prompt for a language model.</summary>
/// <param name="System">Instructions.</param>
/// <param name="User">Lecture text and task.</param>
/// <param name="Schema">JSON schema of the answer, with array sizes.</param>
/// <param name="Count">Number of cards asked for.</param>
public sealed record CardPrompt(string System, string User, System.Text.Json.Nodes.JsonObject Schema, int Count)
{
    /// <summary>Everything the model has to read.</summary>
    public string FullText => System + "\n" + User;
}
