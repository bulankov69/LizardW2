using LizardInstaller.Localization;

namespace LizardInstaller.Services;

public static class Il2CppMetadataReader
{
    private const uint Sanity = 0xFAB11BAF;

    public static int? TryReadVersion(string metadataPath)
    {
        try
        {
            using var fs = new FileStream(metadataPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Span<byte> hdr = stackalloc byte[8];
            if (fs.Read(hdr) < 8)
                return null;

            var magic = BitConverter.ToUInt32(hdr[..4]);
            if (magic != Sanity)
                return null;

            return BitConverter.ToInt32(hdr.Slice(4, 4));
        }
        catch
        {
            return null;
        }
    }

    public static string SummarizeCompatibility(int? version)
    {
        if (version is null)
            return Ui.T("Meta.Unreadable");

        var v = version.Value;
        if (v is >= 24 and <= 31)
            return Ui.Format("Meta.RangeOk", v);

        if (v >= 32)
            return Ui.Format("Meta.Ge32", v);

        return Ui.Format("Meta.Old", v);
    }
}
