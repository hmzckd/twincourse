using NetArchTest.Rules;
using TwinCourse.Monolith.Data;

namespace TwinCourse.Monolith.Tests;

public sealed class ModuleBoundaryTests
{
    private const string Modules = "TwinCourse.Monolith.Modules";

    private static readonly string[] AllModules = ["Catalog", "Wallet", "Enrollment", "Notification"];

    public static TheoryData<string> ModuleNames => new(AllModules);

    [Theory]
    [MemberData(nameof(ModuleNames))]
    public void Only_the_module_itself_may_use_its_internals(string module)
    {
        var result = Types.InAssembly(typeof(MonolithDbContext).Assembly)
            .That().DoNotResideInNamespace($"{Modules}.{module}")
            .Should().NotHaveDependencyOnAny($"{Modules}.{module}.Internal")
            .GetResult();

        Assert.True(result.IsSuccessful,
            $"These types reach into {module}.Internal: {string.Join(", ", result.FailingTypes?.Select(t => t.FullName) ?? [])}");
    }

    [Fact]
    public void Every_module_has_a_public_part_and_an_internal_part()
    {
        var namespaces = Types.InAssembly(typeof(MonolithDbContext).Assembly)
            .That().ResideInNamespace(Modules)
            .GetTypes()
            .Select(t => t.ReflectionType.Namespace!)
            .ToHashSet();

        foreach (var module in AllModules)
        {
            Assert.Contains($"{Modules}.{module}", namespaces);
            Assert.Contains($"{Modules}.{module}.Internal", namespaces);
        }
    }
}
