using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.CMS;
using CMSStudio.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace CMSStudio.Infrastructure.Storage;

public sealed class LocalFileStorageService(
    IApplicationDbContext db,
    IConfiguration configuration,
    IAuditService audit) : IFileStorageService
{
    private const long MaxFileSizeBytes = 15 * 1024 * 1024; // 15 MB

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp",
        ".pdf", ".txt", ".csv", ".doc", ".docx", ".xls", ".xlsx", ".zip"
    };

    private string UploadsRoot
    {
        get
        {
            var configured = configuration["Storage:LocalPath"];
            if (!string.IsNullOrWhiteSpace(configured))
                return Path.GetFullPath(configured);
            return Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
        }
    }

    public bool ValidateFileSignature(Stream stream, string extension, out string detectedCategory)
    {
        detectedCategory = nameof(MediaCategory.Other);
        if (!stream.CanRead || !AllowedExtensions.Contains(extension))
            return false;

        var originalPos = stream.CanSeek ? stream.Position : 0;
        var header = new byte[12];
        var read = stream.Read(header, 0, header.Length);
        if (stream.CanSeek) stream.Position = originalPos;

        if (read == 0)
            return false;

        var ext = extension.ToLowerInvariant();
        switch (ext)
        {
            case ".jpg":
            case ".jpeg":
                if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                {
                    detectedCategory = nameof(MediaCategory.Image);
                    return true;
                }
                return false;

            case ".png":
                if (read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
                {
                    detectedCategory = nameof(MediaCategory.Image);
                    return true;
                }
                return false;

            case ".gif":
                if (read >= 4 && header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38)
                {
                    detectedCategory = nameof(MediaCategory.Image);
                    return true;
                }
                return false;

            case ".webp":
                if (read >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                    header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
                {
                    detectedCategory = nameof(MediaCategory.Image);
                    return true;
                }
                return false;

            case ".pdf":
                if (read >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46)
                {
                    detectedCategory = nameof(MediaCategory.Document);
                    return true;
                }
                return false;

            case ".zip":
            case ".docx":
            case ".xlsx":
                if (read >= 4 && header[0] == 0x50 && header[1] == 0x4B)
                {
                    detectedCategory = ext == ".zip" ? nameof(MediaCategory.Archive) : nameof(MediaCategory.Document);
                    return true;
                }
                return false;

            case ".doc":
            case ".xls":
                if (read >= 4 && header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0)
                {
                    detectedCategory = nameof(MediaCategory.Document);
                    return true;
                }
                return false;

            case ".txt":
            case ".csv":
                // Reject binary NUL bytes in plain text uploads
                for (var i = 0; i < read; i++)
                {
                    if (header[i] == 0x00) return false;
                }
                detectedCategory = nameof(MediaCategory.Document);
                return true;

            default:
                return false;
        }
    }

    public async Task<Result<MediaFileDto>> SaveFileAsync(
        Stream stream,
        string originalFileName,
        string contentType,
        long length,
        Guid? folderId = null,
        string? altText = null,
        CancellationToken ct = default)
    {
        if (length <= 0)
            return Result<MediaFileDto>.Failure("Uploaded file is empty.");
        if (length > MaxFileSizeBytes)
            return Result<MediaFileDto>.Failure("File exceeds maximum allowed size of 15 MB.");

        var safeOriginal = Path.GetFileName(originalFileName ?? "upload");
        var extension = Path.GetExtension(safeOriginal).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            return Result<MediaFileDto>.Failure($"File type '{extension}' is not allowed.");

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        if (!ValidateFileSignature(buffer, extension, out var catName))
            return Result<MediaFileDto>.Failure("File content does not match the declared file extension.");

        var dateSegment = DateTime.UtcNow.ToString("yyyy/MM");
        var dir = Path.Combine(UploadsRoot, dateSegment.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(dir);

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(dir, storedName);

        buffer.Position = 0;
        await using (var fs = File.Create(fullPath))
        {
            await buffer.CopyToAsync(fs, ct);
        }

        var relativePath = $"{dateSegment}/{storedName}";
        var publicUrl = $"/uploads/{relativePath}";
        var category = Enum.TryParse<MediaCategory>(catName, out var parsedCat) ? parsedCat : MediaCategory.Other;

        var entity = new MediaFile
        {
            FileName = storedName,
            OriginalFileName = safeOriginal,
            StoredPath = relativePath,
            PublicUrl = publicUrl,
            ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
            Extension = extension,
            SizeBytes = buffer.Length,
            Category = category,
            AltText = altText,
            FolderId = folderId,
            StorageProvider = "Local"
        };

        db.MediaFiles.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("MediaUploaded", nameof(MediaFile), entity.Id.ToString(), new { entity.OriginalFileName, entity.SizeBytes }, ct);

        return Result<MediaFileDto>.Success(new MediaFileDto
        {
            Id = entity.Id,
            FileName = entity.FileName,
            OriginalFileName = entity.OriginalFileName,
            PublicUrl = entity.PublicUrl,
            ContentType = entity.ContentType,
            Extension = entity.Extension,
            SizeBytes = entity.SizeBytes,
            Category = entity.Category,
            AltText = entity.AltText,
            Caption = entity.Caption,
            FolderId = entity.FolderId,
            CreatedAt = entity.CreatedAt
        });
    }

    public Task<Result> DeleteFileAsync(string storedPath, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(storedPath))
            return Task.FromResult(Result.Success());

        var normalized = storedPath.Replace('/', Path.DirectorySeparatorChar).Replace("..", string.Empty);
        var fullPath = Path.GetFullPath(Path.Combine(UploadsRoot, normalized));
        if (fullPath.StartsWith(Path.GetFullPath(UploadsRoot), StringComparison.OrdinalIgnoreCase) && File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
        return Task.FromResult(Result.Success());
    }
}
