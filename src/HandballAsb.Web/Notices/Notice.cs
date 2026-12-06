namespace HandballAsb.Web.Notices;

/// <summary>
/// Message ponctuel affiché une seule fois par appareil sur l'accueil (vœux, nouveauté…).
/// <paramref name="Id"/> est stable : c'est lui qui est mémorisé une fois le message lu, donc ne
/// jamais le réutiliser pour un autre texte.
/// </summary>
public sealed record Notice(string Id, string Title, string Text);
