namespace HandballAsb.Web.PlaywrightTests;

/// <summary>
/// Une seule <see cref="TrainingScreenFixture"/> (un seul serveur de dev, un seul navigateur)
/// partagée par toutes les classes de tests Playwright — son port est fixe : deux instances en
/// parallèle (une par classe, via <c>IClassFixture</c>) se marcheraient dessus.
/// </summary>
[CollectionDefinition(Name)]
public sealed class BackendFixtureCollection : ICollectionFixture<TrainingScreenFixture>
{
    public const string Name = "Backend";
}
