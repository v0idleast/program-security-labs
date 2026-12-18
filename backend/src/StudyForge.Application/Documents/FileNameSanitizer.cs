using System.Text;

namespace StudyForge.Application.Documents;

/// <summary>
/// Makes a user-supplied file name safe to store and display: no directory part, no control,
/// bidirectional-override or reserved characters, collapsed spaces, at most 255 characters with
/// the extension kept. The result is only a display name; files are stored under server keys.
/// </summary>
public static class FileNameSanitizer
{
    /// <summary>Maximum length of a sanitised name.</summary>
    public const int MaxLength = 255;

    private const string Reserved = "<>:\"/\\|?*";

    /// <summary>Returns the cleaned name, or <paramref name="fallback"/> when nothing usable is left.</summary>
    public static string Sanitize(string? fileName, string fallback = "document")
    {
        var name = (fileName ?? string.Empty).Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..].Normalize(NormalizationForm.FormC);

        var cleaned = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            if (char.IsControl(c) || Reserved.Contains(c) || IsBidiControl(c))
            {
                continue;
            }

            cleaned.Append(char.IsWhiteSpace(c) ? ' ' : c);
        }

        var result = string.Join(' ', cleaned.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');
        if (result.Length == 0 || result.All(c => c == '.'))
        {
            return fallback;
        }

        if (result.Length <= MaxLength)
        {
            return result;
        }

        var extension = Path.GetExtension(result);
        if (extension.Length is 0 or > 10)
        {
            return result[..MaxLength].TrimEnd();
        }

        return result[..(MaxLength - extension.Length)].TrimEnd() + extension;
    }

    /// <summary>Extension of a name in lower case without the dot (<c>Lecture.PDF</c> → <c>pdf</c>), or empty.</summary>
    public static string ExtensionOf(string fileName) =>
        Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

    private static bool IsBidiControl(char c) =>
        c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069' or '\u200E' or '\u200F' or '\u061C' or '\uFEFF' or '\u200B';
}
