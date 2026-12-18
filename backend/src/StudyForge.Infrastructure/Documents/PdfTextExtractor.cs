using System.Text.RegularExpressions;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;
using TextBlock = StudyForge.Domain.Documents.TextBlock;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.PageSegmenter;
using UglyToad.PdfPig.DocumentLayoutAnalysis.ReadingOrderDetector;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;
using UglyToad.PdfPig.Exceptions;

namespace StudyForge.Infrastructure.Documents;

/// <summary>
/// Reads the text layer of PDF files with PdfPig. Words are grouped into text blocks
/// (Docstrum layout analysis) and put in reading order, so two-column pages and slides read
/// correctly. A short block printed noticeably larger than the body text is taken as a heading;
/// bare page numbers are dropped. PDFs without a text layer (scans) are reported as such.
/// </summary>
public sealed partial class PdfTextExtractor(DocumentSettings settings) : ITextExtractor
{
    /// <summary>A block whose letters are at least this much larger than the body text is a heading candidate.</summary>
    private const double HeadingSizeRatio = 1.15;

    private const int HeadingMaxLength = 150;
    private const int HeadingMaxLines = 3;
    private const int MaxHeadingLevels = 3;

    /// <summary>Shown when the PDF has pages but no extractable text.</summary>
    public const string ScannedMessage =
        "This PDF has no text layer — it looks like a scanned document. Scanned PDFs are not supported yet; use a PDF with selectable text.";

    public DocumentFileType FileType => DocumentFileType.Pdf;

    public Task<ExtractedText> ExtractAsync(Stream content, CancellationToken cancellationToken)
    {
        try
        {
            using var pdf = PdfDocument.Open(content);
            if (pdf.NumberOfPages > settings.MaxPdfPages)
            {
                throw new DocumentExtractionException(
                    $"The PDF has {pdf.NumberOfPages} pages; at most {settings.MaxPdfPages} pages are supported. Split it into smaller parts.");
            }

            var raw = new List<RawBlock>();
            foreach (var page in pdf.GetPages())
            {
                cancellationToken.ThrowIfCancellationRequested();
                raw.AddRange(ReadPage(page));
            }

            if (raw.Count == 0)
            {
                throw new DocumentExtractionException(ScannedMessage);
            }

            return Task.FromResult(new ExtractedText(ToBlocks(raw), pdf.NumberOfPages));
        }
        catch (PdfDocumentEncryptedException ex)
        {
            throw new DocumentExtractionException("The PDF is password-protected. Remove the password and upload it again.", ex);
        }
        catch (Exception ex) when (ex is not (DocumentExtractionException or OperationCanceledException))
        {
            // PdfPig reports damaged files with many exception types (format, stack depth, index, …).
            throw new DocumentExtractionException("The PDF file is damaged or cannot be read.", ex);
        }
    }

    private static IEnumerable<RawBlock> ReadPage(Page page)
    {
        var words = page.GetWords(NearestNeighbourWordExtractor.Instance).Where(w => !string.IsNullOrWhiteSpace(w.Text)).ToList();
        if (words.Count == 0)
        {
            yield break;
        }

        var blocks = DocstrumBoundingBoxes.Instance.GetBlocks(words);
        foreach (var block in UnsupervisedReadingOrderDetector.Instance.Get(blocks))
        {
            var lines = block.TextLines.Select(l => l.Text).Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            var letters = block.TextLines.SelectMany(l => l.Words).SelectMany(w => w.Letters).Where(l => !string.IsNullOrWhiteSpace(l.Value)).ToList();
            if (lines.Count == 0 || letters.Count == 0)
            {
                continue;
            }

            var text = string.Join('\n', lines);
            if (PageNumber().IsMatch(text))
            {
                continue;
            }

            yield return new RawBlock(text, lines.Count, letters.Count, Median(letters.Select(l => l.PointSize)));
        }
    }

    /// <summary>Classifies blocks: larger-than-body short blocks are headings, levels by size (largest = 1).</summary>
    private static List<TextBlock> ToBlocks(List<RawBlock> raw)
    {
        var bodySize = WeightedMedian(raw);
        bool IsHeading(RawBlock b) =>
            bodySize > 0 && b.FontSize >= bodySize * HeadingSizeRatio && b.Text.Length <= HeadingMaxLength
            && b.LineCount <= HeadingMaxLines && b.Text.Any(char.IsLetter);

        var headingSizes = raw.Where(IsHeading).Select(b => Math.Round(b.FontSize)).Distinct().OrderByDescending(s => s).ToList();
        return [.. raw.Select(b => IsHeading(b)
            ? TextBlock.Heading(b.Text, Math.Min(headingSizes.IndexOf(Math.Round(b.FontSize)) + 1, MaxHeadingLevels))
            : TextBlock.Paragraph(b.Text))];
    }

    /// <summary>The font size most of the letters have: median of block sizes weighted by letter count.</summary>
    private static double WeightedMedian(List<RawBlock> raw)
    {
        var total = raw.Sum(b => b.LetterCount);
        var seen = 0;
        foreach (var block in raw.OrderBy(b => b.FontSize))
        {
            seen += block.LetterCount;
            if (seen * 2 >= total)
            {
                return block.FontSize;
            }
        }

        return 0;
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? 0 : sorted[sorted.Count / 2];
    }

    [GeneratedRegex(@"^\s*(\d{1,4}|[-–—]\s*\d{1,4}\s*[-–—]|(page|стор\.?|сторінка)\s*\d{1,4}(\s*(of|з|із)\s*\d{1,4})?)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex PageNumber();

    private sealed record RawBlock(string Text, int LineCount, int LetterCount, double FontSize);
}
