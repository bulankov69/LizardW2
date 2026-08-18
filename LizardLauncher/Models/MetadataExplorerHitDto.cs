namespace LizardLauncher.Models;

/// <summary>One row from offline Il2CPP metadata search (launcher Explorer tab).</summary>
public sealed class MetadataExplorerHitDto
{
    public string ReturnType { get; set; } = "";
    public string QualifiedMethod { get; set; } = "";
    public string ParamList { get; set; } = "";
    public string RvaText { get; set; } = "";
}
