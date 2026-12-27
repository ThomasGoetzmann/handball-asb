using System.Globalization;
using System.Text;

namespace HandballAsb.Web.Components.Preferences;

/// <summary>
/// Mini-illustrations SVG des choix de la page Préférences. Constantes statiques : le balisage est injecté tel quel.
/// Les couleurs viennent des classes <c>pv-*</c> (app.css, app-arrondi.css), donc suivent le thème.
/// </summary>
public static class PreferencePreviews
{
    private const string Frame = "<svg viewBox=\"0 0 64 40\" xmlns=\"http://www.w3.org/2000/svg\" aria-hidden=\"true\">";

    public static string Wrap(string inner) => $"{Frame}{inner}</svg>";

    /// <summary>Frise de 12 barres (mois), dont les <paramref name="active"/> premières sont colorées.</summary>
    public static string Months(int active)
    {
        var bars = new StringBuilder();
        for (var i = 0; i < 12; i++)
        {
            bars.Append(CultureInfo.InvariantCulture,
                $"<rect class=\"{(i < active ? "pv-a" : "pv-m")}\" x=\"{2 + i * 5}\" y=\"12\" width=\"4\" height=\"16\" rx=\"1\"/>");
        }

        return Wrap(bars.ToString());
    }

    /// <summary>Ligne de temps avec un repère à l'abscisse <paramref name="x"/> (4 à 60).</summary>
    public static string Marker(int x) => Wrap(string.Create(CultureInfo.InvariantCulture,
        $"<rect class=\"pv-m\" x=\"4\" y=\"19\" width=\"56\" height=\"3\"/><rect class=\"pv-a\" x=\"4\" y=\"19\" width=\"{x - 4}\" height=\"3\"/><circle class=\"pv-a\" cx=\"{x}\" cy=\"20.5\" r=\"5\"/>"));

    private static string Screen(string fillClass, string inner) =>
        Wrap($"<rect class=\"{fillClass}\" x=\"16\" y=\"2\" width=\"32\" height=\"36\" rx=\"4\" stroke=\"#888\" stroke-width=\"1\"/>{inner}");

    public static readonly string ThemeAuto = Wrap(
        "<rect class=\"pv-w\" x=\"16\" y=\"2\" width=\"16\" height=\"36\" rx=\"4\"/><rect class=\"pv-k\" x=\"32\" y=\"2\" width=\"16\" height=\"36\" rx=\"4\"/><rect class=\"pv-s\" x=\"16\" y=\"2\" width=\"32\" height=\"36\" rx=\"4\"/>");

    public static readonly string ThemeLight = Screen("pv-w",
        "<rect class=\"pv-m\" x=\"20\" y=\"8\" width=\"24\" height=\"5\" rx=\"1\"/><rect class=\"pv-a\" x=\"20\" y=\"17\" width=\"24\" height=\"5\" rx=\"1\"/><rect class=\"pv-m\" x=\"20\" y=\"26\" width=\"24\" height=\"5\" rx=\"1\"/>");

    public static readonly string ThemeDark = Screen("pv-k",
        "<rect fill=\"#444\" x=\"20\" y=\"8\" width=\"24\" height=\"5\" rx=\"1\"/><rect class=\"pv-a\" x=\"20\" y=\"17\" width=\"24\" height=\"5\" rx=\"1\"/><rect fill=\"#444\" x=\"20\" y=\"26\" width=\"24\" height=\"5\" rx=\"1\"/>");

    public static readonly string StyleClassic = Wrap(
        "<rect class=\"pv-s\" x=\"8\" y=\"6\" width=\"48\" height=\"28\"/><rect class=\"pv-a\" x=\"14\" y=\"22\" width=\"20\" height=\"8\"/>");

    public static readonly string StyleRounded = Wrap(
        "<rect class=\"pv-s\" x=\"8\" y=\"6\" width=\"48\" height=\"28\" rx=\"9\"/><rect class=\"pv-a\" x=\"14\" y=\"22\" width=\"20\" height=\"8\" rx=\"4\"/>");

    public static readonly string StyleNoel = Wrap(
        "<rect class=\"pv-s\" x=\"8\" y=\"6\" width=\"48\" height=\"28\" rx=\"9\"/><rect class=\"pv-a\" x=\"14\" y=\"22\" width=\"20\" height=\"8\" rx=\"4\"/><polygon fill=\"#2e7d32\" points=\"46,9 39,22 53,22\"/><circle class=\"pv-a\" cx=\"46\" cy=\"8\" r=\"2\"/><circle fill=\"#fff\" cx=\"20\" cy=\"12\" r=\"1.5\"/><circle fill=\"#fff\" cx=\"30\" cy=\"16\" r=\"1.5\"/>");

    public static readonly string StyleNouvelAn = Wrap(
        "<rect fill=\"#131740\" x=\"8\" y=\"6\" width=\"48\" height=\"28\" rx=\"9\"/><rect fill=\"#ffcf5c\" x=\"14\" y=\"22\" width=\"20\" height=\"8\" rx=\"4\"/><path stroke=\"#ffcf5c\" stroke-width=\"1.5\" stroke-linecap=\"round\" d=\"M45 9v4M45 21v4M37 17h4M49 17h4M39 11l3 3M48 20l3 3M51 11l-3 3M42 20l-3 3\"/>");

    public static readonly string HomeTrainings = Screen("pv-w",
        "<rect class=\"pv-a\" x=\"20\" y=\"7\" width=\"24\" height=\"5\" rx=\"1\"/><rect class=\"pv-m\" x=\"20\" y=\"16\" width=\"24\" height=\"5\" rx=\"1\"/><rect class=\"pv-m\" x=\"20\" y=\"25\" width=\"24\" height=\"5\" rx=\"1\"/>");

    public static readonly string HomeMatches = Screen("pv-w",
        "<rect class=\"pv-m\" x=\"20\" y=\"8\" width=\"10\" height=\"10\" rx=\"2\"/><rect class=\"pv-a\" x=\"34\" y=\"8\" width=\"10\" height=\"10\" rx=\"2\"/><rect class=\"pv-m\" x=\"20\" y=\"23\" width=\"24\" height=\"8\" rx=\"1\"/>");

    public static readonly string HomeCalendrier = Screen("pv-w", CalendarCells());

    private static string CalendarCells()
    {
        var cells = new StringBuilder();
        for (var i = 0; i < 12; i++)
        {
            cells.Append(CultureInfo.InvariantCulture,
                $"<rect class=\"{(i == 5 ? "pv-a" : "pv-m")}\" x=\"{20 + i % 4 * 7}\" y=\"{8 + i / 4 * 9}\" width=\"5\" height=\"6\" rx=\"1\"/>");
        }

        return cells.ToString();
    }
}
