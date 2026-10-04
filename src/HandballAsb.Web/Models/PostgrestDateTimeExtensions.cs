namespace HandballAsb.Web.Models;

/// <summary>
/// Contourne un bug de désérialisation de Supabase.Postgrest (version pinée, voir HandballAsb.Web.csproj) :
/// son <c>DateTimeConverter</c> convertit toute colonne `timestamptz` en heure locale de la machine
/// au lieu de garder l'UTC d'origine. L'instant représenté reste correct, seuls les Ticks et le Kind
/// sont faux. Appliqué dans le setter des colonnes `timestamptz` des rows : les appelants lisent déjà de l'UTC.
/// </summary>
internal static class PostgrestDateTimeExtensions
{
    public static DateTime FixPostgrestTimestamptz(this DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();

    public static DateTime? FixPostgrestTimestamptz(this DateTime? value) =>
        value is { } v ? v.FixPostgrestTimestamptz() : null;
}
