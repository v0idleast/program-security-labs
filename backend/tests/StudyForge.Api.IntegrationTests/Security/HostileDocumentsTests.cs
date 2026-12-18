using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Text;
using StudyForge.Api.IntegrationTests.Decks;
using StudyForge.Api.IntegrationTests.Documents;
using StudyForge.Api.IntegrationTests.Infrastructure;
using StudyForge.Application.Documents;
using StudyForge.Domain.Documents;
using StudyForge.Infrastructure.Documents;

namespace StudyForge.Api.IntegrationTests.Security;

/// <summary>Small prepared files that ended or froze the whole server before documents were read in a process of their own.</summary>
public sealed class HostileDocumentsTests(StudyForgeApiFactory factory) : IClassFixture<StudyForgeApiFactory>
{
    private const string WordNamespace = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

    private static byte[] Docx(string body)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write("[Content_Types].xml", """
                <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Override PartName="/word/document.xml" ContentType="application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>
                """);
            Write("_rels/.rels", """
                <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="r" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/></Relationships>
                """);
            Write("word/document.xml", $"<w:document xmlns:w=\"{WordNamespace}\"><w:body>{body}</w:body></w:document>");

            void Write(string name, string content)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
                writer.Write(content.Trim());
            }
        }

        return buffer.ToArray();
    }

    /// <summary>A PDF from its objects; the first one is the catalogue.</summary>
    private static byte[] Pdf(IEnumerable<string> objects)
    {
        var text = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        foreach (var content in objects)
        {
            offsets.Add(text.Length);
            text.Append($"{offsets.Count} 0 obj\n{content}\nendobj\n");
        }

        var start = text.Length;
        text.Append($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        offsets.ForEach(o => text.Append($"{o:D10} 00000 n \n"));
        text.Append($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{start}\n%%EOF");
        return Encoding.Latin1.GetBytes(text.ToString());
    }

    private static string Stream(string content, string dictionary = "") => $"<< {dictionary} /Length {content.Length} >>\nstream\n{content}\nendstream";

    private static async Task<DocumentDto> ProcessAsync(StudentClient student, Guid deckId, string name, byte[] content)
    {
        var document = await student.UploadOkAsync(deckId, name, content);
        return await student.WaitUntilProcessedAsync(document.Id);
    }

    [Fact]
    public async Task TablesNestedThousandsOfTimes_FailOnlyThisDocument()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        const int depth = 3000;
        var nested = string.Concat(Enumerable.Repeat("<w:tbl><w:tr><w:tc>", depth)) + "<w:p/>" + string.Concat(Enumerable.Repeat("</w:tc></w:tr></w:tbl>", depth));

        var bad = await ProcessAsync(student, deck.Id, "deep.docx", Docx(nested));
        var good = await ProcessAsync(student, deck.Id, "good.docx", Docx("<w:p><w:r><w:t>Osmosis is the diffusion of water.</w:t></w:r></w:p>"));

        bad.Status.Should().Be(DocumentStatus.Failed);
        bad.ErrorMessage.Should().Contain("nested too deeply");
        good.Status.Should().Be(DocumentStatus.Chunked);
    }

    /// <summary>The PDF library walks the page tree recursively and overflows the stack, which no program can catch.</summary>
    [Fact]
    public async Task APageTreeThatCrashesTheReader_FailsOnlyThisDocument()
    {
        var student = await StudentClient.RegisterAsync(factory);
        var deck = await student.CreateDeckAsync();
        const int depth = 60_000;
        var objects = new List<string> { "<< /Type /Catalog /Pages 2 0 R >>" };
        objects.AddRange(Enumerable.Range(2, depth).Select(i => $"<< /Type /Pages /Kids [{i + 1} 0 R] /Count 1 >>"));
        objects.Add("<< /Type /Page /MediaBox [0 0 600 800] >>");

        var bad = await ProcessAsync(student, deck.Id, "deep.pdf", Pdf(objects));
        var good = await ProcessAsync(student, deck.Id, "photosynthesis-en.pdf", DocumentApi.Sample("photosynthesis-en.pdf"));

        bad.Status.Should().Be(DocumentStatus.Failed);
        bad.ErrorMessage.Should().Be(IsolatedTextExtractor.TooComplexMessage);
        good.Status.Should().Be(DocumentStatus.Chunked);
        good.PageCount.Should().BePositive();
        (await student.Http.GetAsync("/api/health")).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>One page with very many words keeps the library busy without a chance to interrupt it.</summary>
    [Fact]
    public async Task ADocumentThatTakesTooLong_IsGivenUpInTime_AndItsProcessEnds()
    {
        await using var app = new StudyForgeApiFactory(
            $"Data Source=studyforge-slow-{Guid.NewGuid():N};Mode=Memory;Cache=Shared",
            null,
            new Dictionary<string, string> { ["Documents:ProcessingTimeoutSeconds"] = "2" });
        var student = await StudentClient.RegisterAsync(app);
        var deck = await student.CreateDeckAsync();
        var words = string.Concat(Enumerable.Range(0, 150_000).Select(i => $"1 0 0 1 {i % 600} {i / 600 % 800} Tm (w{i}) Tj "));
        var watch = Stopwatch.StartNew();

        var document = await ProcessAsync(student, deck.Id, "slow.pdf", Pdf([
            "<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 600 800] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            Stream($"BT /F1 1 Tf {words} ET"), "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        ]));

        document.ErrorMessage.Should().Be(DocumentProcessor.TimeoutMessage);
        watch.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(15));
    }
}
