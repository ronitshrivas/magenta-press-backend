using Microsoft.AspNetCore.Http;
using MagentaPress.Dtos.Uploads;
using MagentaPress.Infrastructure;

namespace MagentaPress.Services;

public interface IUploadService
{
    /// <summary>Validate and store an uploaded image, returning its public path and metadata.</summary>
    Task<UploadResultDto> SaveImageAsync(IFormFile file, CancellationToken ct = default);
}

/// <summary>
/// Stores uploaded images on local disk inside the configured uploads folder and exposes them
/// at the public "/uploads/..." path (served as static files). Validates the file type by both
/// its declared content type and its actual magic-number signature, caps the size, and assigns
/// a random unguessable file name to avoid collisions and path-traversal.
/// </summary>
public class UploadService : IUploadService
{
    private readonly string _uploadRoot;       // absolute folder on disk, e.g. /app/uploads
    private const string PublicPrefix = "/uploads";
    private const long MaxBytes = 5 * 1024 * 1024; // 5 MB

    // Allowed image types -> canonical file extension.
    private static readonly Dictionary<string, string> AllowedTypes = new()
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"]  = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"]  = ".gif",
    };

    public UploadService(IWebHostEnvironment env, IConfiguration config)
    {
        // Configurable; defaults to an "uploads" folder next to the app.
        var configured = config["Uploads:Path"];
        _uploadRoot = !string.IsNullOrWhiteSpace(configured)
            ? configured!
            : Path.Combine(env.ContentRootPath, "uploads");
        Directory.CreateDirectory(_uploadRoot);
    }

    public async Task<UploadResultDto> SaveImageAsync(IFormFile file, CancellationToken ct = default)
    {
        if (file is null || file.Length == 0)
            throw AppException.Validation("No file was uploaded.");

        if (file.Length > MaxBytes)
            throw AppException.Validation($"File is too large. Maximum size is {MaxBytes / (1024 * 1024)} MB.");

        var declaredType = (file.ContentType ?? "").ToLowerInvariant();
        if (!AllowedTypes.ContainsKey(declaredType))
            throw AppException.Validation("Unsupported file type. Allowed: JPEG, PNG, WebP, GIF.");

        // Verify the real content by inspecting the first bytes (magic numbers), so a file
        // cannot be disguised with a false content type.
        await using (var peek = file.OpenReadStream())
        {
            var header = new byte[12];
            var read = await peek.ReadAsync(header.AsMemory(0, 12), ct);
            if (!LooksLikeImage(header, read, declaredType))
                throw AppException.Validation("The file does not appear to be a valid image.");
        }

        var ext = AllowedTypes[declaredType];
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(_uploadRoot, fileName);

        await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(target, ct);
        }

        return new UploadResultDto
        {
            FileName = fileName,
            Url = $"{PublicPrefix}/{fileName}",
            ContentType = declaredType,
            SizeBytes = file.Length
            // AbsoluteUrl is filled by the controller, which knows the request host.
        };
    }

    // Minimal magic-number check for the allowed image formats.
    private static bool LooksLikeImage(byte[] b, int len, string declaredType)
    {
        if (len < 4) return false;
        // JPEG: FF D8 FF
        if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return true;
        // PNG: 89 50 4E 47
        if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return true;
        // GIF: "GIF8"
        if (b[0] == 0x47 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x38) return true;
        // WebP: "RIFF"...."WEBP"
        if (len >= 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46
            && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50) return true;
        return false;
    }
}
