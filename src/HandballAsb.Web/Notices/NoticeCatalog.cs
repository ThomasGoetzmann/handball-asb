using HandballAsb.Web.Theme;

namespace HandballAsb.Web.Notices;

/// <summary>
/// Messages à diffuser, dans l'ordre : un seul est affiché à la fois (le premier non lu). Pour en
/// ajouter un, l'ajouter en fin de liste avec un nouvel <see cref="Notice.Id"/>.
/// </summary>
public static class NoticeCatalog
{
    public static readonly IReadOnlyList<Notice> All =
    [
        new("noel-2026", "Joyeux Noël !",
            "Le club vous souhaite de belles fêtes de fin d'année. L'application s'est habillée pour " +
            "l'occasion ; pour retrouver l'ancien look, choisissez le style « Classique » dans " +
            "Préférences > Style.", StylePreference.Noel),
        new("nouvelan-2027", "Place au Nouvel An !",
            "L'application a enfilé sa tenue de réveillon. Pour changer de look, choisissez un autre " +
            "style dans Préférences > Style.", StylePreference.NouvelAn),
    ];
}
