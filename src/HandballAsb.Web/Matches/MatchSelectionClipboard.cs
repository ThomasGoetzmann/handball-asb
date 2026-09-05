using HandballAsb.Web.Auth;
using HandballAsb.Web.Trainings;

namespace HandballAsb.Web.Matches;

/// <summary>
/// Copie la Sélection au format WhatsApp (variante C, issue #90) dans le presse-papier — un seul
/// point d'entrée pour le menu ⋯ de <see cref="Components.Matches.MatchCard"/> et le bouton de
/// <see cref="Pages.MatchSelection"/> (#119), pour ne pas dupliquer le calcul du texte
/// (<see cref="MatchService.BuildSelectionCopyText"/>) ni l'appel presse-papier.
/// </summary>
public sealed class MatchSelectionClipboard
{
    private readonly BrowserInterop _browserInterop;

    public MatchSelectionClipboard(BrowserInterop browserInterop)
    {
        _browserInterop = browserInterop;
    }

    public ValueTask CopyAsync(string? opponent, DateTime startsAtUtc, string? location, IReadOnlyList<string> selectedNames)
    {
        var startsAtParis = TimeZoneInfo.ConvertTimeFromUtc(startsAtUtc, TrainingService.ParisTimeZone);
        var text = MatchService.BuildSelectionCopyText(opponent, startsAtParis, location, selectedNames);
        return _browserInterop.CopyToClipboardAsync(text);
    }
}
