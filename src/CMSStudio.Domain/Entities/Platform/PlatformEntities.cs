using CMSStudio.Domain.Common;
using CMSStudio.Domain.Enums;

namespace CMSStudio.Domain.Entities.Platform;

public class FormDefinition : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string SubmitButtonText { get; set; } = "Submit";
    public string SuccessMessage { get; set; } = "Thank you! Your submission has been received.";
    public Guid? TargetModuleId { get; set; }
    public string? NotificationEmail { get; set; }
    public bool IsPublished { get; set; }
    public bool EnableHoneypot { get; set; } = true;

    public ICollection<FormField> Fields { get; set; } = new List<FormField>();
    public ICollection<FormSubmission> Submissions { get; set; } = new List<FormSubmission>();
}

public class FormField : BaseEntity
{
    public Guid FormDefinitionId { get; set; }
    public FormDefinition FormDefinition { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public DynamicFieldType FieldType { get; set; } = DynamicFieldType.Text;
    public bool IsRequired { get; set; }
    public string? Placeholder { get; set; }
    public string? OptionsCsv { get; set; }
    public string? TargetModuleFieldName { get; set; }
    public int SortOrder { get; set; }
}

public class FormSubmission : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public Guid FormDefinitionId { get; set; }
    public FormDefinition FormDefinition { get; set; } = null!;
    public string DataJson { get; set; } = "{}";
    public Guid? CreatedDynamicRecordId { get; set; }
    public string? SubmitterIp { get; set; }
    public string? UserAgent { get; set; }
    public DateTimeOffset SubmittedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Workflow : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid? DynamicModuleId { get; set; }
    public Guid? FormDefinitionId { get; set; }
    public WorkflowTriggerType TriggerType { get; set; } = WorkflowTriggerType.RecordCreated;
    public bool IsActive { get; set; } = true;
    public string? CronExpression { get; set; }

    public ICollection<WorkflowRule> Rules { get; set; } = new List<WorkflowRule>();
    public ICollection<WorkflowAction> Actions { get; set; } = new List<WorkflowAction>();
    public ICollection<WorkflowExecution> Executions { get; set; } = new List<WorkflowExecution>();
}

public class WorkflowRule : BaseEntity
{
    public Guid WorkflowId { get; set; }
    public Workflow Workflow { get; set; } = null!;
    public string FieldName { get; set; } = string.Empty;
    public string Operator { get; set; } = "Equals"; // Equals, NotEquals, Contains, GreaterThan, LessThan, IsEmpty, IsNotEmpty
    public string? CompareValue { get; set; }
    public int SortOrder { get; set; }
}

public class WorkflowAction : BaseEntity
{
    public Guid WorkflowId { get; set; }
    public Workflow Workflow { get; set; } = null!;
    public WorkflowActionType ActionType { get; set; }
    public string ConfigJson { get; set; } = "{}";
    public int SortOrder { get; set; }
}

public class WorkflowExecution : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public Guid WorkflowId { get; set; }
    public Workflow Workflow { get; set; } = null!;
    public Guid? TargetRecordId { get; set; }
    public WorkflowExecutionStatus Status { get; set; }
    public string? Details { get; set; }
    public DateTimeOffset ExecutedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class ReportDefinition : AuditableEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public Guid DynamicModuleId { get; set; }
    public string? GroupByFieldName { get; set; }
    public string? MetricFieldName { get; set; }
    public ReportAggregateType AggregateType { get; set; } = ReportAggregateType.Count;
    public ReportChartType ChartType { get; set; } = ReportChartType.Bar;
    public string? FilterJson { get; set; }
    public bool ShowOnDashboard { get; set; }
}

public class DashboardWidget : AuditableEntity
{
    public string Title { get; set; } = string.Empty;
    public string WidgetKey { get; set; } = string.Empty;
    public string WidgetType { get; set; } = "Metric"; // Metric, Chart, List
    public int ColumnSpan { get; set; } = 3;
    public int SortOrder { get; set; }
    public bool IsEnabled { get; set; } = true;
    public string? RoleName { get; set; }
    public string? ConfigJson { get; set; }
}

public class Notification : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public string UserId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Type { get; set; } = "Info"; // Info, Success, Warning, Danger
    public string? LinkUrl { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class EmailTemplate : AuditableEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string BodyHtml { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public class AppSetting : AuditableEntity
{
    public string Key { get; set; } = string.Empty;
    public string? Value { get; set; }
    public string Category { get; set; } = "General";
    public bool IsSecret { get; set; }
    public string? Description { get; set; }
}

public class AuditLog : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string? ChangesJson { get; set; }
    public string? IpAddress { get; set; }
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.UtcNow;
}

public class ActivityLog : BaseEntity, ITenantEntity
{
    public Guid TenantId { get; set; } = AuditableEntity.DefaultTenantId;
    public string? UserId { get; set; }
    public string? UserName { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public string? Icon { get; set; } = "bi-activity";
    public string? LinkUrl { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
