using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;

namespace CMSStudio.Domain.Entities.CMS;

public class Page : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Summary { get; set; }
    public string ContentHtml { get; set; } = string.Empty;
    public string Template { get; set; } = "Default";
    public Guid? FeaturedImageId { get; set; }
    public MediaFile? FeaturedImage { get; set; }
    public ContentStatus Status { get; set; } = ContentStatus.Draft;
    public bool IsHomePage { get; set; }
    public int SortOrder { get; set; }
    public string? AuthorId { get; set; }
    public string? AuthorName { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ScheduledPublishAt { get; set; }
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? MetaKeywords { get; set; }
    public string? CanonicalUrl { get; set; }
    public string? OgImageUrl { get; set; }
    public int CurrentVersion { get; set; } = 1;

    public ICollection<PageRevision> Revisions { get; set; } = new List<PageRevision>();
}

public class PageRevision : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public Guid PageId { get; set; }
    public Page Page { get; set; } = null!;
    public int VersionNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;
    public ContentStatus Status { get; set; }
    public string? ChangeNote { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Category : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public Category? ParentCategory { get; set; }
    public ICollection<Category> Children { get; set; } = new List<Category>();
    public ICollection<Post> Posts { get; set; } = new List<Post>();
}

public class Tag : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public ICollection<PostTag> PostTags { get; set; } = new List<PostTag>();
}

public class Post : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Excerpt { get; set; }
    public string ContentHtml { get; set; } = string.Empty;
    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }
    public Guid? FeaturedImageId { get; set; }
    public MediaFile? FeaturedImage { get; set; }
    public ContentStatus Status { get; set; } = ContentStatus.Draft;
    public string? AuthorId { get; set; }
    public string? AuthorName { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public DateTimeOffset? ScheduledPublishAt { get; set; }
    public string? MetaTitle { get; set; }
    public string? MetaDescription { get; set; }
    public string? MetaKeywords { get; set; }
    public int ViewCount { get; set; }
    public int CurrentVersion { get; set; } = 1;

    public ICollection<PostTag> PostTags { get; set; } = new List<PostTag>();
    public ICollection<PostRevision> Revisions { get; set; } = new List<PostRevision>();
}

public class PostTag
{
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public Guid TagId { get; set; }
    public Tag Tag { get; set; } = null!;
}

public class PostRevision : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public Guid PostId { get; set; }
    public Post Post { get; set; } = null!;
    public int VersionNumber { get; set; }
    public string Title { get; set; } = string.Empty;
    public string ContentHtml { get; set; } = string.Empty;
    public ContentStatus Status { get; set; }
    public string? ChangeNote { get; set; }
    public string? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Menu : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public MenuLocation Location { get; set; } = MenuLocation.Header;
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<MenuItem> Items { get; set; } = new List<MenuItem>();
}

public class MenuItem : AuditableEntity
{
    public Guid MenuId { get; set; }
    public Menu Menu { get; set; } = null!;
    public Guid? ParentItemId { get; set; }
    public MenuItem? ParentItem { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Url { get; set; }
    public Guid? PageId { get; set; }
    public Page? Page { get; set; }
    public string? Icon { get; set; }
    public bool OpenInNewTab { get; set; }
    public bool IsEnabled { get; set; } = true;
    public int SortOrder { get; set; }

    public ICollection<MenuItem> Children { get; set; } = new List<MenuItem>();
}

public class MediaFolder : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public Guid? ParentFolderId { get; set; }
    public MediaFolder? ParentFolder { get; set; }
    public ICollection<MediaFolder> Children { get; set; } = new List<MediaFolder>();
    public ICollection<MediaFile> Files { get; set; } = new List<MediaFile>();
}

public class MediaFile : AuditableEntity
{
    public string FileName { get; set; } = string.Empty;
    public string OriginalFileName { get; set; } = string.Empty;
    public string StoredPath { get; set; } = string.Empty;
    public string PublicUrl { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public string Extension { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    public MediaCategory Category { get; set; } = MediaCategory.Other;
    public string? AltText { get; set; }
    public string? Caption { get; set; }
    public string StorageProvider { get; set; } = "Local";
    public Guid? FolderId { get; set; }
    public MediaFolder? Folder { get; set; }
}
