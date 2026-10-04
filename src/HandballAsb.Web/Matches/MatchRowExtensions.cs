using HandballAsb.Web.Models;

namespace HandballAsb.Web.Matches;

public static class MatchRowExtensions
{
    /// <summary>
    /// Corrige StartsAt d'un Match fraîchement lu depuis Supabase, quand elle est renseignée —
    /// voir <see cref="PostgrestDateTimeExtensions.FixPostgrestTimestamptz"/>.
    /// </summary>
    public static MatchRow FixTimestamps(this MatchRow match)
    {
        if (match.StartsAt is { } startsAt)
        {
            match.StartsAt = startsAt.FixPostgrestTimestamptz();
        }

        return match;
    }
}
