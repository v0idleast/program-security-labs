using System.Text.RegularExpressions;

namespace StudyForge.Application.ImportExport;

/// <summary>
/// Keeps spreadsheet programs from running card text as a formula: an apostrophe goes before =, +, - and @ where a cell can begin.
/// <see cref="Restore"/> takes exactly those apostrophes away again, so exported files come back unchanged.
/// </summary>
/// <remarks>
/// A cell begins at the start of the text, but also after a semicolon, tab or line break: with Ukrainian settings Excel separates
/// columns by semicolons and cuts a comma-separated file there, whatever the quotation marks say.
/// </remarks>
internal static partial class CsvFormulaGuard
{
    public static string Protect(string text) => Dangerous().Replace(text, "$0'");

    public static string Restore(string text) => Guarded().Replace(text, string.Empty);

    /// <summary>Where to insert: after the start of a cell (and any quotes, apostrophes or blanks), before the formula sign.</summary>
    [GeneratedRegex(@"(?<![^;\t\r\n])[ ""']*(?=[=+\-@＝＋－＠])", RegexOptions.CultureInvariant)]
    private static partial Regex Dangerous();

    /// <summary>The apostrophe in front of the sign, if it is in such a place. Looks ahead first, which keeps long runs of apostrophes cheap.</summary>
    [GeneratedRegex(@"'(?=[=+\-@＝＋－＠])(?<=(?<![^;\t\r\n])[ ""']*)", RegexOptions.CultureInvariant)]
    private static partial Regex Guarded();
}
