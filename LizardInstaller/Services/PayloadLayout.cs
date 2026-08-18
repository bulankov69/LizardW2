namespace LizardInstaller.Services;

public static class PayloadLayout
{
    public sealed record ResolvedPayload(string? X64Dir, string? X86Dir, string? ReleaseRoot);

    public static ResolvedPayload Resolve(string? startDirectory)
    {
        if (string.IsNullOrWhiteSpace(startDirectory))
            return new ResolvedPayload(null, null, null);

        var dir = new DirectoryInfo(startDirectory);
        for (var i = 0; i < 8 && dir != null; i++)
        {
            var x64 = Path.Combine(dir.FullName, "x64", "Lizard.dll");
            var x86 = Path.Combine(dir.FullName, "x86", "Lizard.dll");
            var has64 = File.Exists(x64);
            var has86 = File.Exists(x86);
            if (has64 || has86)
            {
                return new ResolvedPayload(
                    has64 ? Path.Combine(dir.FullName, "x64") : null,
                    has86 ? Path.Combine(dir.FullName, "x86") : null,
                    dir.FullName);
            }

            dir = dir.Parent;
        }

        return new ResolvedPayload(null, null, null);
    }
}
