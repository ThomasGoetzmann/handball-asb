namespace HandballAsb.Web.Profile;

/// <summary>
/// Levée par <see cref="ProfileService.UpdateDisplayNameAsync"/> quand le nom d'affichage choisi est
/// déjà pris par un autre Utilisateur — contrainte `user.display_name unique`, globale (spec #56).
/// </summary>
public sealed class DisplayNameAlreadyTakenException(string displayName) : Exception
{
    public string DisplayName { get; } = displayName;
}
