namespace HandballAsb.Web.Layout.Prototypes.Issue147;

// PROTOTYPE (issue #147) — throwaway. Diffusé par AppLayout via CascadingValue jusqu'aux pages
// Entraînement/Match : la liste des Équipes de l'utilisateur (réelle + fausse Équipe simulée, voir
// FakeSecondTeam), le filtre actuellement choisi via le sélecteur (null = "Toutes équipes"), la
// variante active (Variante B : Thomas la préfère, avec les chips sur la ligne du bouton "+ Créer",
// donc rendue par la PAGE elle-même plutôt que par AppLayout — d'où OnSelect porté par ce contexte,
// seul moyen pour une page de redemander une sélection à AppLayout qui possède l'état).
// Teams.Count <= 1 est le cas mono-Équipe : les pages ignorent alors ce contexte et gardent leur
// rendu d'origine, sans aucun changement visuel (question ouverte de #147, confirmée résolue).
public sealed record Issue147TeamContext(IReadOnlyList<Issue147TeamOption> Teams, Guid? SelectedTeamId, string Variant, Action<Guid?> OnSelect);
