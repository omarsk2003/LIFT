using System.Text;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace LIFT.Services;

internal sealed record ClientAiAttachment(string DisplayName, string? Text, string? ImageBase64);

internal static class ClientAiAttachmentReader
{
    private const int MaxBytes = 5 * 1024 * 1024;
    private const int MaxTextChars = 12_000;

    public static async Task<ClientAiAttachment?> ReadAsync(IFormFile? file, CancellationToken ct)
    {
        if (file is null) return null;
        if (file.Length is < 1 or > MaxBytes)
            throw new InvalidDataException("Choose a file smaller than 5 MB.");
        var name = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 120 || name.Any(char.IsControl))
            throw new InvalidDataException("Choose a file with a shorter name.");
        var extension = Path.GetExtension(name).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".pdf" or ".txt" or ".md"))
            throw new InvalidDataException("Supported files: PNG, JPEG, WebP, PDF, TXT and MD.");
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream();
        await input.CopyToAsync(buffer, ct);
        if (buffer.Length != file.Length || buffer.Length > MaxBytes)
            throw new InvalidDataException("The uploaded file could not be read.");
        var bytes = buffer.ToArray();
        if (extension is ".png" or ".jpg" or ".jpeg" or ".webp")
        {
            var png = bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            var jpeg = bytes.AsSpan().StartsWith(new byte[] { 255, 216, 255 });
            var webp = bytes.Length >= 12 && Encoding.ASCII.GetString(bytes, 0, 4) == "RIFF" &&
                Encoding.ASCII.GetString(bytes, 8, 4) == "WEBP";
            if (extension == ".png" && !png || extension is ".jpg" or ".jpeg" && !jpeg ||
                extension == ".webp" && !webp)
                throw new InvalidDataException("The image content does not match its file type.");
            return new ClientAiAttachment(name, null, Convert.ToBase64String(bytes));
        }
        if (extension == ".pdf")
        {
            if (!bytes.AsSpan().StartsWith("%PDF-"u8))
                throw new InvalidDataException("This is not a valid PDF file.");
            try
            {
                using var pdf = PdfDocument.Open(bytes);
                if (pdf.NumberOfPages is < 1 or > 10)
                    throw new InvalidDataException("PDF files must have 1 to 10 pages.");
                var content = new StringBuilder();
                foreach (var page in pdf.GetPages())
                {
                    content.AppendLine(ContentOrderTextExtractor.GetText(page));
                    if (content.Length > MaxTextChars) break;
                }
                var text = content.ToString().Trim();
                if (text.Length == 0)
                    throw new InvalidDataException("This PDF has no extractable text. Upload a text PDF or an image instead.");
                return new ClientAiAttachment(name, text[..Math.Min(text.Length, MaxTextChars)], null);
            }
            catch (InvalidDataException) { throw; }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new InvalidDataException("The PDF could not be read. Try another file.", ex);
            }
        }
        try
        {
            var text = new UTF8Encoding(false, true).GetString(bytes).Trim();
            if (text.Length == 0) throw new InvalidDataException("The text file is empty.");
            return new ClientAiAttachment(name, text[..Math.Min(text.Length, MaxTextChars)], null);
        }
        catch (DecoderFallbackException ex)
        {
            throw new InvalidDataException("Text files must be UTF-8 encoded.", ex);
        }
    }
}
