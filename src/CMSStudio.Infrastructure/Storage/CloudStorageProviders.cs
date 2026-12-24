using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.CMS;
using CMSStudio.Domain.Enums;
using Microsoft.Extensions.Configuration;

namespace CMSStudio.Infrastructure.Storage;

public static class FileValidationHelper
{
    public const long MaxFileSizeBytes = 15 * 1024 * 1024; // 15 MB

    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp",
        ".pdf", ".txt", ".csv", ".doc", ".docx", ".xls", ".xlsx", ".zip"
    };

    public static bool ValidateFileSignature(Stream stream, string extension, out string detectedCategory)
    {
        detectedCategory = nameof(MediaCategory.Other);
        if (!stream.CanRead || !AllowedExtensions.Contains(extension))
            return false;

        var originalPos = stream.CanSeek ? stream.Position : 0;
        var header = new byte[12];
        var read = stream.Read(header, 0, header.Length);
        if (stream.CanSeek) stream.Position = originalPos;

        if (read == 0) return false;

        switch (extension.ToLowerInvariant())
        {
            case ".jpg":
            case ".jpeg":
                if (read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
                { detectedCategory = nameof(MediaCategory.Image); return true; }
                return false;
            case ".png":
                if (read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
                { detectedCategory = nameof(MediaCategory.Image); return true; }
                return false;
            case ".gif":
                if (read >= 4 && header[0] == 0x47 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x38)
                { detectedCategory = nameof(MediaCategory.Image); return true; }
                return false;
            case ".webp":
                if (read >= 12 && header[0] == 0x52 && header[1] == 0x49 && header[2] == 0x46 && header[3] == 0x46 &&
                    header[8] == 0x57 && header[9] == 0x45 && header[10] == 0x42 && header[11] == 0x50)
                { detectedCategory = nameof(MediaCategory.Image); return true; }
                return false;
            case ".pdf":
                if (read >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46)
                { detectedCategory = nameof(MediaCategory.Document); return true; }
                return false;
            case ".zip":
            case ".docx":
            case ".xlsx":
                if (read >= 4 && header[0] == 0x50 && header[1] == 0x4B)
                { detectedCategory = extension.Equals(".zip", StringComparison.OrdinalIgnoreCase) ? nameof(MediaCategory.Archive) : nameof(MediaCategory.Document); return true; }
                return false;
            case ".doc":
            case ".xls":
                if (read >= 4 && header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0)
                { detectedCategory = nameof(MediaCategory.Document); return true; }
                return false;
            case ".txt":
            case ".csv":
                for (var i = 0; i < read; i++) if (header[i] == 0x00) return false;
                detectedCategory = nameof(MediaCategory.Document);
                return true;
            default:
                return false;
        }
    }
}

public sealed class AzureBlobStorageService(
    IApplicationDbContext db,
    IConfiguration configuration,
    IAuditService audit) : IFileStorageService
{
    public bool ValidateFileSignature(Stream stream, string extension, out string detectedCategory) =>
        FileValidationHelper.ValidateFileSignature(stream, extension, out detectedCategory);

    public async Task<Result<MediaFileDto>> SaveFileAsync(
        Stream stream, string originalFileName, string contentType, long length, Guid? folderId = null, string? altText = null, CancellationToken ct = default)
    {
        if (length <= 0) return Result<MediaFileDto>.Failure("Uploaded file is empty.");
        if (length > FileValidationHelper.MaxFileSizeBytes) return Result<MediaFileDto>.Failure("File exceeds maximum allowed size of 15 MB.");

        var connStr = configuration["Storage:AzureBlob:ConnectionString"];
        var containerName = configuration["Storage:AzureBlob:ContainerName"] ?? "cmsstudio-media";
        if (string.IsNullOrWhiteSpace(connStr))
            return Result<MediaFileDto>.Failure("Azure Blob Storage connection string (Storage:AzureBlob:ConnectionString) is not configured.");

        var safeOriginal = Path.GetFileName(originalFileName ?? "upload");
        var extension = Path.GetExtension(safeOriginal).ToLowerInvariant();
        if (!FileValidationHelper.AllowedExtensions.Contains(extension))
            return Result<MediaFileDto>.Failure($"File type '{extension}' is not allowed.");

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        if (!ValidateFileSignature(buffer, extension, out var catName))
            return Result<MediaFileDto>.Failure("File content does not match the declared file extension.");

        var blobName = $"{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}{extension}";
        var container = new BlobContainerClient(connStr, containerName);
        await container.CreateIfNotExistsAsync(PublicAccessType.Blob, cancellationToken: ct);
        var blob = container.GetBlobClient(blobName);

        buffer.Position = 0;
        var resolvedType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;
        await blob.UploadAsync(buffer, new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders { ContentType = resolvedType }
        }, ct);

        var cdnBase = configuration["Storage:AzureBlob:PublicBaseUrl"]?.TrimEnd('/');
        var publicUrl = string.IsNullOrWhiteSpace(cdnBase) ? blob.Uri.ToString() : $"{cdnBase}/{blobName}";
        var category = Enum.TryParse<MediaCategory>(catName, out var c) ? c : MediaCategory.Other;

        var entity = new MediaFile
        {
            FileName = Path.GetFileName(blobName),
            OriginalFileName = safeOriginal,
            StoredPath = blobName,
            PublicUrl = publicUrl,
            ContentType = resolvedType,
            Extension = extension,
            SizeBytes = buffer.Length,
            Category = category,
            AltText = altText,
            FolderId = folderId,
            StorageProvider = "AzureBlob"
        };

        db.MediaFiles.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("MediaUploaded", nameof(MediaFile), entity.Id.ToString(), new { entity.OriginalFileName, Provider = "AzureBlob" }, ct);

        return Result<MediaFileDto>.Success(new MediaFileDto
        {
            Id = entity.Id, FileName = entity.FileName, OriginalFileName = entity.OriginalFileName,
            PublicUrl = entity.PublicUrl, ContentType = entity.ContentType, Extension = entity.Extension,
            SizeBytes = entity.SizeBytes, Category = entity.Category, AltText = entity.AltText,
            FolderId = entity.FolderId, CreatedAt = entity.CreatedAt
        });
    }

    public async Task<Result> DeleteFileAsync(string storedPath, CancellationToken ct = default)
    {
        var connStr = configuration["Storage:AzureBlob:ConnectionString"];
        var containerName = configuration["Storage:AzureBlob:ContainerName"] ?? "cmsstudio-media";
        if (string.IsNullOrWhiteSpace(connStr) || string.IsNullOrWhiteSpace(storedPath))
            return Result.Success();

        var container = new BlobContainerClient(connStr, containerName);
        await container.DeleteBlobIfExistsAsync(storedPath, cancellationToken: ct);
        return Result.Success();
    }
}

public sealed class S3StorageService(
    IApplicationDbContext db,
    IConfiguration configuration,
    IAuditService audit) : IFileStorageService
{
    public bool ValidateFileSignature(Stream stream, string extension, out string detectedCategory) =>
        FileValidationHelper.ValidateFileSignature(stream, extension, out detectedCategory);

    private AmazonS3Client? CreateClient(out string bucket, out string region)
    {
        bucket = configuration["Storage:S3:BucketName"] ?? string.Empty;
        region = configuration["Storage:S3:Region"] ?? "us-east-1";
        var accessKey = configuration["Storage:S3:AccessKey"];
        var secretKey = configuration["Storage:S3:SecretKey"];
        var serviceUrl = configuration["Storage:S3:ServiceUrl"]; // optional (MinIO / R2 / DigitalOcean Spaces)

        if (string.IsNullOrWhiteSpace(bucket)) return null;

        var cfg = new AmazonS3Config();
        if (!string.IsNullOrWhiteSpace(serviceUrl))
        {
            cfg.ServiceURL = serviceUrl;
            cfg.ForcePathStyle = true;
        }
        else
        {
            cfg.RegionEndpoint = RegionEndpoint.GetBySystemName(region);
        }

        if (!string.IsNullOrWhiteSpace(accessKey) && !string.IsNullOrWhiteSpace(secretKey))
            return new AmazonS3Client(new BasicAWSCredentials(accessKey, secretKey), cfg);

        return new AmazonS3Client(cfg);
    }

    public async Task<Result<MediaFileDto>> SaveFileAsync(
        Stream stream, string originalFileName, string contentType, long length, Guid? folderId = null, string? altText = null, CancellationToken ct = default)
    {
        if (length <= 0) return Result<MediaFileDto>.Failure("Uploaded file is empty.");
        if (length > FileValidationHelper.MaxFileSizeBytes) return Result<MediaFileDto>.Failure("File exceeds maximum allowed size of 15 MB.");

        using var client = CreateClient(out var bucket, out var region);
        if (client is null)
            return Result<MediaFileDto>.Failure("S3 storage bucket (Storage:S3:BucketName) is not configured.");

        var safeOriginal = Path.GetFileName(originalFileName ?? "upload");
        var extension = Path.GetExtension(safeOriginal).ToLowerInvariant();
        if (!FileValidationHelper.AllowedExtensions.Contains(extension))
            return Result<MediaFileDto>.Failure($"File type '{extension}' is not allowed.");

        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        buffer.Position = 0;

        if (!ValidateFileSignature(buffer, extension, out var catName))
            return Result<MediaFileDto>.Failure("File content does not match the declared file extension.");

        var key = $"uploads/{DateTime.UtcNow:yyyy/MM}/{Guid.NewGuid():N}{extension}";
        var resolvedType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType;
        buffer.Position = 0;

        await client.PutObjectAsync(new PutObjectRequest
        {
            BucketName = bucket,
            Key = key,
            InputStream = buffer,
            ContentType = resolvedType
        }, ct);

        var publicBase = configuration["Storage:S3:PublicBaseUrl"]?.TrimEnd('/');
        var publicUrl = string.IsNullOrWhiteSpace(publicBase)
            ? $"https://{bucket}.s3.{region}.amazonaws.com/{key}"
            : $"{publicBase}/{key}";
        var category = Enum.TryParse<MediaCategory>(catName, out var c) ? c : MediaCategory.Other;

        var entity = new MediaFile
        {
            FileName = Path.GetFileName(key),
            OriginalFileName = safeOriginal,
            StoredPath = key,
            PublicUrl = publicUrl,
            ContentType = resolvedType,
            Extension = extension,
            SizeBytes = buffer.Length,
            Category = category,
            AltText = altText,
            FolderId = folderId,
            StorageProvider = "S3"
        };

        db.MediaFiles.Add(entity);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("MediaUploaded", nameof(MediaFile), entity.Id.ToString(), new { entity.OriginalFileName, Provider = "S3" }, ct);

        return Result<MediaFileDto>.Success(new MediaFileDto
        {
            Id = entity.Id, FileName = entity.FileName, OriginalFileName = entity.OriginalFileName,
            PublicUrl = entity.PublicUrl, ContentType = entity.ContentType, Extension = entity.Extension,
            SizeBytes = entity.SizeBytes, Category = entity.Category, AltText = entity.AltText,
            FolderId = entity.FolderId, CreatedAt = entity.CreatedAt
        });
    }

    public async Task<Result> DeleteFileAsync(string storedPath, CancellationToken ct = default)
    {
        using var client = CreateClient(out var bucket, out _);
        if (client is null || string.IsNullOrWhiteSpace(storedPath))
            return Result.Success();

        await client.DeleteObjectAsync(bucket, storedPath, ct);
        return Result.Success();
    }
}
