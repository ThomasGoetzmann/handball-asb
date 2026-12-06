namespace HandballAsb.Web.Components.Preferences;

/// <summary>Un choix d'un réglage de la page Préférences : valeur, libellé et illustration SVG (voir <see cref="PreferencePreviews"/>).</summary>
public sealed record PreferenceChoice<TValue>(TValue Value, string Label, string PreviewSvg);
