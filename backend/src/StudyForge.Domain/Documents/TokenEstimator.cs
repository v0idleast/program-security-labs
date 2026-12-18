namespace StudyForge.Domain.Documents;

/// <summary>
/// Cheap approximation of how many language-model tokens a text uses, so chunks can be sized
/// without a tokenizer. Latin text averages about 4 characters per token; Cyrillic and other
/// non-ASCII text is denser in tokens (about 2.5 characters per token).
/// </summary>
public static class TokenEstimator
{
    /// <summary>Estimated token count of <paramref name="text"/> (0 for empty text).</summary>
    public static int Estimate(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var ascii = 0;
        var other = 0;
        foreach (var c in text)
        {
            if (c < 128)
            {
                ascii++;
            }
            else
            {
                other++;
            }
        }

        return (int)Math.Ceiling((ascii / 4.0) + (other / 2.5));
    }
}
