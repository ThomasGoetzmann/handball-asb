namespace HandballAsb.Web.Members;

/// <summary>Discriminant du filtre Équipe de l'écran Membres (issue #180, retenu sur #176/variante D).</summary>
public enum MemberTeamFilterKind
{
    /// <summary>Toutes les Équipes : aucun filtrage par Équipe.</summary>
    All,

    /// <summary>Entrée "Bénévoles" du filtre : Membres portant un Rôle global au Club (Bénévole, Responsable ou Admin), qu'ils aient par ailleurs un Rôle Joueur/Entraîneur sur une Équipe ou non (Rôles club et équipe cumulables, voir CONTEXT.md).</summary>
    Unassigned,

    /// <summary>Une Équipe précise : ne garde que ses Joueur/Entraîneur actifs.</summary>
    Team,
}

/// <summary>
/// Filtre Équipe de l'écran Membres (issue #180) — voir <see cref="MemberTeamFilterKind"/> pour les
/// trois valeurs possibles. <see cref="TeamId"/> n'est renseigné que pour <see cref="MemberTeamFilterKind.Team"/>.
/// </summary>
public readonly record struct MemberTeamFilter(MemberTeamFilterKind Kind, Guid? TeamId = null)
{
    public static readonly MemberTeamFilter All = new(MemberTeamFilterKind.All);

    public static readonly MemberTeamFilter Unassigned = new(MemberTeamFilterKind.Unassigned);

    public static MemberTeamFilter ForTeam(Guid teamId) => new(MemberTeamFilterKind.Team, teamId);
}
