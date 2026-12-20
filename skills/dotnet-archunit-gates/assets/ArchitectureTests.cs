// Original ArchUnitNET Clean Architecture boundary test template (<= .NET 10)
// Package: TngTech.ArchUnitNET.xUnit (Apache-2.0)
using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnit;
using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace MyApp.ArchitectureTests;

// Note: xUnit requires `public` on test classes; default non-API app/helper classes to `internal sealed`.
public sealed class LayerBoundaryTests
{
    private static readonly Architecture Architecture = new ArchLoader()
        .LoadAssemblies(
            typeof(MyApp.Domain.AssemblyMarker).Assembly,
            typeof(MyApp.Infrastructure.AssemblyMarker).Assembly)
        .Build();

    private static readonly IObjectProvider<IType> DomainLayer =
        Types().That().ResideInNamespaceMatching(@"^MyApp\.Domain").As("Domain");

    private static readonly IObjectProvider<IType> InfrastructureLayer =
        Types().That().ResideInNamespaceMatching(@"^MyApp\.Infrastructure").As("Infrastructure");

    [Fact]
    public void Domain_Should_Not_Depend_On_Infrastructure()
    {
        Types().That().Are(DomainLayer)
            .Should().NotDependOnAny(InfrastructureLayer)
            .Check(Architecture);
    }
}
