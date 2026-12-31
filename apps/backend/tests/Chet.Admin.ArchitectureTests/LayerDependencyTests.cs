using System.Reflection;
using Chet.Admin.Application.Mappings;
using Chet.Admin.Domain.User;
using Chet.Admin.Infrastructure.Persistence;
using Chet.Admin.Api.Controllers;
using Chet.Admin.Application.Runtime.Modules.Identity.Services.User;

namespace Chet.Admin.ArchitectureTests;

public class LayerDependencyTests
{
    [Fact]
    public void Domain_must_not_reference_application_infrastructure_or_api()
    {
        var references = ReferencedAssemblyNames(typeof(UserEntity).Assembly);

        Assert.DoesNotContain("Chet.Admin.Application", references);
        Assert.DoesNotContain("Chet.Admin.Application.Runtime", references);
        Assert.DoesNotContain("Chet.Admin.Infrastructure", references);
        Assert.DoesNotContain("Chet.Admin.Api", references);
    }

    [Fact]
    public void Application_must_not_reference_ef_core_or_infrastructure()
    {
        var references = ReferencedAssemblyNames(typeof(IMapper).Assembly);

        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", references);
        Assert.DoesNotContain("Chet.Admin.Infrastructure", references);
        Assert.DoesNotContain("Chet.Admin.Application.Runtime", references);
        Assert.DoesNotContain("AutoMapper", references);
    }

    [Fact]
    public void Runtime_may_reference_application_and_ef_but_application_must_remain_the_port()
    {
        var runtimeReferences = ReferencedAssemblyNames(typeof(UserService).Assembly);
        var applicationReferences = ReferencedAssemblyNames(typeof(IMapper).Assembly);

        Assert.Contains("Chet.Admin.Application", runtimeReferences);
        Assert.Contains("Microsoft.EntityFrameworkCore", runtimeReferences);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", applicationReferences);
    }

    [Fact]
    public void Api_must_reference_runtime_and_infrastructure()
    {
        var references = ReferencedAssemblyNames(typeof(HealthController).Assembly);

        Assert.Contains("Chet.Admin.Application", references);
        Assert.Contains("Chet.Admin.Application.Runtime", references);
        Assert.Contains("Chet.Admin.Infrastructure", references);
    }

    private static HashSet<string> ReferencedAssemblyNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
