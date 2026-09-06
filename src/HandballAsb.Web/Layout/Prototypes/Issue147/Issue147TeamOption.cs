namespace HandballAsb.Web.Layout.Prototypes.Issue147;

// PROTOTYPE (issue #147) — throwaway. Une Équipe telle que vue par le sélecteur : son Id, son nom
// d'affichage, et le rôle de l'utilisateur courant sur CETTE Équipe précise (jamais une notion
// globale d'"équipe courante", décision déjà actée sur #146). IsPlayer/IsCoachOrAdmin pilotent les
// actions disponibles ligne par ligne dans la vue combinée.
public sealed record Issue147TeamOption(Guid TeamId, string Name, bool IsPlayer, bool IsCoachOrAdmin);
