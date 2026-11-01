using HandballAsb.Web.Rdv;

namespace HandballAsb.Web.Tests.Rdv;

/// <summary>
/// Tests unitaires de <c>RdvListCache</c> — cache des listes d'Entraînements/Matchs (30s, pour ne
/// pas tout recharger à chaque navigation). Horloge injectée, aucun accès Supabase.
/// </summary>
public class RdvListCacheTests
{
    private static readonly Guid TeamId = Guid.NewGuid();
    private static readonly Guid UserId = Guid.NewGuid();

    private sealed class ManualTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan delta) => _now += delta;
    }

    private sealed class Loader
    {
        public int Calls { get; private set; }

        public Task<IReadOnlyList<int>> LoadAsync()
        {
            Calls++;
            return Task.FromResult<IReadOnlyList<int>>([Calls]);
        }
    }

    [Fact]
    public async Task MemeEquipeMemeUtilisateurMemesCriteresDansLaFenetre_ReutiliseLaListe()
    {
        // Arrange
        var time = new ManualTimeProvider();
        var cache = new RdvListCache<int>(time);
        var loader = new Loader();
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Act
        time.Advance(TimeSpan.FromSeconds(29));
        var cards = await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Assert
        Assert.Equal((1, 1), (loader.Calls, cards.Single()));
    }

    [Fact]
    public async Task ExactementTrenteSecondes_RechargeLaListe()
    {
        // Arrange
        var time = new ManualTimeProvider();
        var cache = new RdvListCache<int>(time);
        var loader = new Loader();
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Act
        time.Advance(TimeSpan.FromSeconds(30));
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Assert
        Assert.Equal(2, loader.Calls);
    }

    [Fact]
    public async Task EquipeDifferente_ChargeSansEvincerLEntreeDeLAutre()
    {
        // Arrange
        var cache = new RdvListCache<int>(new ManualTimeProvider());
        var loader = new Loader();
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);
        await cache.GetOrLoadAsync(Guid.NewGuid(), UserId, "NextDay", loader.LoadAsync);

        // Act
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Assert
        Assert.Equal(2, loader.Calls);
    }

    [Fact]
    public async Task UtilisateurDifferent_Recharge()
    {
        // Arrange
        var cache = new RdvListCache<int>(new ManualTimeProvider());
        var loader = new Loader();
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Act
        await cache.GetOrLoadAsync(TeamId, Guid.NewGuid(), "NextDay", loader.LoadAsync);

        // Assert
        Assert.Equal(2, loader.Calls);
    }

    [Fact]
    public async Task CriteresDifferents_Recharge()
    {
        // Arrange
        var cache = new RdvListCache<int>(new ManualTimeProvider());
        var loader = new Loader();
        await cache.GetOrLoadAsync(TeamId, UserId, ("OneMonth", "NextDay"), loader.LoadAsync);

        // Act
        await cache.GetOrLoadAsync(TeamId, UserId, ("ThreeMonths", "NextDay"), loader.LoadAsync);

        // Assert
        Assert.Equal(2, loader.Calls);
    }

    [Fact]
    public async Task WriteAsync_EcritureReussie_InvalideLaListeEnCache()
    {
        // Arrange
        var cache = new RdvListCache<int>(new ManualTimeProvider());
        var loader = new Loader();
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Act
        await cache.WriteAsync(() => Task.CompletedTask);
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Assert
        Assert.Equal(2, loader.Calls);
    }

    [Fact]
    public async Task WriteAsync_EcritureEnEchec_GardeLaListeEtRelaieLErreur()
    {
        // Arrange
        var cache = new RdvListCache<int>(new ManualTimeProvider());
        var loader = new Loader();
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Act
        var act = () => cache.WriteAsync(() => throw new InvalidOperationException("refusé"));
        await Assert.ThrowsAsync<InvalidOperationException>(act);
        await cache.GetOrLoadAsync(TeamId, UserId, "NextDay", loader.LoadAsync);

        // Assert
        Assert.Equal(1, loader.Calls);
    }
}
