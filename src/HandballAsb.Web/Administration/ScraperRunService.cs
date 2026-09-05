using HandballAsb.Web.Models;

namespace HandballAsb.Web.Administration;

/// <summary>
/// Lit `public.scraper_run` (issue #120) pour afficher la dernière mise à jour FFHB réussie sur
/// la page Administration. Écriture réservée au scraper (service_role) — jamais depuis l'app.
/// </summary>
public sealed class ScraperRunService
{
    private readonly Supabase.Client _client;

    public ScraperRunService(Supabase.Client client)
    {
        _client = client;
    }

    public async Task<DateTime?> GetLastSuccessfulRunAtAsync()
    {
        var result = await _client.From<ScraperRunRow>()
            .Where(r => r.Success == true)
            .Order(r => r.RanAt, Supabase.Postgrest.Constants.Ordering.Descending)
            .Limit(1)
            .Get();
        return result.Models.FirstOrDefault()?.RanAt.FixPostgrestTimestamptz();
    }
}
