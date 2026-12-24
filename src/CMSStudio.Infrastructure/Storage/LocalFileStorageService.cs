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

    public bool ValidateFileSignature(Stream stream, string extension, out string detectedCategory) =>
        FileValidationHelper.ValidateFileSignature(stream, extension, out detectedCategory);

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
