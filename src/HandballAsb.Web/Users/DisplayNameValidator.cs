namespace HandballAsb.Web.Users;

/// <summary>
/// Validation du nom d'affichage d'un Utilisateur (spec #56 : non vide après trim, longueur max
/// ~50 caractères, aucune restriction de caractères) — partagée entre <see cref="Profile.ProfileService"/>
/// (self-service) et <see cref="Members.MembersService"/> (correction d'un tiers par un Admin, issue #98).
/// </summary>
internal static class DisplayNameValidator
{
    private const int MaxLength = 50;

    internal static string Normalize(string displayName)
    {
        var trimmed = displayName.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException("Le nom d'affichage ne peut pas être vide.", nameof(displayName));
        }

        if (trimmed.Length > MaxLength)
        {
            throw new ArgumentException(
                $"Le nom d'affichage ne peut pas dépasser {MaxLength} caractères.", nameof(displayName));
        }

        return trimmed;
    }
}
