namespace MagentaPress.Dtos.Uploads;

/// <summary>Returned after a successful image upload.</summary>
public class UploadResultDto
{
    /// <summary>The stored file name (unique), e.g. "a1b2c3d4.webp".</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>The public relative path to use as a product image, e.g. "/uploads/a1b2c3d4.jpg".
    /// Store this value in a book's Image/Images field.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>The absolute public URL, built from the current request host.</summary>
    public string AbsoluteUrl { get; set; } = string.Empty;

    public long SizeBytes { get; set; }
    public string ContentType { get; set; } = string.Empty;
}
