namespace CMSStudio.Domain.Enums;

public enum ContentStatus
{
    Draft = 0,
    PendingReview = 1,
    Scheduled = 2,
    Published = 3,
    Archived = 4
}

public enum DynamicFieldType
{
    Text = 0,
    Textarea = 1,
    Integer = 2,
    Decimal = 3,
    Currency = 4,
    Email = 5,
    Phone = 6,
    Url = 7,
    Date = 8,
    DateTime = 9,
    Boolean = 10,
    Dropdown = 11,
    MultiSelect = 12,
    Radio = 13,
    Checkbox = 14,
    File = 15,
    Image = 16,
    RichText = 17,
    Lookup = 18,
    Relation = 19,
    AutoNumber = 20,
    Formula = 21
}

public enum RelationshipType
{
    OneToOne = 0,
    OneToMany = 1,
    ManyToMany = 2
}

public enum RecordAccessScope
{
    All = 0,
    Own = 1,
    None = 2
}

public enum MediaCategory
{
    Image = 0,
    Document = 1,
    Video = 2,
    Audio = 3,
    Archive = 4,
    Other = 5
}

public enum WorkflowTriggerType
{
    RecordCreated = 0,
    RecordUpdated = 1,
    StatusChanged = 2,
    Scheduled = 3,
    FormSubmitted = 4
}

public enum WorkflowActionType
{
    SendEmail = 0,
    CreateNotification = 1,
    AssignOwner = 2,
    UpdateField = 3,
    SendWebhook = 4
}

public enum WorkflowExecutionStatus
{
    Pending = 0,
    Succeeded = 1,
    Failed = 2,
    Skipped = 3
}

public enum ReportChartType
{
    Bar = 0,
    Line = 1,
    Pie = 2,
    Doughnut = 3,
    Table = 4
}

public enum ReportAggregateType
{
    Count = 0,
    Sum = 1,
    Average = 2,
    Min = 3,
    Max = 4
}

public enum MenuLocation
{
    Header = 0,
    Footer = 1,
    Sidebar = 2
}
