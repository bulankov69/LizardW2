namespace LizardLauncher.Models;

public enum GameSourceKind
{
    Steam,
    EpicGames,
    GogGalaxy,
    CustomFolder,
    /// <summary>Library root from default scan that did not match a known storefront path.</summary>
    Other,
}
