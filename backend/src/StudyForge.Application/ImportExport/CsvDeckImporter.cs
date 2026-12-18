using System.Globalization;
using StudyForge.Application.Cards;
using StudyForge.Application.Documents;
using StudyForge.Domain.Cards;

namespace StudyForge.Application.ImportExport;

/// <summary>
/// Reads cards from a table whose first row names the columns. "question" is required; without "kind" a row is a question-and-answer
/// card; unknown columns are ignored. Accepts what spreadsheet programs save: other separators, UTF-16 and Windows-1251.
/// </summary>
public sealed class CsvDeckImporter : IDeckImporter
{
    /// <inheritdoc/>
    public DeckFileFormat Format => DeckFileFormat.Csv;

    /// <inheritdoc/>
    public DeckFile Read(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (!PlainTextDecoder.TryDecode(content, out var text))
        {
            throw new DeckFileException("The file is not readable text. Save the table as CSV (UTF-8).");
        }

        var rows = CsvTable.Parse(text);
        var header = rows.Count > 0 ? rows[0].Values : [];
        var columns = ColumnsOf(header);
        var isOwnFile = CsvColumns.All.All(columns.ContainsKey);
        return new DeckFile(
            null, null, [], [.. rows.Skip(1).Select(row => ReadRow(row.Values, columns, header.Count, isOwnFile, $"Row {row.Number}"))]);
    }

    private static Dictionary<string, int> ColumnsOf(IReadOnlyList<string> header)
    {
        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < header.Count; i++)
        {
            var name = header[i].Trim();
            if (name.Length > 0 && !columns.TryAdd(name, i))
            {
                throw new DeckFileException("Two columns have the same name in the first row.");
            }
        }

        return columns.ContainsKey(CsvColumns.Question)
            ? columns
            : throw new DeckFileException("There is no column “question”. The first row must name the columns: question, answer, …");
    }

    private static CardRecord ReadRow(IReadOnlyList<string> row, Dictionary<string, int> columns, int width, bool isOwnFile, string position)
    {
        var record = new CardRecord(position);
        if (row.Skip(width).Any(v => !string.IsNullOrWhiteSpace(v)))
        {
            return record with { Error = "The row has more values than there are columns. Put quotation marks around values that contain the separator." };
        }

        if (!CardKinds.TryParse(Value(CsvColumns.Kind), out var kind))
        {
            return record with { Error = CardKinds.Unknown(Value(CsvColumns.Kind)) };
        }

        return record with
        {
            Content = kind switch
            {
                CardKind.Basic => new BasicCardContent(Value(CsvColumns.Question)!, Value(CsvColumns.Answer)!),
                CardKind.Cloze => new ClozeCardContent(Value(CsvColumns.Question)!),
                _ => Choice(),
            },
            Explanation = Value(CsvColumns.Explanation),
            Status = Value(CsvColumns.Status),
            Origin = Value(CsvColumns.Origin),
            Provider = Value(CsvColumns.Provider),
            Model = Value(CsvColumns.Model),
        };

        string? Value(string column)
        {
            if (!columns.TryGetValue(column, out var index) || index >= row.Count)
            {
                return null;
            }

            // Only in our own files: elsewhere an apostrophe before a minus may belong to the text.
            return isOwnFile ? CsvFormulaGuard.Restore(row[index]) : row[index];
        }

        MultipleChoiceCardContent Choice()
        {
            // "correct" is the number of an option column; an empty column between options moves the later ones up.
            var filled = CsvColumns.Options.Where(o => !string.IsNullOrWhiteSpace(Value(o))).ToList();
            var correct = int.TryParse(Value(CsvColumns.Correct), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
                ? filled.IndexOf($"option{number}")
                : -1;
            return new MultipleChoiceCardContent(Value(CsvColumns.Question)!, [.. filled.Select(o => Value(o)!)], correct);
        }
    }
}
