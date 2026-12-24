namespace CMSStudio.ArchitectureTests;

public class CleanArchitectureTests
{
    [Fact]
    public void Domain_HasNoDependencyOn_OuterLayers()
    {
        var domainAssembly = typeof(CMSStudio.Domain.Common.BaseEntity).Assembly;
        var refs = domainAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain("CMSStudio.Application", refs);
        Assert.DoesNotContain("CMSStudio.Infrastructure", refs);
        Assert.DoesNotContain("CMSStudio.Web", refs);
        Assert.DoesNotContain("CMSStudio.API", refs);
        Assert.DoesNotContain(refs, r => r.StartsWith("Microsoft.EntityFrameworkCore"));
    }

    [Fact]
    public void Application_HasNoDependencyOn_InfrastructureOrPresentation()
    {
        var appAssembly = typeof(CMSStudio.Application.DependencyInjection).Assembly;
        var refs = appAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain("CMSStudio.Infrastructure", refs);
        Assert.DoesNotContain("CMSStudio.Web", refs);
        Assert.DoesNotContain("CMSStudio.API", refs);
    }

    [Fact]
    public void Infrastructure_HasNoDependencyOn_Presentation()
    {
        var infraAssembly = typeof(CMSStudio.Infrastructure.DependencyInjection).Assembly;
        var refs = infraAssembly.GetReferencedAssemblies().Select(a => a.Name!).ToList();

        Assert.DoesNotContain("CMSStudio.Web", refs);
        Assert.DoesNotContain("CMSStudio.API", refs);
    }
}
