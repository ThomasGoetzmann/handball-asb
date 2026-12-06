using HandballAsb.Web.Theme;

namespace HandballAsb.Web.Notices;

/// <summary>
/// Message ponctuel affiché une seule fois par appareil sur l'accueil (vœux, nouveauté…).
/// <paramref name="Id"/> est stable : c'est lui qui est mémorisé une fois le message lu, donc ne
/// jamais le réutiliser pour un autre texte. <paramref name="RequiredStyle"/> : si renseigné, le
/// message n'a de sens que dans ce style ; un appareil sur un autre style ne le verra jamais.
/// </summary>
public sealed record Notice(string Id, string Title, string Text, StylePreference? RequiredStyle = null);
