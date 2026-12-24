using CMSStudio.Application.Common;
using CMSStudio.Application.DTOs;
using CMSStudio.Application.Interfaces;
using CMSStudio.Domain.Entities.CMS;
using CMSStudio.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CMSStudio.Infrastructure.Services;

public sealed class CmsService(
    IApplicationDbContext db,
    ICurrentUserService currentUser,
    IAuditService audit,
    IFileStorageService fileStorage) : ICmsService
{
    // ── Pages ──────────────────────────────────────────────────
    public async Task<PagedResult<PageDto>> GetPagesAsync(QueryOptions options, bool publishedOnly = false, CancellationToken ct = default)
    {
        var query = db.Pages.AsNoTracking().Include(p => p.FeaturedImage).AsQueryable();
        if (publishedOnly)
            query = query.Where(p => p.Status == ContentStatus.Published);

        if (!string.IsNullOrWhiteSpace(options.Search))
        {
            var term = options.Search.Trim();
            query = query.Where(p => p.Title.Contains(term) || p.Slug.Contains(term));
        }

        if (options.Filters.TryGetValue("status", out var statusStr) && Enum.TryParse<ContentStatus>(statusStr, true, out var status))
            query = query.Where(p => p.Status == status);

        var total = await query.CountAsync(ct);
        var page = options.NormalizedPage;
        var pageSize = options.NormalizedPageSize;

        var items = await query
            .OrderByDescending(p => p.IsHomePage)
            .ThenBy(p => p.SortOrder)
            .ThenByDescending(p => p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => MapPageSummary(p))
            .ToListAsync(ct);

        return new PagedResult<PageDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PageDto?> GetPageByIdAsync(Guid id, CancellationToken ct = default)
    {
        var p = await db.Pages.AsNoTracking()
            .Include(x => x.FeaturedImage)
            .Include(x => x.Revisions.OrderByDescending(r => r.VersionNumber).Take(20))
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (p is null) return null;
        var dto = MapPageSummary(p);
        dto.Revisions = p.Revisions.Select(r => new RevisionDto(r.Id, r.VersionNumber, r.Title, r.Status, r.ChangeNote, r.CreatedBy, r.CreatedAt)).ToList();
        return dto;
    }

    public async Task<PageDto?> GetPublishedPageBySlugAsync(string slug, CancellationToken ct = default)
    {
        var clean = SlugHelper.GenerateSlug(slug);
        var p = await db.Pages.AsNoTracking()
            .Include(x => x.FeaturedImage)
            .FirstOrDefaultAsync(x => x.Slug == clean && x.Status == ContentStatus.Published, ct);
        return p is null ? null : MapPageSummary(p);
    }

    public async Task<PageDto?> GetHomePageAsync(CancellationToken ct = default)
    {
        var p = await db.Pages.AsNoTracking()
            .Include(x => x.FeaturedImage)
            .Where(x => x.Status == ContentStatus.Published)
            .OrderByDescending(x => x.IsHomePage)
            .ThenBy(x => x.SortOrder)
            .FirstOrDefaultAsync(ct);
        return p is null ? null : MapPageSummary(p);
    }

    public async Task<Result<PageDto>> SavePageAsync(PageDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Title))
            return Result<PageDto>.Failure("Page title is required.");

        var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(dto.Slug) ? dto.Title : dto.Slug);
        if (string.IsNullOrWhiteSpace(slug))
            return Result<PageDto>.Failure("A valid slug is required.");

        var dup = await db.Pages.AnyAsync(p => p.Slug == slug && p.Id != dto.Id, ct);
        if (dup)
            return Result<PageDto>.Failure($"A page with slug '{slug}' already exists.");

        Page entity;
        var isNew = dto.Id == Guid.Empty;
        if (isNew)
        {
            entity = new Page
            {
                AuthorId = currentUser.UserId,
                AuthorName = currentUser.UserName ?? currentUser.Email ?? "admin",
                CurrentVersion = 1
            };
            db.Pages.Add(entity);
        }
        else
        {
            entity = await db.Pages.FirstOrDefaultAsync(p => p.Id == dto.Id, ct) ?? null!;
            if (entity is null) return Result<PageDto>.Failure("Page not found.");
            entity.CurrentVersion++;
        }

        entity.Title = dto.Title.Trim();
        entity.Slug = slug;
        entity.Summary = dto.Summary?.Trim();
        entity.ContentHtml = dto.ContentHtml ?? string.Empty;
        entity.Template = string.IsNullOrWhiteSpace(dto.Template) ? "Default" : dto.Template.Trim();
        entity.FeaturedImageId = dto.FeaturedImageId;
        entity.Status = dto.Status;
        entity.IsHomePage = dto.IsHomePage;
        entity.SortOrder = dto.SortOrder;
        entity.ScheduledPublishAt = dto.ScheduledPublishAt;
        entity.MetaTitle = dto.MetaTitle?.Trim();
        entity.MetaDescription = dto.MetaDescription?.Trim();
        entity.MetaKeywords = dto.MetaKeywords?.Trim();
        entity.CanonicalUrl = dto.CanonicalUrl?.Trim();
        entity.OgImageUrl = dto.OgImageUrl?.Trim();

        if (dto.Status == ContentStatus.Published && !entity.PublishedAt.HasValue)
            entity.PublishedAt = DateTimeOffset.UtcNow;

        if (entity.IsHomePage)
        {
            var others = await db.Pages.Where(p => p.Id != entity.Id && p.IsHomePage).ToListAsync(ct);
            foreach (var o in others) o.IsHomePage = false;
        }

        db.PageRevisions.Add(new PageRevision
        {
            PageId = entity.Id,
            VersionNumber = entity.CurrentVersion,
            Title = entity.Title,
            Slug = entity.Slug,
            ContentHtml = entity.ContentHtml,
            Status = entity.Status,
            ChangeNote = dto.ChangeNote ?? (isNew ? "Initial version" : "Updated content"),
            CreatedBy = currentUser.UserName ?? currentUser.Email ?? "system"
        });

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(isNew ? "PageCreated" : "PageUpdated", nameof(Page), entity.Id.ToString(), new { entity.Title, entity.Slug, entity.Status }, ct);
        await audit.LogActivityAsync("CMS", $"{(isNew ? "Created" : "Updated")} page '{entity.Title}'", "bi-file-earmark-text", $"/Admin/Pages/Edit/{entity.Id}", ct);

        return Result<PageDto>.Success((await GetPageByIdAsync(entity.Id, ct))!);
    }

    public async Task<Result> SetPageStatusAsync(Guid id, ContentStatus status, CancellationToken ct = default)
    {
        var page = await db.Pages.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (page is null) return Result.Failure("Page not found.");
        page.Status = status;
        if (status == ContentStatus.Published) page.PublishedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("PageStatusChanged", nameof(Page), id.ToString(), new { Status = status.ToString() }, ct);
        return Result.Success();
    }

    public async Task<Result> DeletePageAsync(Guid id, CancellationToken ct = default)
    {
        var page = await db.Pages.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (page is null) return Result.Failure("Page not found.");
        db.Pages.Remove(page);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("PageDeleted", nameof(Page), id.ToString(), new { page.Title }, ct);
        return Result.Success();
    }

    // ── Posts ──────────────────────────────────────────────────
    public async Task<PagedResult<PostDto>> GetPostsAsync(QueryOptions options, bool publishedOnly = false, string? categorySlug = null, string? tagSlug = null, CancellationToken ct = default)
    {
        var query = db.Posts.AsNoTracking()
            .Include(p => p.Category)
            .Include(p => p.FeaturedImage)
            .Include(p => p.PostTags).ThenInclude(pt => pt.Tag)
            .AsQueryable();

        if (publishedOnly)
            query = query.Where(p => p.Status == ContentStatus.Published);

        if (!string.IsNullOrWhiteSpace(categorySlug))
            query = query.Where(p => p.Category != null && p.Category.Slug == categorySlug);

        if (!string.IsNullOrWhiteSpace(tagSlug))
            query = query.Where(p => p.PostTags.Any(pt => pt.Tag.Slug == tagSlug));

        if (!string.IsNullOrWhiteSpace(options.Search))
        {
            var term = options.Search.Trim();
            query = query.Where(p => p.Title.Contains(term) || (p.Excerpt != null && p.Excerpt.Contains(term)));
        }

        if (options.Filters.TryGetValue("status", out var statusStr) && Enum.TryParse<ContentStatus>(statusStr, true, out var status))
            query = query.Where(p => p.Status == status);

        var total = await query.CountAsync(ct);
        var page = options.NormalizedPage;
        var pageSize = options.NormalizedPageSize;

        var items = await query
            .OrderByDescending(p => p.PublishedAt ?? p.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p => MapPost(p))
            .ToListAsync(ct);

        return new PagedResult<PostDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<PostDto?> GetPostByIdAsync(Guid id, CancellationToken ct = default)
    {
        var p = await db.Posts.AsNoTracking()
            .Include(x => x.Category)
            .Include(x => x.FeaturedImage)
            .Include(x => x.PostTags).ThenInclude(pt => pt.Tag)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return p is null ? null : MapPost(p);
    }

    public async Task<PostDto?> GetPublishedPostBySlugAsync(string slug, CancellationToken ct = default)
    {
        var clean = SlugHelper.GenerateSlug(slug);
        var p = await db.Posts
            .Include(x => x.Category)
            .Include(x => x.FeaturedImage)
            .Include(x => x.PostTags).ThenInclude(pt => pt.Tag)
            .FirstOrDefaultAsync(x => x.Slug == clean && x.Status == ContentStatus.Published, ct);
        if (p is null) return null;
        p.ViewCount++;
        await db.SaveChangesAsync(ct);
        return MapPost(p);
    }

    public async Task<Result<PostDto>> SavePostAsync(PostDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Title))
            return Result<PostDto>.Failure("Post title is required.");

        var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(dto.Slug) ? dto.Title : dto.Slug);
        var dup = await db.Posts.AnyAsync(p => p.Slug == slug && p.Id != dto.Id, ct);
        if (dup)
            return Result<PostDto>.Failure($"A post with slug '{slug}' already exists.");

        Post entity;
        var isNew = dto.Id == Guid.Empty;
        if (isNew)
        {
            entity = new Post
            {
                AuthorId = currentUser.UserId,
                AuthorName = currentUser.UserName ?? currentUser.Email ?? "admin",
                CurrentVersion = 1
            };
            db.Posts.Add(entity);
        }
        else
        {
            entity = await db.Posts.Include(p => p.PostTags).FirstOrDefaultAsync(p => p.Id == dto.Id, ct) ?? null!;
            if (entity is null) return Result<PostDto>.Failure("Post not found.");
            entity.CurrentVersion++;
        }

        entity.Title = dto.Title.Trim();
        entity.Slug = slug;
        entity.Excerpt = dto.Excerpt?.Trim();
        entity.ContentHtml = dto.ContentHtml ?? string.Empty;
        entity.CategoryId = dto.CategoryId;
        entity.FeaturedImageId = dto.FeaturedImageId;
        entity.Status = dto.Status;
        entity.ScheduledPublishAt = dto.ScheduledPublishAt;
        entity.MetaTitle = dto.MetaTitle?.Trim();
        entity.MetaDescription = dto.MetaDescription?.Trim();
        entity.MetaKeywords = dto.MetaKeywords?.Trim();
        if (dto.Status == ContentStatus.Published && !entity.PublishedAt.HasValue)
            entity.PublishedAt = DateTimeOffset.UtcNow;

        if (entity.PostTags.Count > 0)
            db.PostTags.RemoveRange(entity.PostTags);
        foreach (var tagId in dto.TagIds.Distinct())
            db.PostTags.Add(new PostTag { PostId = entity.Id, TagId = tagId });

        db.PostRevisions.Add(new PostRevision
        {
            PostId = entity.Id,
            VersionNumber = entity.CurrentVersion,
            Title = entity.Title,
            ContentHtml = entity.ContentHtml,
            Status = entity.Status,
            ChangeNote = dto.ChangeNote ?? (isNew ? "Initial draft" : "Updated post"),
            CreatedBy = currentUser.UserName ?? currentUser.Email ?? "system"
        });

        await db.SaveChangesAsync(ct);
        await audit.LogAsync(isNew ? "PostCreated" : "PostUpdated", nameof(Post), entity.Id.ToString(), new { entity.Title, entity.Status }, ct);
        await audit.LogActivityAsync("Blog", $"{(isNew ? "Created" : "Updated")} post '{entity.Title}'", "bi-journal-richtext", $"/Admin/Posts/Edit/{entity.Id}", ct);

        return Result<PostDto>.Success((await GetPostByIdAsync(entity.Id, ct))!);
    }

    public async Task<Result> SetPostStatusAsync(Guid id, ContentStatus status, CancellationToken ct = default)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (post is null) return Result.Failure("Post not found.");
        post.Status = status;
        if (status == ContentStatus.Published) post.PublishedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> DeletePostAsync(Guid id, CancellationToken ct = default)
    {
        var post = await db.Posts.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (post is null) return Result.Failure("Post not found.");
        db.Posts.Remove(post);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("PostDeleted", nameof(Post), id.ToString(), new { post.Title }, ct);
        return Result.Success();
    }

    // ── Categories & Tags ──────────────────────────────────────
    public Task<List<CategoryDto>> GetCategoriesAsync(CancellationToken ct = default) =>
        db.Categories.AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Slug = c.Slug,
                Description = c.Description,
                ParentCategoryId = c.ParentCategoryId,
                ParentCategoryName = c.ParentCategory != null ? c.ParentCategory.Name : null,
                PostCount = c.Posts.Count(p => !p.IsDeleted)
            }).ToListAsync(ct);

    public async Task<Result<CategoryDto>> SaveCategoryAsync(CategoryDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return Result<CategoryDto>.Failure("Category name is required.");
        var slug = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(dto.Slug) ? dto.Name : dto.Slug);
        var entity = dto.Id == Guid.Empty
            ? new Category()
            : await db.Categories.FirstOrDefaultAsync(c => c.Id == dto.Id, ct);
        if (entity is null) return Result<CategoryDto>.Failure("Category not found.");

        entity.Name = dto.Name.Trim();
        entity.Slug = slug;
        entity.Description = dto.Description?.Trim();
        entity.ParentCategoryId = dto.ParentCategoryId;
        if (dto.Id == Guid.Empty) db.Categories.Add(entity);
        await db.SaveChangesAsync(ct);
        return Result<CategoryDto>.Success(new CategoryDto { Id = entity.Id, Name = entity.Name, Slug = entity.Slug, Description = entity.Description });
    }

    public async Task<Result> DeleteCategoryAsync(Guid id, CancellationToken ct = default)
    {
        var c = await db.Categories.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return Result.Failure("Category not found.");
        db.Categories.Remove(c);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<List<TagDto>> GetTagsAsync(CancellationToken ct = default) =>
        db.Tags.AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TagDto { Id = t.Id, Name = t.Name, Slug = t.Slug, PostCount = t.PostTags.Count })
            .ToListAsync(ct);

    public async Task<Result<TagDto>> SaveTagAsync(TagDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return Result<TagDto>.Failure("Tag name is required.");
        var slug = SlugHelper.GenerateSlug(dto.Name);
        var entity = dto.Id == Guid.Empty ? new Tag() : await db.Tags.FirstOrDefaultAsync(t => t.Id == dto.Id, ct);
        if (entity is null) return Result<TagDto>.Failure("Tag not found.");
        entity.Name = dto.Name.Trim();
        entity.Slug = slug;
        if (dto.Id == Guid.Empty) db.Tags.Add(entity);
        await db.SaveChangesAsync(ct);
        return Result<TagDto>.Success(new TagDto { Id = entity.Id, Name = entity.Name, Slug = entity.Slug });
    }

    public async Task<Result> DeleteTagAsync(Guid id, CancellationToken ct = default)
    {
        var t = await db.Tags.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return Result.Failure("Tag not found.");
        db.Tags.Remove(t);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ── Menus ──────────────────────────────────────────────────
    public async Task<List<MenuDto>> GetMenusAsync(CancellationToken ct = default)
    {
        var menus = await db.Menus.AsNoTracking()
            .Include(m => m.Items.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder))
                .ThenInclude(i => i.Page)
            .OrderBy(m => m.Location).ThenBy(m => m.Name)
            .ToListAsync(ct);
        return menus.Select(m => MapMenu(m, enabledOnly: false)).ToList();
    }

    public async Task<MenuDto?> GetMenuByCodeAsync(string code, bool enabledOnly = false, CancellationToken ct = default)
    {
        var menu = await db.Menus.AsNoTracking()
            .Include(m => m.Items.Where(i => !i.IsDeleted).OrderBy(i => i.SortOrder))
                .ThenInclude(i => i.Page)
            .FirstOrDefaultAsync(m => m.Code == code && (!enabledOnly || m.IsActive), ct);
        return menu is null ? null : MapMenu(menu, enabledOnly);
    }

    public async Task<Result<MenuDto>> SaveMenuAsync(MenuDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return Result<MenuDto>.Failure("Menu name is required.");
        var code = SlugHelper.GenerateSlug(string.IsNullOrWhiteSpace(dto.Code) ? dto.Name : dto.Code);
        var entity = dto.Id == Guid.Empty ? new Menu() : await db.Menus.FirstOrDefaultAsync(m => m.Id == dto.Id, ct);
        if (entity is null) return Result<MenuDto>.Failure("Menu not found.");
        entity.Name = dto.Name.Trim();
        entity.Code = code;
        entity.Location = dto.Location;
        entity.Description = dto.Description?.Trim();
        entity.IsActive = dto.IsActive;
        if (dto.Id == Guid.Empty) db.Menus.Add(entity);
        await db.SaveChangesAsync(ct);
        return Result<MenuDto>.Success(MapMenu(entity, false));
    }

    public async Task<Result<MenuItemDto>> SaveMenuItemAsync(MenuItemDto dto, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dto.Title)) return Result<MenuItemDto>.Failure("Menu item title is required.");
        var entity = dto.Id == Guid.Empty ? new MenuItem { MenuId = dto.MenuId } : await db.MenuItems.FirstOrDefaultAsync(i => i.Id == dto.Id, ct);
        if (entity is null) return Result<MenuItemDto>.Failure("Menu item not found.");
        entity.ParentItemId = dto.ParentItemId;
        entity.Title = dto.Title.Trim();
        entity.PageId = dto.PageId;
        entity.Url = dto.Url?.Trim();
        entity.Icon = dto.Icon?.Trim();
        entity.OpenInNewTab = dto.OpenInNewTab;
        entity.IsEnabled = dto.IsEnabled;
        entity.SortOrder = dto.SortOrder;
        if (dto.Id == Guid.Empty) db.MenuItems.Add(entity);
        await db.SaveChangesAsync(ct);
        return Result<MenuItemDto>.Success(new MenuItemDto { Id = entity.Id, MenuId = entity.MenuId, Title = entity.Title, Url = entity.Url, SortOrder = entity.SortOrder, IsEnabled = entity.IsEnabled });
    }

    public async Task<Result> DeleteMenuItemAsync(Guid itemId, CancellationToken ct = default)
    {
        var item = await db.MenuItems.FirstOrDefaultAsync(i => i.Id == itemId, ct);
        if (item is null) return Result.Failure("Menu item not found.");
        db.MenuItems.Remove(item);
        await db.SaveChangesAsync(ct);
        return Result.Success();
    }

    // ── Media ──────────────────────────────────────────────────
    public Task<List<MediaFolderDto>> GetMediaFoldersAsync(CancellationToken ct = default) =>
        db.MediaFolders.AsNoTracking()
            .OrderBy(f => f.Name)
            .Select(f => new MediaFolderDto { Id = f.Id, Name = f.Name, ParentFolderId = f.ParentFolderId, FileCount = f.Files.Count(x => !x.IsDeleted) })
            .ToListAsync(ct);

    public async Task<Result<MediaFolderDto>> CreateMediaFolderAsync(string name, Guid? parentId = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result<MediaFolderDto>.Failure("Folder name is required.");
        var folder = new MediaFolder { Name = name.Trim(), ParentFolderId = parentId };
        db.MediaFolders.Add(folder);
        await db.SaveChangesAsync(ct);
        return Result<MediaFolderDto>.Success(new MediaFolderDto { Id = folder.Id, Name = folder.Name, ParentFolderId = folder.ParentFolderId });
    }

    public async Task<PagedResult<MediaFileDto>> GetMediaFilesAsync(QueryOptions options, Guid? folderId = null, MediaCategory? category = null, CancellationToken ct = default)
    {
        var query = db.MediaFiles.AsNoTracking().Include(m => m.Folder).AsQueryable();
        if (folderId.HasValue) query = query.Where(m => m.FolderId == folderId.Value);
        if (category.HasValue) query = query.Where(m => m.Category == category.Value);
        if (!string.IsNullOrWhiteSpace(options.Search))
        {
            var term = options.Search.Trim();
            query = query.Where(m => m.OriginalFileName.Contains(term) || (m.AltText != null && m.AltText.Contains(term)));
        }

        var total = await query.CountAsync(ct);
        var page = options.NormalizedPage;
        var pageSize = options.NormalizedPageSize;
        var items = await query
            .OrderByDescending(m => m.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(m => new MediaFileDto
            {
                Id = m.Id,
                FileName = m.FileName,
                OriginalFileName = m.OriginalFileName,
                PublicUrl = m.PublicUrl,
                ContentType = m.ContentType,
                Extension = m.Extension,
                SizeBytes = m.SizeBytes,
                Category = m.Category,
                AltText = m.AltText,
                Caption = m.Caption,
                FolderId = m.FolderId,
                FolderName = m.Folder != null ? m.Folder.Name : null,
                CreatedAt = m.CreatedAt
            }).ToListAsync(ct);

        return new PagedResult<MediaFileDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }

    public async Task<Result> DeleteMediaFileAsync(Guid id, CancellationToken ct = default)
    {
        var file = await db.MediaFiles.FirstOrDefaultAsync(m => m.Id == id, ct);
        if (file is null) return Result.Failure("Media file not found.");
        await fileStorage.DeleteFileAsync(file.StoredPath, ct);
        db.MediaFiles.Remove(file);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync("MediaDeleted", nameof(MediaFile), id.ToString(), new { file.OriginalFileName }, ct);
        return Result.Success();
    }

    public async Task<int> PublishDueScheduledContentAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var duePages = await db.Pages.Where(p => p.Status == ContentStatus.Scheduled && p.ScheduledPublishAt <= now).ToListAsync(ct);
        var duePosts = await db.Posts.Where(p => p.Status == ContentStatus.Scheduled && p.ScheduledPublishAt <= now).ToListAsync(ct);

        foreach (var p in duePages) { p.Status = ContentStatus.Published; p.PublishedAt = now; }
        foreach (var p in duePosts) { p.Status = ContentStatus.Published; p.PublishedAt = now; }

        if (duePages.Count + duePosts.Count > 0)
            await db.SaveChangesAsync(ct);

        return duePages.Count + duePosts.Count;
    }

    private static PageDto MapPageSummary(Page p) => new()
    {
        Id = p.Id,
        Title = p.Title,
        Slug = p.Slug,
        Summary = p.Summary,
        ContentHtml = p.ContentHtml,
        Template = p.Template,
        FeaturedImageId = p.FeaturedImageId,
        FeaturedImageUrl = p.FeaturedImage?.PublicUrl,
        Status = p.Status,
        IsHomePage = p.IsHomePage,
        SortOrder = p.SortOrder,
        AuthorName = p.AuthorName,
        PublishedAt = p.PublishedAt,
        ScheduledPublishAt = p.ScheduledPublishAt,
        MetaTitle = p.MetaTitle,
        MetaDescription = p.MetaDescription,
        MetaKeywords = p.MetaKeywords,
        CanonicalUrl = p.CanonicalUrl,
        OgImageUrl = p.OgImageUrl,
        CurrentVersion = p.CurrentVersion,
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt
    };

    private static PostDto MapPost(Post p) => new()
    {
        Id = p.Id,
        Title = p.Title,
        Slug = p.Slug,
        Excerpt = p.Excerpt,
        ContentHtml = p.ContentHtml,
        CategoryId = p.CategoryId,
        CategoryName = p.Category?.Name,
        FeaturedImageId = p.FeaturedImageId,
        FeaturedImageUrl = p.FeaturedImage?.PublicUrl,
        Status = p.Status,
        AuthorName = p.AuthorName,
        PublishedAt = p.PublishedAt,
        ScheduledPublishAt = p.ScheduledPublishAt,
        MetaTitle = p.MetaTitle,
        MetaDescription = p.MetaDescription,
        MetaKeywords = p.MetaKeywords,
        ViewCount = p.ViewCount,
        CurrentVersion = p.CurrentVersion,
        TagIds = p.PostTags.Select(pt => pt.TagId).ToList(),
        TagNames = p.PostTags.Where(pt => pt.Tag != null).Select(pt => pt.Tag.Name).ToList(),
        CreatedAt = p.CreatedAt,
        UpdatedAt = p.UpdatedAt
    };

    private static MenuDto MapMenu(Menu m, bool enabledOnly)
    {
        var items = m.Items.Where(i => !enabledOnly || i.IsEnabled).OrderBy(i => i.SortOrder).ToList();
        var dtoMap = items.ToDictionary(i => i.Id, i => new MenuItemDto
        {
            Id = i.Id,
            MenuId = i.MenuId,
            ParentItemId = i.ParentItemId,
            Title = i.Title,
            Url = i.Page != null ? (i.Page.IsHomePage ? "/" : $"/page/{i.Page.Slug}") : i.Url,
            PageId = i.PageId,
            PageTitle = i.Page?.Title,
            Icon = i.Icon,
            OpenInNewTab = i.OpenInNewTab,
            IsEnabled = i.IsEnabled,
            SortOrder = i.SortOrder
        });

        var roots = new List<MenuItemDto>();
        foreach (var item in items)
        {
            var d = dtoMap[item.Id];
            if (item.ParentItemId.HasValue && dtoMap.TryGetValue(item.ParentItemId.Value, out var parent))
                parent.Children.Add(d);
            else
                roots.Add(d);
        }

        return new MenuDto
        {
            Id = m.Id,
            Name = m.Name,
            Code = m.Code,
            Location = m.Location,
            Description = m.Description,
            IsActive = m.IsActive,
            Items = roots
        };
    }
}
