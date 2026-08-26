using HandballAsb.Scraper.Models;

namespace HandballAsb.Scraper.Repositories;

public interface IMatchRepository
{
    /// <summary>Lignes `match` déjà en base parmi les ext_match_id donnés, indexées par ext_match_id.
    /// Sert à la fois à préserver l'`id` primaire d'un Match déjà connu lors de l'upsert (au lieu d'en
    /// écraser un nouveau, Postgrest sérialisant toujours la PK — voir ScraperRunner) et à détecter les
    /// Rdv manuels verrouillés via `source = 'manual'` (spec §3.2 : « ... jamais écrasé par une
    /// resynchronisation auto/scraping »).</summary>
    Task<IReadOnlyDictionary<string, ExistingMatch>> GetExistingByExtMatchIdAsync(IReadOnlyCollection<string> extMatchIds, CancellationToken cancellationToken = default);

    Task UpsertAsync(IReadOnlyList<MatchRow> matches, CancellationToken cancellationToken = default);
}

/// <summary>Sous-ensemble d'une ligne `match` déjà en base, utile avant upsert (voir <see cref="IMatchRepository"/>).</summary>
public readonly record struct ExistingMatch(Guid Id, string Source);
