using HandballAsb.Web.Auth;

namespace HandballAsb.Web.Calendrier;

/// <summary>
/// Copie le contenu d'un cadre Weekend/SoloDay (issue #199) dans le presse-papier — un seul point
/// d'entrée pour <see cref="Components.Calendrier.CalendrierBlockCopyButton"/>, pour ne pas dupliquer
/// le calcul du texte (<see cref="CalendrierService.BuildBlockCopyText"/>) ni l'appel presse-papier,
/// même pattern que <see cref="Matches.MatchSelectionClipboard"/>.
/// </summary>
public sealed class CalendrierClipboard
{
    private readonly BrowserInterop _browserInterop;

    public CalendrierClipboard(BrowserInterop browserInterop)
    {
        _browserInterop = browserInterop;
    }

    /// <summary><see langword="false"/> si le navigateur refuse la copie.</summary>
    public Task<bool> CopyAsync(CalendrierBlock block) =>
        _browserInterop.CopyToClipboardAsync(CalendrierService.BuildBlockCopyText(block));
}
