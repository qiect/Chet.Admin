using System.Reflection;
using Chet.Admin.Api.Controllers;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Domain.Identity;
using Chet.Admin.Infrastructure.Persistence;

namespace Chet.Admin.ArchitectureTests;

public class LayerDependencyTests
{
    [Fact]
    public void Domain_must_not_reference_other_layers_or_orm()
    {
        var references = ReferencedAssemblyNames(typeof(UserEntity).Assembly);

        Assert.DoesNotContain("Chet.Admin.Application", references);
        Assert.DoesNotContain("Chet.Admin.Infrastructure", references);
        Assert.DoesNotContain("Chet.Admin.Api", references);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", references);
    }

    [Fact]
    public void Application_must_not_reference_infrastructure_or_api()
    {
        var references = ReferencedAssemblyNames(typeof(IMapper).Assembly);

        Assert.DoesNotContain("Chet.Admin.Infrastructure", references);
        Assert.DoesNotContain("Chet.Admin.Api", references);
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain("AutoMapper", references);
    }

    [Fact]
    public void Infrastructure_must_depend_on_application_and_domain_only()
    {
        var references = ReferencedAssemblyNames(typeof(AppDbContext).Assembly);

        Assert.Contains("Chet.Admin.Application", references);
        Assert.Contains("Chet.Admin.Domain", references);
        Assert.DoesNotContain("Chet.Admin.Api", references);
    }

    [Fact]
    public void Api_is_the_composition_root_referencing_application_and_infrastructure()
    {
        var references = ReferencedAssemblyNames(typeof(HealthController).Assembly);

        Assert.Contains("Chet.Admin.Application", references);
        Assert.Contains("Chet.Admin.Infrastructure", references);
    }

    private static HashSet<string> ReferencedAssemblyNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
