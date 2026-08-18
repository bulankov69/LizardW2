using System.ComponentModel;
using System.Runtime.CompilerServices;
using LizardLauncher.Localization;

namespace LizardLauncher.Models;

public sealed class GameCandidate : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    public GameSourceKind SourceKind { get; init; } = GameSourceKind.Other;

    public string Title { get; init; } = "";
    public string GameRoot { get; init; } = "";
    public string ExePath { get; init; } = "";
    public string Architecture { get; init; } = "";
    public bool Is64Bit { get; init; }
    public int? MetadataVersion { get; init; }
    public string CompatibilitySummary { get; init; } = "";

    public GameScriptingKind ScriptingKind { get; init; } = GameScriptingKind.Il2Cpp;

    public bool IsIl2Cpp => ScriptingKind == GameScriptingKind.Il2Cpp;

    public string? MetadataPath { get; init; }

    /// <summary>Unity Mono: first *_Data/Managed folder for this game (Assembly-CSharp etc.).</summary>
    public string? MonoManagedDirectory { get; init; }

    public bool LizardFilesPresent { get; init; }

    /// <summary>Favorites are sorted first in the main list (persisted under LocalAppData).</summary>
    public bool IsFavorite { get; init; }

    private bool _isRunning;

    /// <summary>Runtime-only: game .exe process is running (updated by launcher poll).</summary>
    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (_isRunning == value)
                return;
            _isRunning = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(TitleLineDisplay));
        }
    }

    /// <summary>List column: title with localized “running” suffix when applicable.</summary>
    public string TitleLineDisplay =>
        IsRunning ? $"{Title} — {Ui.T("Game.Running")}" : Title;

    public string MetadataVersionDisplay => MetadataVersion?.ToString() ?? "—";

    public string SourceDisplay => Ui.SourceKindLabel(SourceKind);

    public string LizardInstalledDisplay => Ui.T(LizardFilesPresent ? "InstalledYes" : "InstalledNo");

    public string RuntimeDisplay =>
        ScriptingKind == GameScriptingKind.Il2Cpp ? Ui.T("Runtime.Il2Cpp") : Ui.T("Runtime.Mono");

    public GameCandidate WithFavorite(bool favorite)
    {
        if (IsFavorite == favorite)
            return this;
        return CloneCore(isFavorite: favorite);
    }

    public GameCandidate WithLizardInstalled(bool installed)
    {
        if (LizardFilesPresent == installed)
            return this;
        return CloneCore(lizardInstalled: installed);
    }

    private GameCandidate CloneCore(bool? isFavorite = null, bool? lizardInstalled = null)
    {
        var c = new GameCandidate
        {
            SourceKind = SourceKind,
            Title = Title,
            GameRoot = GameRoot,
            ExePath = ExePath,
            Architecture = Architecture,
            Is64Bit = Is64Bit,
            MetadataVersion = MetadataVersion,
            CompatibilitySummary = CompatibilitySummary,
            ScriptingKind = ScriptingKind,
            MetadataPath = MetadataPath,
            MonoManagedDirectory = MonoManagedDirectory,
            LizardFilesPresent = lizardInstalled ?? LizardFilesPresent,
            IsFavorite = isFavorite ?? IsFavorite,
        };
        c.IsRunning = IsRunning;
        return c;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
