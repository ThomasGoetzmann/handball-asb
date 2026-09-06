namespace HandballAsb.Web.Layout.Prototypes.Issue147;

// PROTOTYPE (issue #147) — throwaway. Diffusé par AppLayout via CascadingValue jusqu'aux pages
// Entraînement/Match : la liste des Équipes de l'utilisateur (réelle + fausse Équipe simulée, voir
// FakeSecondTeam) et le filtre actuellement choisi via le sélecteur (null = "Toutes équipes").
// Teams.Count <= 1 est le cas mono-Équipe : les pages ignorent alors ce contexte et gardent leur
// rendu d'origine, sans aucun changement visuel (question ouverte de #147).
public sealed record Issue147TeamContext(IReadOnlyList<Issue147TeamOption> Teams, Guid? SelectedTeamId);
