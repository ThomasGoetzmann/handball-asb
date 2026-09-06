using HandballAsb.Web.Matches;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Layout.Prototypes.Issue147;

// PROTOTYPE (issue #147) — throwaway, aucune persistance. Une seule Équipe (SM) est seedée
// localement ; les 7 Équipes réelles (BabyHand, École de Hand, -11, -13, -11 filles, -18, SM) sont
// hors scope de #147 (seed manuel à venir, cf. #142/#146). Pour rendre la vue combinée jugeable sans
// toucher au seed/aux migrations, cette classe fabrique en mémoire une seconde Équipe fictive
// ("-13 Masculins") avec quelques lignes Entraînement/Match, jamais écrites en base. L'utilisateur
// connecté y est simulé Joueur (jamais Entraîneur), pour exercer le cas où les actions disponibles
// diffèrent d'une ligne à l'autre de la vue combinée (#146).
public static class FakeSecondTeam
{
    public static readonly Guid TeamId = Guid.Parse("00000000-0000-0000-0000-000000000147");
    public const string TeamName = "-13 Masculins";

    public static Issue147TeamOption AsOption() => new(TeamId, TeamName, IsPlayer: true, IsCoachOrAdmin: false);

    public static IReadOnlyList<TrainingCardViewModel> FakeTrainings()
    {
        var now = DateTime.UtcNow;
        return new[]
        {
            new TrainingCardViewModel(
                TrainingId: Guid.Parse("00000000-0000-0000-0000-000000000148"),
                StartsAt: NextWeekday(now, DayOfWeek.Tuesday).AddHours(18),
                EndsAt: NextWeekday(now, DayOfWeek.Tuesday).AddHours(19).AddMinutes(30),
                Cancelled: false,
                Finished: false,
                Source: "auto_slot",
                PresentNames: new[] { "Léo (fictif)", "Nino (fictif)" },
                AbsentNames: new[] { "Awa (fictif)" },
                UnknownNames: new[] { "Sacha (fictif)" },
                MyResponse: null,
                CancellationReason: null),
        };
    }

    public static IReadOnlyList<MatchCardViewModel> FakeMatches()
    {
        var now = DateTime.UtcNow;
        return new[]
        {
            new MatchCardViewModel(
                MatchId: Guid.Parse("00000000-0000-0000-0000-000000000149"),
                StartsAt: NextWeekday(now, DayOfWeek.Saturday).AddHours(14),
                CompetitionLabel: "Plateau -13 (fictif)",
                Opponent: "Haguenau (fictif)",
                IsHome: true,
                Location: "Gymnase de Betschdorf",
                LocationLat: null,
                LocationLon: null,
                Source: "manual",
                Cancelled: false,
                Finished: false,
                PresentPlayers: Array.Empty<PresentPlayer>(),
                AbsentNames: Array.Empty<string>(),
                UnknownNames: new[] { "Sacha (fictif)", "Awa (fictif)" },
                MyResponse: null),
        };
    }

    private static DateTime NextWeekday(DateTime from, DayOfWeek day)
    {
        var daysUntil = ((int)day - (int)from.DayOfWeek + 7) % 7;
        daysUntil = daysUntil == 0 ? 7 : daysUntil;
        return from.Date.AddDays(daysUntil);
    }
}
