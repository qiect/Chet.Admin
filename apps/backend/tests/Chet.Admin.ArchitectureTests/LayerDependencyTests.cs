using System.Reflection;
using Chet.Admin.Api.Controllers;
using Chet.Admin.Application.Abstractions;
using Chet.Admin.Domain.Identity;
using Chet.Admin.Infrastructure.Persistence;

namespace Chet.Admin.ArchitectureTests;

/// <summary>
/// 架构分层依赖测试，通过反射检查各层程序集的引用关系，验证领域层、应用层、基础设施层与 API 层遵守单向依赖的分层约束。
/// </summary>
public class LayerDependencyTests
{
    /// <summary>
    /// 验证领域层程序集不引用应用层、基础设施层、API 层以及 Entity Framework Core，确保领域模型保持独立纯净。
    /// </summary>
    [Fact]
    public void Domain_must_not_reference_other_layers_or_orm()
    {
        var references = ReferencedAssemblyNames(typeof(UserEntity).Assembly);

        Assert.DoesNotContain("Chet.Admin.Application", references);
        Assert.DoesNotContain("Chet.Admin.Infrastructure", references);
        Assert.DoesNotContain("Chet.Admin.Api", references);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", references);
    }

    /// <summary>
    /// 验证应用层程序集不引用基础设施层、API 层、ASP.NET Core 相关程序集及 AutoMapper，防止基础设施细节泄漏到应用层。
    /// </summary>
    [Fact]
    public void Application_must_not_reference_infrastructure_or_api()
    {
        var references = ReferencedAssemblyNames(typeof(IMapper).Assembly);

        Assert.DoesNotContain("Chet.Admin.Infrastructure", references);
        Assert.DoesNotContain("Chet.Admin.Api", references);
        Assert.DoesNotContain(references, name => name.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal));
        Assert.DoesNotContain("AutoMapper", references);
    }

    /// <summary>
    /// 验证基础设施层程序集依赖应用层与领域层，且不反向引用 API 层。
    /// </summary>
    [Fact]
    public void Infrastructure_must_depend_on_application_and_domain_only()
    {
        var references = ReferencedAssemblyNames(typeof(AppDbContext).Assembly);

        Assert.Contains("Chet.Admin.Application", references);
        Assert.Contains("Chet.Admin.Domain", references);
        Assert.DoesNotContain("Chet.Admin.Api", references);
    }

    /// <summary>
    /// 验证 API 层作为组合根同时引用应用层与基础设施层，以便在启动时完成依赖装配。
    /// </summary>
    [Fact]
    public void Api_is_the_composition_root_referencing_application_and_infrastructure()
    {
        var references = ReferencedAssemblyNames(typeof(HealthController).Assembly);

        Assert.Contains("Chet.Admin.Application", references);
        Assert.Contains("Chet.Admin.Infrastructure", references);
    }

    /// <summary>
    /// 读取指定程序集直接引用的程序集名称，并构造成忽略大小写的集合供断言使用。
    /// </summary>
    private static HashSet<string> ReferencedAssemblyNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
}
