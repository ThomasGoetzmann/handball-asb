using ArchUnitNET.Domain;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using static ArchUnitNET.Fluent.ArchRuleDefinition;
using ArchModel = ArchUnitNET.Domain.Architecture;
using ClrAssembly = System.Reflection.Assembly;

namespace HandballAsb.Web.Tests.Architecture;

/// <summary>Règles de dépendances entre dossiers de <c>HandballAsb.Web</c>, voir CONSTRAINTS.md.</summary>
[Trait("Category", "Architecture")]
public class ArchitectureTests
{
    private const string Root = @"^HandballAsb\.Web\.";
    private static readonly ClrAssembly WebAssembly = typeof(App).Assembly;

    // Les assemblies Supabase sont chargées aussi : sans elles, les règles qui les interdisent ne verraient rien.
    private static readonly ArchModel Model = new ArchLoader()
        .LoadAssemblies([WebAssembly, .. WebAssembly.GetReferencedAssemblies().Where(a => a.Name!.StartsWith("Supabase")).Select(ClrAssembly.Load)])
        .Build();

    [Fact]
    public void LUiPasseParDesServicesSansUtiliserSupabaseDirectement()
    {
        // Arrange
        var ui = Types().That().HaveFullNameMatching($@"{Root}(Pages|Components|Layout)\.");
        var supabase = Types().That().HaveFullNameMatching(@"^(Supabase|Postgrest)\.");
        var rule = ui.Should().NotDependOnAny(supabase);

        // Act
        var violations = Violations(rule);

        // Assert
        AssertRespected([ui, supabase], violations);
    }

    [Fact]
    public void AucunTypeHorsDePagesNeDependDePages()
    {
        // Arrange
        // App est la racine du routeur : elle référence la page NotFound.
        var horsPages = Types().That().HaveFullNameMatching(Root)
            .And().DoNotHaveFullNameMatching($@"{Root}Pages\.")
            .And().DoNotHaveName(nameof(App));
        var pages = Types().That().HaveFullNameMatching($@"{Root}Pages\.");
        var rule = horsPages.Should().NotDependOnAny(pages);

        // Act
        var violations = Violations(rule);

        // Assert
        AssertRespected([horsPages, pages], violations);
    }

    [Fact]
    public void ModelsNeDependDAucunAutreDossier()
    {
        // Arrange
        var autresDossiers = Model.Types
            .Select(t => t.Namespace.FullName)
            .Where(n => n.StartsWith("HandballAsb.Web."))
            .Select(n => n.Split('.')[2])
            .Distinct()
            .Where(dossier => dossier != "Models");
        var models = Types().That().HaveFullNameMatching($@"{Root}Models\.");
        var autres = Types().That().HaveFullNameMatching($@"{Root}({string.Join('|', autresDossiers)})\.");
        var rule = models.Should().NotDependOnAny(autres);

        // Act
        var violations = Violations(rule);

        // Assert
        AssertRespected([models, autres], violations);
    }

    private static List<string> Violations(IArchRule rule) =>
        rule.Evaluate(Model).Where(r => !r.Passed).Select(r => r.Description).ToList();

    // Le NotEmpty évite qu'une faute de nom fasse passer la règle à vide, du côté sujet comme du côté interdit.
    private static void AssertRespected(IObjectProvider<IType>[] selections, List<string> violations) =>
        Assert.Multiple(
            () => Assert.All(selections, selection => Assert.NotEmpty(selection.GetObjects(Model))),
            () => Assert.True(violations.Count == 0, "Violations : " + string.Join(" ; ", violations)));
}
