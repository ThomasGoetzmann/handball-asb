namespace HandballAsb.Web.Models;

/// <summary>
/// Contourne un bug de désérialisation de Supabase.Postgrest (version pinée, voir HandballAsb.Web.csproj) :
/// son <c>DateTimeConverter</c> convertit toute colonne `timestamptz` en heure locale de la machine
/// au lieu de garder l'UTC d'origine. L'instant représenté reste correct, seuls les Ticks et le Kind
/// sont faux ; à appliquer à tout DateTime lu depuis une colonne `timestamptz` avant de le comparer.
/// </summary>
internal static class PostgrestDateTimeExtensions
{
    public static DateTime FixPostgrestTimestamptz(this DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
}
