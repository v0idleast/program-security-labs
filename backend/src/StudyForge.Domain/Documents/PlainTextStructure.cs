using System.Text.RegularExpressions;

namespace StudyForge.Domain.Documents;

/// <summary>
/// Recovers headings and paragraphs from plain text (TXT files and pasted text). Paragraphs are
/// separated by blank lines. Headings are recognised in Markdown style (<c># Title</c>, or a line
/// underlined with <c>===</c>/<c>---</c>) and as a short stand-alone line without final punctuation
/// that is followed by more text (<c>Photosynthesis</c>, <c>2.1 Light reactions</c>, <c>ВСТУП</c>).
/// </summary>
public static partial class PlainTextStructure
{
    /// <summary>Longest line that can be taken for a heading without Markdown markers.</summary>
    public const int ImplicitHeadingMaxLength = 80;

    private const int ImplicitHeadingMaxWords = 12;

    /// <summary>Splits <paramref name="text"/> into heading and paragraph blocks in order.</summary>
    public static IReadOnlyList<TextBlock> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var paragraphs = BlankLines().Split(text.Replace("\r\n", "\n").Replace('\r', '\n'))
            .Select(p => p.Trim('\n'))
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .ToList();

        var blocks = new List<TextBlock>();
        for (var i = 0; i < paragraphs.Count; i++)
        {
            var hasFollowingText = i < paragraphs.Count - 1;
            AddParagraph(blocks, paragraphs[i], hasFollowingText);
        }

        return blocks;
    }

    private static void AddParagraph(List<TextBlock> blocks, string paragraph, bool hasFollowingText)
    {
        var lines = paragraph.Split('\n');
        var body = new List<string>();

        void FlushBody()
        {
            if (body.Count > 0)
            {
                blocks.Add(TextBlock.Paragraph(string.Join('\n', body)));
                body.Clear();
            }
        }

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            var markdown = MarkdownHeading().Match(line);
            if (markdown.Success)
            {
                FlushBody();
                blocks.Add(TextBlock.Heading(markdown.Groups["text"].Value, markdown.Groups["hashes"].Length));
            }
            else if (i + 1 < lines.Length && line.Length > 0 && Underline().Match(lines[i + 1].Trim()) is { Success: true } underline)
            {
                FlushBody();
                blocks.Add(TextBlock.Heading(line, underline.Value[0] == '=' ? 1 : 2));
                i++;
            }
            else
            {
                body.Add(lines[i]);
            }
        }

        // A paragraph that is a single short line followed by more text is most likely a heading.
        if (lines.Length == 1 && body.Count == 1 && hasFollowingText && LooksLikeHeading(body[0].Trim(), out var level))
        {
            blocks.Add(TextBlock.Heading(body[0].Trim(), level));
            return;
        }

        FlushBody();
    }

    /// <summary>A short line without final punctuation that starts with a capital letter or a section number.</summary>
    private static bool LooksLikeHeading(string line, out int level)
    {
        level = 1;
        if (line.Length is 0 or > ImplicitHeadingMaxLength
            || line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > ImplicitHeadingMaxWords
            || ".,;:!?…".Contains(line[^1])
            || BulletStart().IsMatch(line))
        {
            return false;
        }

        var numbered = SectionNumber().Match(line);
        if (numbered.Success)
        {
            level = numbered.Groups["number"].Value.TrimEnd('.').Split('.').Length;
            return char.IsLetter(line[numbered.Length]) && char.IsUpper(line[numbered.Length]);
        }

        return char.IsLetter(line[0]) && char.IsUpper(line[0]);
    }

    [GeneratedRegex(@"\n[ \t]*\n\s*")]
    private static partial Regex BlankLines();

    [GeneratedRegex(@"^(?<hashes>#{1,6})\s+(?<text>.+?)\s*#*$")]
    private static partial Regex MarkdownHeading();

    [GeneratedRegex(@"^(={3,}|-{3,})$")]
    private static partial Regex Underline();

    [GeneratedRegex(@"^(?<number>\d{1,2}(\.\d{1,2}){0,4}\.?)\s+")]
    private static partial Regex SectionNumber();

    [GeneratedRegex(@"^([-*•–—▪◦]|\p{L}\))\s")]
    private static partial Regex BulletStart();
}
