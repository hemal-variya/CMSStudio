using CMSStudio.Application.DTOs;
using FluentValidation;

namespace CMSStudio.Application.Validators;

public class PageDtoValidator : AbstractValidator<PageDto>
{
    public PageDtoValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Slug).MaximumLength(220);
        RuleFor(x => x.MetaTitle).MaximumLength(160);
        RuleFor(x => x.MetaDescription).MaximumLength(320);
    }
}

public class PostDtoValidator : AbstractValidator<PostDto>
{
    public PostDtoValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(220);
        RuleFor(x => x.Slug).MaximumLength(240);
        RuleFor(x => x.Excerpt).MaximumLength(500);
    }
}

public class DynamicModuleSaveValidator : AbstractValidator<DynamicModuleSaveRequest>
{
    public DynamicModuleSaveValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.PluralName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Icon).NotEmpty().MaximumLength(60);
        RuleFor(x => x.NavigationGroup).NotEmpty().MaximumLength(60);
        RuleFor(x => x.DefaultPageSize).InclusiveBetween(5, 200);
        RuleFor(x => x.AutoNumberPrefix).MaximumLength(16);
    }
}

public class DynamicFieldSaveValidator : AbstractValidator<DynamicFieldSaveRequest>
{
    public DynamicFieldSaveValidator()
    {
        RuleFor(x => x.DynamicModuleId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MaximumLength(64);
        RuleFor(x => x.Label).NotEmpty().MaximumLength(100);
        RuleFor(x => x.ColumnSpan).InclusiveBetween(2, 12);
        RuleFor(x => x.MaxLength).GreaterThan(0).When(x => x.MaxLength.HasValue);
    }
}

public class FormDefinitionValidator : AbstractValidator<FormDefinitionDto>
{
    public FormDefinitionValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.SubmitButtonText).NotEmpty().MaximumLength(60);
    }
}

public class WorkflowValidator : AbstractValidator<WorkflowDto>
{
    public WorkflowValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(140);
    }
}
