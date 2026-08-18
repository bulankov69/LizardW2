using System.ComponentModel;
using System.Runtime.CompilerServices;
using LizardLauncher.Models;
using LizardLauncher.Services;

namespace LizardLauncher.Views;

/// <summary>One Explorer hit row with bindings for config +/- and columns.</summary>
public sealed class ExplorerHitRowViewModel : INotifyPropertyChanged
{
    private readonly Func<string, bool> _fullNameInConfig;

    public ExplorerHitRowViewModel(MetadataExplorerHitDto hit, Func<string, bool> fullNameInConfig)
    {
        Hit = hit;
        _fullNameInConfig = fullNameInConfig;
    }

    public MetadataExplorerHitDto Hit { get; }

    public string HookFullName => ExplorerHookPreset.FullNameFromQualifiedMethod(Hit.QualifiedMethod);

    public string ReturnType => Hit.ReturnType;
    public string QualifiedMethod => Hit.QualifiedMethod;
    public string ParamList => Hit.ParamList;
    public string RvaText => Hit.RvaText;

    public bool IsInConfig => _fullNameInConfig(HookFullName);

    public string ConfigToggleGlyph => IsInConfig ? "\u2212" : "+";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void RefreshConfigBindings()
    {
        OnPropertyChanged(nameof(IsInConfig));
        OnPropertyChanged(nameof(ConfigToggleGlyph));
    }

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
