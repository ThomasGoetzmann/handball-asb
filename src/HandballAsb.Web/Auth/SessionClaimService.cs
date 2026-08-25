using HandballAsb.Web.Models;
using Microsoft.Extensions.Logging;
using Supabase.Gotrue;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Réclame les Invitations en Adhésions (spec §5.2), côté client, à chaque connexion :
/// 1. crée `public.user` si absent (display_name repris de l'Invitation) ;
/// 2. cherche les `invitation` `pending` pour l'email de la session ;
/// 3. crée les `membership` correspondantes, marque ces Invitations `accepted`.
///
/// Idempotent : une Invitation `accepted` ne ressort plus de l'étape 2,
/// donc rejouer cette méthode sur une session déjà réclamée ne fait rien.
/// </summary>
public sealed class SessionClaimService
{
    private readonly Supabase.Client _client;
    private readonly ILogger<SessionClaimService> _logger;

    public SessionClaimService(Supabase.Client client, ILogger<SessionClaimService> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task ClaimAsync(Session session)
    {
        var userId = session.User?.Id;
        var email = session.User?.Email;
        if (userId is null || email is null)
        {
            return;
        }

        var id = Guid.Parse(userId);

        try
        {
            var existingUser = await _client.From<UserRow>()
                .Where(u => u.Id == id)
                .Single();

            var pendingInvitations = await _client.From<InvitationRow>()
                .Where(i => i.Email == email && i.Status == "pending")
                .Get();
            var invitations = pendingInvitations.Models;

            if (existingUser is null)
            {
                if (invitations.Count == 0)
                {
                    // Email jamais invité et public.user inexistant :
                    // aucune source pour display_name.
                    // Ne devrait pas arriver pour un compte invité ou créé via le runbook Admin (§9).
                    _logger.LogWarning(
                        "Connexion sans invitation ni compte existant pour {Email} — aucune réclamation possible.",
                        email);
                    return;
                }

                await _client.From<UserRow>().Insert(new UserRow
                {
                    Id = id,
                    DisplayName = invitations[0].InvitedDisplayName,
                    IsAdmin = false,
                });
            }

            foreach (var invitation in invitations)
            {
                // Returning = Minimal obligatoire ici (vérifié empiriquement).
                // Sans lui, PostgREST réévalue la policy SELECT de `membership` pour renvoyer la ligne insérée,
                // mais elle n'y est pas encore visible : l'INSERT entier échoue,
                // même si la policy INSERT est satisfaite.
                await _client.From<MembershipRow>().Insert(
                    new MembershipRow
                    {
                        UserId = id,
                        TeamId = invitation.TeamId,
                        Role = invitation.Role,
                    },
                    new Supabase.Postgrest.QueryOptions { Returning = Supabase.Postgrest.QueryOptions.ReturnType.Minimal });

                invitation.Status = "accepted";
                invitation.ClaimedByUserId = id;
                await _client.From<InvitationRow>()
                    .Where(i => i.Id == invitation.Id)
                    .Update(invitation);
            }
        }
        catch (Exception ex)
        {
            // Ne bloque jamais le rendu de l'app :
            // si la réclamation échoue, l'Utilisateur reste juste sans Adhésion.
            _logger.LogError(ex, "Échec de la réclamation d'Invitation pour {Email}.", email);
        }
    }
}
