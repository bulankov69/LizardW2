namespace LizardInstaller.Services;

internal static class PeImage
{
    public const ushort MachineAmd64 = 0x8664;
    public const ushort MachineI386 = 0x014C;

    public static ushort? ReadMachine(string exePath)
    {
        try
        {
            using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Span<byte> dos = stackalloc byte[64];
            if (fs.Read(dos) < 64)
                return null;

            if (dos[0] != (byte)'M' || dos[1] != (byte)'Z')
                return null;

            var eLfanew = BitConverter.ToInt32(dos.Slice(0x3C, 4));
            if (eLfanew < 0 || eLfanew > fs.Length - 6)
                return null;

            fs.Position = eLfanew;
            Span<byte> peSig = stackalloc byte[4];
            if (fs.Read(peSig) != 4)
                return null;

            if (peSig[0] != (byte)'P' || peSig[1] != (byte)'E' || peSig[2] != 0 || peSig[3] != 0)
                return null;

            Span<byte> machine = stackalloc byte[2];
            if (fs.Read(machine) != 2)
                return null;

            return BitConverter.ToUInt16(machine);
        }
        catch
        {
            return null;
        }
    }

    public static string MachineToArchName(ushort machine) =>
        machine == MachineAmd64 ? "x64" : machine == MachineI386 ? "x86" : $"0x{machine:X4}";
}
