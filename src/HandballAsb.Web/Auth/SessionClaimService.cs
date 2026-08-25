using HandballAsb.Web.Models;
using Microsoft.Extensions.Logging;
using Supabase.Gotrue;

namespace HandballAsb.Web.Auth;

/// <summary>
/// Réclamation d'Invitation → Adhésion (spec §5.2), exécutée entièrement côté client, à chaque
/// connexion (pas seulement la première) :
/// 1. Crée `public.user` si absent (display_name repris de l'Invitation).
/// 2. Cherche les `invitation` `pending` de l'email de session.
/// 3. Crée les `membership` correspondantes, marque ces Invitations `accepted`.
///
/// Idempotent par construction : une fois une Invitation `accepted`, elle ne ressort plus de la
/// recherche en (2), donc rejouer cette méthode sur une session déjà réclamée ne fait rien.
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
                    // Personne n'a jamais invité cet email et public.user n'existe pas encore :
                    // aucune source pour display_name (cas normalement impossible pour qui a été
                    // correctement invité, ou provisionné à la main via le runbook Admin §9).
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
                // Returning = Minimal impératif ici (vérifié empiriquement) : PostgREST évalue la
                // policy SELECT de `membership` (membership_select_member, self-référentielle via
                // has_active_membership) sur la ligne pour construire le retour de l'INSERT ; à cet
                // instant précis, la ligne qu'on vient d'insérer n'est pas encore visible pour cette
                // ré-évaluation, et Postgres échoue l'INSERT entier avec "new row violates row-level
                // security policy" — alors que la policy INSERT elle-même est satisfaite. Demander
                // Minimal évite cette évaluation SELECT superflue (on n'a pas besoin de la ligne
                // retournée).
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
            // Ne bloque jamais le rendu de l'app : au pire l'Utilisateur reste sans Adhésion
            // tant que la réclamation échoue, sans casser la connexion elle-même.
            _logger.LogError(ex, "Échec de la réclamation d'Invitation pour {Email}.", email);
        }
    }
}
