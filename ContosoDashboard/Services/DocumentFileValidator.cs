using System.IO.Compression;
using System.Globalization;
using System.Text;

namespace ContosoDashboard.Services;

public sealed record DocumentFileValidationResult(
    bool IsValid,
    string? ErrorMessage,
    string? Extension,
    string? ContentType);

public sealed class DocumentFileValidator
{
    public const int MaximumFileSizeBytes = 25_000_000;

    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] LegacyOfficeSignature = [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1];
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public DocumentFileValidationResult Validate(string originalFileName, ReadOnlyMemory<byte> content)
    {
        if (string.IsNullOrWhiteSpace(originalFileName)
            || originalFileName.Contains('/') || originalFileName.Contains('\\')
            || originalFileName.Any(char.IsControl))
        {
            return Invalid("The original filename is invalid.");
        }

        if (content.Length == 0)
        {
            return Invalid("Empty files are not allowed.");
        }

        if (content.Length > MaximumFileSizeBytes)
        {
            return Invalid($"Files must be no larger than {MaximumFileSizeBytes.ToString("N0", CultureInfo.InvariantCulture)} bytes (25 MB).");
        }

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!DocumentFileTypes.TryGetContentType(extension, out var contentType))
        {
            return Invalid("This file type is not supported.");
        }

        if (!ContentMatches(extension, content))
        {
            return Invalid("The file content does not match its filename type.");
        }

        return new DocumentFileValidationResult(true, null, extension, contentType);
    }

    private static bool ContentMatches(string extension, ReadOnlyMemory<byte> content)
    {
        var bytes = content.Span;
        return extension switch
        {
            ".pdf" => StartsWith(bytes, PdfSignature),
            ".png" => StartsWith(bytes, PngSignature),
            ".jpg" or ".jpeg" => bytes.Length >= 3
                && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
            ".doc" or ".xls" or ".ppt" => StartsWith(bytes, LegacyOfficeSignature),
            ".docx" => IsOfficePackage(content, "word/document.xml", "wordprocessingml.document.main+xml"),
            ".xlsx" => IsOfficePackage(content, "xl/workbook.xml", "spreadsheetml.sheet.main+xml"),
            ".pptx" => IsOfficePackage(content, "ppt/presentation.xml", "presentationml.presentation.main+xml"),
            ".txt" => IsPlainText(bytes),
            _ => false
        };
    }

    private static bool IsOfficePackage(
        ReadOnlyMemory<byte> content,
        string requiredEntry,
        string expectedContentType)
    {
        try
        {
            using var stream = new MemoryStream(content.ToArray(), writable: false);
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            var contentTypesEntry = archive.GetEntry("[Content_Types].xml");
            if (contentTypesEntry is null
                || !archive.Entries.Any(entry =>
                    string.Equals(entry.FullName, requiredEntry, StringComparison.OrdinalIgnoreCase))
                || archive.Entries.Any(entry =>
                    entry.FullName.EndsWith("vbaProject.bin", StringComparison.OrdinalIgnoreCase)))
            {
                return false;
            }

            using var contentTypeStream = contentTypesEntry.Open();
            using var reader = new StreamReader(contentTypeStream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            var declarations = reader.ReadToEnd();
            return !declarations.Contains("macroEnabled", StringComparison.OrdinalIgnoreCase)
                && declarations.Contains(expectedContentType, StringComparison.OrdinalIgnoreCase);
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static bool IsPlainText(ReadOnlySpan<byte> content)
    {
        try
        {
            var text = StrictUtf8.GetString(content);
            return !text.Any(character =>
                character == '\0'
                || (char.IsControl(character) && character is not '\r' and not '\n' and not '\t' and not '\f'));
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }

    private static bool StartsWith(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> signature) =>
        bytes.Length >= signature.Length && bytes[..signature.Length].SequenceEqual(signature);

    private static DocumentFileValidationResult Invalid(string message) =>
        new(false, message, null, null);
}
