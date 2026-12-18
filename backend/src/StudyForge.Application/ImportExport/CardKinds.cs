using StudyForge.Domain.Cards;

namespace StudyForge.Application.ImportExport;

/// <summary>Reads the kind of a card from a file.</summary>
internal static class CardKinds
{
    /// <summary>Understands "MultipleChoice" as well as "multiple choice"; nothing means a question-and-answer card.</summary>
    public static bool TryParse(string? text, out CardKind kind)
    {
        var name = new string([.. (text ?? string.Empty).Where(char.IsLetter)]);
        kind = CardKind.Basic;
        return string.IsNullOrWhiteSpace(text) || Enum.TryParse(name, ignoreCase: true, out kind);
    }

    /// <summary>Message for an unknown kind.</summary>
    public static string Unknown(string? text) =>
        $"Unknown card kind “{(text?.Length > 40 ? text[..40] + "…" : text)}”. Use Basic, Cloze or MultipleChoice.";
}
