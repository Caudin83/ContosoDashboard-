using System.IO.Compression;
using System.Text;
using System.Globalization;
using ContosoDashboard.Services;
using Xunit;

namespace ContosoDashboard.Tests.Services;

public sealed class DocumentFileValidatorTests
{
    [Fact]
    public void AcceptsEverySupportedExtensionWhenContentMatches()
    {
        var validator = new DocumentFileValidator();
        var supportedExtensions = new[]
        {
            ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
            ".txt", ".jpg", ".jpeg", ".png"
        };

        foreach (var extension in supportedExtensions)
        {
            var result = validator.Validate($"sample{extension}", CreateValidContent(extension));
            Assert.True(result.IsValid, $"{extension}: {result.ErrorMessage}");
            Assert.False(string.IsNullOrWhiteSpace(result.ContentType));
        }
    }

    [Theory]
    [InlineData("report.pdf")]
    [InlineData("photo.jpg")]
    [InlineData("notes.txt")]
    public void RejectsContentThatDoesNotMatchTheClaimedExtension(string fileName)
    {
        var content = fileName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
            ? new byte[] { 0xFF, 0x00 }
            : "not matching content"u8.ToArray();
        var result = new DocumentFileValidator().Validate(fileName, content);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.ErrorMessage!);
    }

    [Theory]
    [InlineData("macro.docm")]
    [InlineData("macro.xlsm")]
    [InlineData("macro.pptm")]
    [InlineData("script.exe")]
    public void RejectsUnsupportedExtensions(string fileName)
    {
        var result = new DocumentFileValidator().Validate(fileName, "data"u8.ToArray());

        Assert.False(result.IsValid);
        Assert.Contains("not supported", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RejectsEmptyFilesAndPathInstructionsInOriginalFilename()
    {
        var validator = new DocumentFileValidator();

        Assert.False(validator.Validate("empty.txt", ReadOnlyMemory<byte>.Empty).IsValid);
        Assert.False(validator.Validate(@"..\outside.txt", "safe text"u8.ToArray()).IsValid);
        Assert.False(validator.Validate("folder/file.txt", "safe text"u8.ToArray()).IsValid);
    }

    [Fact]
    public void AcceptsExactSizeLimitAndRejectsOneByteAboveIt()
    {
        var validator = new DocumentFileValidator();
        var atLimit = new byte[DocumentFileValidator.MaximumFileSizeBytes];
        Array.Fill(atLimit, (byte)'x');
        var overLimit = new byte[DocumentFileValidator.MaximumFileSizeBytes + 1];
        Array.Fill(overLimit, (byte)'x');

        Assert.True(validator.Validate("limit.txt", atLimit).IsValid);
        var rejected = validator.Validate("too-large.txt", overLimit);
        Assert.False(rejected.IsValid);
        Assert.Contains(
            DocumentFileValidator.MaximumFileSizeBytes.ToString("N0", CultureInfo.InvariantCulture),
            rejected.ErrorMessage!,
            StringComparison.Ordinal);
    }

    [Fact]
    public void SimulatedScannerRejectsItsDocumentedTestMarker()
    {
        var scanner = new SimulatedMalwareScanner();

        var rejected = scanner.Scan(Encoding.UTF8.GetBytes("CONTOSO-SIMULATED-THREAT"));
        var accepted = scanner.Scan(Encoding.UTF8.GetBytes("ordinary training document"));

        Assert.False(rejected.Passed);
        Assert.True(accepted.Passed);
        Assert.Contains("simulated", rejected.Message!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void RejectsMacroEnabledDeclarationsInsideSupportedOfficePackages()
    {
        var content = CreateOfficePackage(
            "xl/workbook.xml",
            "spreadsheetml.sheet.main+xml",
            includesMacroEnabledDeclaration: true);

        var result = new DocumentFileValidator().Validate("workbook.xlsx", content);

        Assert.False(result.IsValid);
        Assert.Contains("content", result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] CreateValidContent(string extension)
    {
        return extension switch
        {
            ".pdf" => "%PDF-1.7\nsample"u8.ToArray(),
            ".doc" or ".xls" or ".ppt" => [0xD0, 0xCF, 0x11, 0xE0, 0xA1, 0xB1, 0x1A, 0xE1],
            ".docx" => CreateOfficePackage("word/document.xml", "wordprocessingml.document.main+xml"),
            ".xlsx" => CreateOfficePackage("xl/workbook.xml", "spreadsheetml.sheet.main+xml"),
            ".pptx" => CreateOfficePackage("ppt/presentation.xml", "presentationml.presentation.main+xml"),
            ".txt" => "ordinary text"u8.ToArray(),
            ".jpg" or ".jpeg" => [0xFF, 0xD8, 0xFF, 0xD9],
            ".png" => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
            _ => throw new ArgumentOutOfRangeException(nameof(extension))
        };
    }

    private static byte[] CreateOfficePackage(
        string documentEntry,
        string contentType,
        bool includesMacroEnabledDeclaration = false)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var contentTypes = archive.CreateEntry("[Content_Types].xml");
            using (var writer = new StreamWriter(contentTypes.Open()))
            {
                writer.Write($"<Types><Override PartName=\"/{documentEntry}\" ContentType=\"application/vnd.openxmlformats-officedocument.{contentType}\" /></Types>");
                if (includesMacroEnabledDeclaration)
                {
                    writer.Write("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.ms-excel.sheet.macroEnabled.main+xml\" />");
                }
            }

            var document = archive.CreateEntry(documentEntry);
            using var documentStream = document.Open();
            documentStream.WriteByte(0x3C);
        }

        return buffer.ToArray();
    }
}
