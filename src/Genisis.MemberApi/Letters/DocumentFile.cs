namespace Genisis.MemberApi.Letters;

/// <summary>Checks on an uploaded document.</summary>
public static class DocumentFile
{
    /// <summary>The type of the file from its first bytes, or null when it is not a PDF, JPEG or PNG. The name and type the caller claims are not trusted.</summary>
    public static string? ContentType(ReadOnlySpan<byte> content) =>
        content.StartsWith("%PDF-"u8) ? "application/pdf"
        : content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]) ? "image/jpeg"
        : content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]) ? "image/png"
        : null;

    /// <summary>A safe name: no path, no control or special characters, and the extension of the real type.</summary>
    public static string SafeName(string? name, string contentType)
    {
        var last = (name ?? "").Split('/', '\\')[^1];
        var stem = new string(Path.GetFileNameWithoutExtension(last).Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' or '(' or ')').ToArray()).Trim(' ', '.');
        if (stem.Length > 100) stem = stem[..100];
        return (stem.Length == 0 ? "document" : stem) + contentType switch { "application/pdf" => ".pdf", "image/jpeg" => ".jpg", _ => ".png" };
    }
}
