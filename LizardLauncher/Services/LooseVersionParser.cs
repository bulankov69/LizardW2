namespace LizardLauncher.Services;

internal static class LooseVersionParser
{
    public static bool TryParse(string raw, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        var s = raw.Trim();
        if (s.Length >= 1 && (s[0] == 'v' || s[0] == 'V'))
            s = s[1..];

        var parts = s.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return false;

        if (!TryParseNumericPrefix(parts[0], out var major))
            return false;

        var minor = 0;
        var build = 0;
        if (parts.Length >= 2 && !TryParseNumericPrefix(parts[1], out minor))
            return false;
        if (parts.Length >= 3 && !TryParseNumericPrefix(parts[2], out build))
            return false;

        version = new Version(major, minor, build);
        return true;
    }

    private static bool TryParseNumericPrefix(string part, out int value)
    {
        value = 0;
        var i = 0;
        while (i < part.Length && part[i] is >= '0' and <= '9')
            i++;
        if (i == 0)
            return false;
        return int.TryParse(part.AsSpan(0, i), out value);
    }
}
