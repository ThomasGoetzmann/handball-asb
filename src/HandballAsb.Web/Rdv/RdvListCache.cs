namespace HandballAsb.Web.Rdv;

/// <summary>
/// Cache en mémoire, par Équipe, des cartes d'une liste de Rdv (Entraînements ou Matchs).
/// Scoped, donc partagé pour toute la session (pas de scope par requête en Blazor WebAssembly) :
/// il survit à la navigation entre écrans et évite de tout recharger à chaque fois.
/// Invalidé par <see cref="WriteAsync"/> après toute écriture, et par expiration (<see cref="Ttl"/>) :
/// sinon la Réponse d'un coéquipier resterait invisible tant qu'on n'écrit pas soi-même.
/// Une entrée par Équipe : "Tous" charge N Équipes dans le même cycle de rendu, un seul slot
/// partagé les ferait s'évincer entre elles.
/// </summary>
public sealed class RdvListCache<TCard>
{
    public static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _time;
    private readonly Dictionary<Guid, Entry> _entries = new();

    public RdvListCache(TimeProvider time)
    {
        _time = time;
    }

    /// <summary>
    /// Cartes en cache pour cette Équipe, sinon <paramref name="load"/>. L'entrée n'est réutilisée que
    /// pour le même Utilisateur et les mêmes <paramref name="criteria"/> (préférences d'affichage
    /// qui changent le contenu de la liste, comparées par égalité), avant expiration.
    /// </summary>
    public async Task<IReadOnlyList<TCard>> GetOrLoadAsync(
        Guid teamId, Guid userId, object criteria, Func<Task<IReadOnlyList<TCard>>> load)
    {
        var now = _time.GetUtcNow();
        if (_entries.TryGetValue(teamId, out var entry)
            && entry.UserId == userId && entry.Criteria.Equals(criteria) && now - entry.CachedAt < Ttl)
        {
            return entry.Cards;
        }

        var cards = await load();
        _entries[teamId] = new Entry(userId, criteria, now, cards);
        return cards;
    }

    /// <summary>
    /// Exécute une écriture qui change le contenu de la liste, puis vide le cache.
    /// Un échec laisse le cache intact : rien n'a changé.
    /// </summary>
    public async Task WriteAsync(Func<Task> write)
    {
        await write();
        _entries.Clear();
    }

    private sealed record Entry(Guid UserId, object Criteria, DateTimeOffset CachedAt, IReadOnlyList<TCard> Cards);
}
