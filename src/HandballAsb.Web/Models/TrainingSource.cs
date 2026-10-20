namespace HandballAsb.Web.Models;

/// <summary>Valeurs de la colonne `training.source` et règles qui en dépendent.</summary>
public static class TrainingSource
{
    public const string AutoSlot = "auto_slot";
    public const string Manual = "manual";

    /// <summary>Seul un Entraînement créé à la main est supprimable. Nul pour une occurrence encore virtuelle.</summary>
    public static bool IsCreatedManually(string? source) => source == Manual;
}
