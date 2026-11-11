namespace HandballAsb.Web.Members;

/// <summary>Filtre Équipe de l'écran Membres (issue #180, retenu sur #176/variante D).</summary>
public closed record MemberTeamFilter
{
    /// <summary>Toutes les Équipes : aucun filtrage par Équipe.</summary>
    public sealed record All : MemberTeamFilter;

    /// <summary>Entrée "Bénévoles" du filtre : Membres portant un Rôle global au Club (Bénévole, Responsable ou Admin), qu'ils aient par ailleurs un Rôle Joueur/Entraîneur sur une Équipe ou non (Rôles club et équipe cumulables, voir CONTEXT.md).</summary>
    public sealed record Unassigned : MemberTeamFilter;

    /// <summary>Une Équipe précise : ne garde que ses Joueur/Entraîneur actifs.</summary>
    public sealed record Team(Guid TeamId) : MemberTeamFilter;
}
