namespace HandballAsb.Web.Auth;

/// <summary>
/// Enveloppe fine autour du RPC Postgres <c>has_permission</c> (issue #155/RBAC, ADR-0001) —
/// même fonction SECURITY DEFINER que toutes les policies RLS du projet, jamais de logique de
/// rôle dupliquée côté C#.
/// </summary>
public sealed class PermissionChecker
{
    private readonly Supabase.Client _client;

    public PermissionChecker(Supabase.Client client)
    {
        _client = client;
    }

    /// <summary>
    /// <paramref name="teamId"/> omis : existentiel sur toutes les Équipes de l'Utilisateur (ex.
    /// "Entraîneur actif sur n'importe quelle Équipe, ou Admin") — voir has_permission() côté SQL.
    /// </summary>
    public async Task<bool> HasPermissionAsync(Guid userId, string permissionName, Guid? teamId = null)
    {
        var parameters = new Dictionary<string, object>
        {
            ["p_user_id"] = userId,
            ["p_permission_name"] = permissionName,
        };
        if (teamId is { } id)
        {
            parameters["p_team_id"] = id;
        }

        return await _client.Rpc<bool>("has_permission", parameters);
    }
}
