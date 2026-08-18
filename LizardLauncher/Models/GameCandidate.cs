using LizardLauncher.Localization;

namespace LizardLauncher.Models;

public sealed class GameCandidate
{
    public GameSourceKind SourceKind { get; init; } = GameSourceKind.Other;

    public string Title { get; init; } = "";
    public string GameRoot { get; init; } = "";
    public string ExePath { get; init; } = "";
    public string Architecture { get; init; } = "";
    public bool Is64Bit { get; init; }
    public int? MetadataVersion { get; init; }
    public string CompatibilitySummary { get; init; } = "";
    public bool IsIl2Cpp { get; init; }
    public string? MetadataPath { get; init; }
    public bool LizardFilesPresent { get; init; }

    public string MetadataVersionDisplay => MetadataVersion?.ToString() ?? "—";

    public string SourceDisplay => Ui.SourceKindLabel(SourceKind);

    public string LizardInstalledDisplay => Ui.T(LizardFilesPresent ? "InstalledYes" : "InstalledNo");
}
