namespace StudyForge.Application.Documents;

/// <summary>A file received from the client, independent of ASP.NET's <c>IFormFile</c>.</summary>
/// <param name="FileName">Name as sent by the client (untrusted).</param>
/// <param name="Length">Size claimed by the request (checked again while reading).</param>
/// <param name="Content">The file content.</param>
public sealed record UploadedFile(string? FileName, long Length, Stream Content);
