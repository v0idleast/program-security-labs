using System.Reflection;
using StudyForge.Application.Abstractions;
using StudyForge.Domain.Exceptions;

namespace StudyForge.Application.Tests.Architecture;

/// <summary>
/// Guards the clean-architecture rule: dependencies point inward only.
/// </summary>
public sealed class LayerDependencyTests
{
    private static readonly Assembly DomainAssembly = typeof(DomainException).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IClock).Assembly;

    [Fact]
    public void Domain_DependsOnlyOnTheBaseClassLibrary()
    {
        ReferencedAssemblyNames(DomainAssembly)
            .Should().OnlyContain(name => IsBaseClassLibrary(name));
    }

    [Fact]
    public void Application_DependsOnlyOnDomainAndTheBaseClassLibrary()
    {
        ReferencedAssemblyNames(ApplicationAssembly)
            .Should().OnlyContain(name => IsBaseClassLibrary(name) || name == DomainAssembly.GetName().Name);
    }

    private static IEnumerable<string> ReferencedAssemblyNames(Assembly assembly) =>
        assembly.GetReferencedAssemblies().Select(a => a.Name!);

    private static bool IsBaseClassLibrary(string name) =>
        name is "netstandard" or "mscorlib" || name.StartsWith("System", StringComparison.Ordinal);
}
