using System.Text;

namespace StudyForge.Application.ImportExport;

/// <summary>Splits CSV text (RFC 4180) into rows, without blank ones. Columns may be separated by commas, semicolons or tabs.</summary>
internal static class CsvTable
{
    private static readonly char[] Separators = [',', ';', '\t'];

    /// <exception cref="DeckFileException">A quotation mark is never closed, or there are too many rows.</exception>
    public static List<CsvRow> Parse(string text)
    {
        var separator = SeparatorOf(text);
        var rows = new List<CsvRow>();
        var number = 0;
        var row = new List<string>();
        var value = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"')
                {
                    value.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    value.Append('"');
                    i++;
                }
                else
                {
                    quoted = false;
                }
            }
            else if (c == '"' && value.Length == 0)
            {
                quoted = true;
            }
            else if (c == separator)
            {
                EndValue();
            }
            else if (c is '\r' or '\n')
            {
                EndRow();
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                value.Append(c);
            }
        }

        if (quoted)
        {
            throw new DeckFileException("The file is not valid CSV: a quotation mark (\") is opened but never closed.");
        }

        if (value.Length > 0 || row.Count > 0)
        {
            EndRow();
        }

        return rows;

        void EndValue()
        {
            row.Add(value.ToString());
            value.Clear();
        }

        void EndRow()
        {
            EndValue();
            number++;
            if (!row.TrueForAll(string.IsNullOrWhiteSpace))
            {
                rows.Add(rows.Count <= DeckFile.MaxRecords ? new CsvRow(number, row) : throw DeckFile.TooMany());
            }

            row = [];
        }
    }

    /// <summary>The separator used most in the first line outside quotation marks.</summary>
    private static char SeparatorOf(string text)
    {
        var counts = new int[Separators.Length];
        var quoted = false;
        foreach (var c in text)
        {
            if (c == '"')
            {
                quoted = !quoted;
            }
            else if (!quoted && c is '\r' or '\n')
            {
                break;
            }
            else if (!quoted && Array.IndexOf(Separators, c) is >= 0 and var index)
            {
                counts[index]++;
            }
        }

        return Separators[Array.IndexOf(counts, counts.Max())];
    }
}
