using System.IO.Compression;
using System.Text;

namespace StudyForge.Application.Tests.Documents;

/// <summary>Minimal byte-level samples of each format for validation tests.</summary>
internal static class TestFiles
{
    public static byte[] Pdf => Encoding.ASCII.GetBytes("%PDF-1.7\n1 0 obj << >> endobj\ntrailer << >>\n%%EOF");

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    /// <summary>A ZIP package with the given entries; by default the parts a Word document needs.</summary>
    public static byte[] Zip(params (string Name, string Content)[] entries)
    {
        if (entries.Length == 0)
        {
            entries =
            [
                ("[Content_Types].xml", "<Types><Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/></Types>"),
                ("word/document.xml", "<w:document/>"),
            ];
        }

        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return buffer.ToArray();
    }
}
