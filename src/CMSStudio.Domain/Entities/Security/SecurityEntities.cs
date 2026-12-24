using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;

namespace CMSStudio.Domain.Entities.Security;

public class Tenant : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Domain { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Permission : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string? Description { get; set; }

    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    public ICollection<UserPermission> UserPermissions { get; set; } = new List<UserPermission>();
}

public class RolePermission : BaseEntity
{
    public string RoleId { get; set; } = string.Empty;
    public Guid PermissionId { get; set; }
    public Permission Permission { get; set; } = null!;
    public DateTimeOffset GrantedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class UserPermission : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public Guid PermissionId { get; set; }
    public Permission Permission { get; set; } = null!;
    public bool IsGranted { get; set; } = true;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class ModulePermission : AuditableEntity
{
    public string RoleId { get; set; } = string.Empty;
    public Guid DynamicModuleId { get; set; }
    public bool CanView { get; set; }
    public bool CanCreate { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanExport { get; set; }
    public bool CanImport { get; set; }
    public RecordAccessScope RecordScope { get; set; } = RecordAccessScope.All;
    public string? HiddenFieldsJson { get; set; }
    public string? ReadOnlyFieldsJson { get; set; }
}

public class LoginHistory : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public string? UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public bool Succeeded { get; set; }
    public string? FailureReason { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset AttemptedAt { get; set; } = DateTimeOffset.UtcNow;
}
