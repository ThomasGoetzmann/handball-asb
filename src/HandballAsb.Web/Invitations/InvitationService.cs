using HandballAsb.Web.Models;

namespace HandballAsb.Web.Invitations;

/// <summary>
/// Écran Invitation (spec §5.1, §5.3) : création (Entraîneur/Admin), révocation et régénération
/// du lien d'une Invitation `pending`.
/// </summary>
public sealed class InvitationService
{
    private readonly Supabase.Client _client;

    public InvitationService(Supabase.Client client)
    {
        _client = client;
    }

    /// <summary>
    /// Crée une ligne `invitation` par couple (Équipe, Rôle) (spec §5.1 étape 1) et renvoie les
    /// lignes insérées (id généré en base), pour permettre d'enchaîner sur l'appel à la Function
    /// (spec §5.1 étape 2 — un seul lien nécessaire, même email pour toutes les lignes créées).
    /// </summary>
    public async Task<IReadOnlyList<InvitationRow>> CreateInvitationsAsync(
        string email, string invitedDisplayName, IReadOnlyList<(Guid TeamId, string Role)> teamRoles)
    {
        var created = new List<InvitationRow>();
        foreach (var row in BuildInvitationRows(email, invitedDisplayName, teamRoles))
        {
            var inserted = await _client.From<InvitationRow>().Insert(row);
            created.Add(inserted.Models.Single());
        }

        return created;
    }

    /// <summary>Équipes disponibles pour le formulaire de création (spec §5.1 — RLS : les siennes, ou toutes pour un Admin).</summary>
    public async Task<IReadOnlyList<TeamRow>> LoadTeamsAsync()
    {
        var teams = await _client.From<TeamRow>().Get();
        return teams.Models;
    }

    /// <summary>Invitations `pending` d'une Équipe, pour la liste révocation/régénération (spec §5.3).</summary>
    public async Task<IReadOnlyList<InvitationRow>> LoadPendingAsync(Guid teamId)
    {
        var invitations = await _client.From<InvitationRow>()
            .Where(i => i.TeamId == teamId && i.Status == "pending")
            .Get();
        return invitations.Models;
    }

    /// <summary>Révoque une Invitation `pending` (spec §5.3) — jamais une Invitation déjà `accepted`.</summary>
    public async Task RevokeAsync(Guid invitationId)
    {
        var invitation = await _client.From<InvitationRow>().Where(i => i.Id == invitationId).Single()
            ?? throw new InvalidOperationException($"Invitation {invitationId} introuvable.");

        invitation.Status = "revoked";
        await _client.From<InvitationRow>().Where(i => i.Id == invitationId).Update(invitation);
    }

    /// <summary>
    /// Construit une ligne `invitation` par couple (Équipe, Rôle) pour un même email/nom affiché
    /// (spec §5.1 étape 1 : "une Invitation pour deux couples crée deux lignes"). Pure — testée
    /// directement en unitaire.
    /// </summary>
    internal static List<InvitationRow> BuildInvitationRows(
        string email, string invitedDisplayName, IReadOnlyList<(Guid TeamId, string Role)> teamRoles)
    {
        return teamRoles
            .Select(teamRole => new InvitationRow
            {
                Email = email,
                TeamId = teamRole.TeamId,
                Role = teamRole.Role,
                InvitedDisplayName = invitedDisplayName,
                Status = "pending",
            })
            .ToList();
    }
}
