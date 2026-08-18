using LizardLauncher.Models;

namespace LizardLauncher.Services;

/// <summary>Maps Explorer metadata hits to <see cref="LizardHookConfigEntry"/> (Il2CPP symbol uses $$ between type and method).</summary>
public static class ExplorerHookPreset
{
    /// <summary>Last "::" in qualified name becomes Il2CPP hook prefix delimiter "$$".</summary>
    public static string FullNameFromQualifiedMethod(string qualifiedMethod)
    {
        if (string.IsNullOrWhiteSpace(qualifiedMethod))
            return "";
        var idx = qualifiedMethod.LastIndexOf("::", StringComparison.Ordinal);
        if (idx < 0)
            return qualifiedMethod.Trim();
        return string.Concat(qualifiedMethod.AsSpan(0, idx), "$$", qualifiedMethod.AsSpan(idx + 2));
    }

    public static LizardHookConfigEntry EntryFromExplorerHit(MetadataExplorerHitDto hit)
    {
        var full = FullNameFromQualifiedMethod(hit.QualifiedMethod);
        var sig = LizardHookSignatureKind.BoolThisMethod;
        return new LizardHookConfigEntry
        {
            FullName = full,
            ParamsInsideParens = LizardHooksConfigParser.SignatureParamPrototype(sig),
            Signature = sig,
            DisplayName = string.IsNullOrEmpty(full) ? hit.QualifiedMethod : full,
            EnabledOnStart = false,
            ParamCount = LizardHooksConfigParser.DefaultParamCountFromSignature(sig),
            ReturnLiteral = "false",
            LogLine = "",
        };
    }
}
