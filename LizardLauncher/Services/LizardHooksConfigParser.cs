using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace LizardLauncher.Services;

/// <summary>Соответствует <c>hook_config.cpp</c>: блоки <c>Namespace.Class$$method(params) { … }</c>.</summary>
public enum LizardHookSignatureKind
{
    BoolMethod,
    BoolThisMethod,
    BoolThisScenes,
    BoolThis4,
    BoolThis5,
}

public sealed class LizardHookConfigEntry : INotifyPropertyChanged
{
    public string FullName { get; set; } = "";

    /// <summary>Строка внутри первой пары скобок (как в файле).</summary>
    public string ParamsInsideParens { get; set; } = "";

    public LizardHookSignatureKind Signature { get; set; } = LizardHookSignatureKind.BoolThisMethod;

    private string _displayName = "";
    public string DisplayName
    {
        get => _displayName;
        set
        {
            if (_displayName == value)
                return;
            _displayName = value ?? "";
            OnPropertyChanged();
        }
    }
    public bool EnabledOnStart { get; set; } = true;
    public int ParamCount { get; set; }

    /// <summary>Символ после <c>return</c> (в рантайме учитывается только <c>true</c>/<c>false</c> без учёта регистра).</summary>
    public string ReturnLiteral { get; set; } = "false";

    public string LogLine { get; set; } = "";

    public LizardHookConfigEntry Clone() =>
        new()
        {
            FullName = FullName,
            ParamsInsideParens = ParamsInsideParens,
            Signature = Signature,
            DisplayName = DisplayName,
            EnabledOnStart = EnabledOnStart,
            ParamCount = ParamCount,
            ReturnLiteral = ReturnLiteral,
            LogLine = LogLine,
        };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public static class LizardHooksConfigParser
{
    private static readonly Regex ParamRe = new(@"\bparam(?:_count)?\s+(\d+)\s*[;]", RegexOptions.Compiled);
    private static readonly Regex ReturnRe = new(@"\breturn\s+(\S+)\s*;", RegexOptions.Compiled);
    private static readonly Regex PrintfRe = new(@"printf\s*\(\s*""((?:\\.|[^""\\])*)""\s*\)", RegexOptions.Compiled);
    private static readonly Regex EnabledRe = new(@"\b(enabled|enabled_on_start|start_enabled)\s+(true|false)\s*[;]", RegexOptions.Compiled);
    private static readonly Regex NameRe = new(@"\b(name|title)\s*""((?:\\.|[^""\\])*)""\s*[;]", RegexOptions.Compiled);
    private static readonly Regex HeaderRe = new(@"([^\s(]+)\s*\(([^)]*)\)\s*\{", RegexOptions.Compiled);

    public static void SkipUtf8Bom(ref ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            bytes = bytes.Slice(3);
    }

    /// <summary>Убирает UTF-16 BOM символ после <see cref="Encoding.UTF8"/> / File.ReadAllText.</summary>
    public static string StripLeadingUtf8Bom(string utf8Content) =>
        !string.IsNullOrEmpty(utf8Content) && utf8Content[0] == '\uFEFF' ? utf8Content[1..] : utf8Content;

    /// <summary>При записи конфига: только <c>true</c> интерпретируется как успех заглушки, остальное — <c>false</c>.</summary>
    public static string NormalizeHookReturnLiteral(string? token)
    {
        var t = (token ?? "").Trim();
        return string.Equals(t, "true", StringComparison.OrdinalIgnoreCase) ? "true" : "false";
    }

    public static string StripLineComments(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length;)
        {
            if (i + 1 < s.Length && s[i] == '/' && s[i + 1] == '/')
            {
                var end = s.IndexOf('\n', i);
                if (end < 0)
                    break;
                i = end;
                continue;
            }

            sb.Append(s[i]);
            i++;
        }

        return sb.ToString();
    }

    public static int CountDwordPointers(string p)
    {
        var n = 0;
        var pos = 0;
        while (pos < p.Length)
        {
            pos = p.IndexOf("DWORD", pos, StringComparison.Ordinal);
            if (pos < 0)
                break;
            var after = pos + 5;
            while (after < p.Length && (p[after] == ' ' || p[after] == '\t'))
                after++;
            if (after < p.Length && p[after] == '*')
                n++;
            pos += 5;
        }

        return n;
    }

    public static LizardHookSignatureKind InferSignatureFromParamList(string paramsInsideParens) =>
        CountDwordPointers(paramsInsideParens) switch
        {
            1 => LizardHookSignatureKind.BoolMethod,
            2 => LizardHookSignatureKind.BoolThisMethod,
            3 => LizardHookSignatureKind.BoolThisScenes,
            4 => LizardHookSignatureKind.BoolThis4,
            5 => LizardHookSignatureKind.BoolThis5,
            _ => LizardHookSignatureKind.BoolThisMethod,
        };

    public static int DefaultParamCountFromSignature(LizardHookSignatureKind sig) =>
        sig switch
        {
            LizardHookSignatureKind.BoolMethod => 0,
            LizardHookSignatureKind.BoolThisMethod => 0,
            LizardHookSignatureKind.BoolThisScenes => 1,
            LizardHookSignatureKind.BoolThis4 => 2,
            LizardHookSignatureKind.BoolThis5 => 3,
            _ => 0,
        };

    public static string SignatureParamPrototype(LizardHookSignatureKind sig) =>
        sig switch
        {
            LizardHookSignatureKind.BoolMethod => "DWORD* method",
            LizardHookSignatureKind.BoolThisMethod => "DWORD* __this, DWORD* method",
            LizardHookSignatureKind.BoolThisScenes => "DWORD* __this, DWORD* scenes, DWORD* method",
            LizardHookSignatureKind.BoolThis4 => "DWORD* __this, DWORD* a2, DWORD* a3, DWORD* method",
            LizardHookSignatureKind.BoolThis5 => "DWORD* __this, DWORD* a2, DWORD* a3, DWORD* a4, DWORD* method",
            _ => "DWORD* __this, DWORD* method",
        };

    public static string UnescapeCString(string input)
    {
        var o = new StringBuilder(input.Length);
        for (var i = 0; i < input.Length; i++)
        {
            if (input[i] != '\\' || i + 1 >= input.Length)
            {
                o.Append(input[i]);
                continue;
            }

            var c = input[++i];
            switch (c)
            {
                case 'n': o.Append('\n'); break;
                case 'r': o.Append('\r'); break;
                case 't': o.Append('\t'); break;
                case '\\': o.Append('\\'); break;
                case '"': o.Append('"'); break;
                default: o.Append('\\'); o.Append(c); break;
            }
        }

        return o.ToString();
    }

    public static string EscapeCString(string input)
    {
        var o = new StringBuilder(input.Length + 8);
        foreach (var c in input)
        {
            switch (c)
            {
                case '\\': o.Append(@"\\"); break;
                case '"': o.Append("\\\""); break;
                case '\n': o.Append(@"\n"); break;
                case '\r': o.Append(@"\r"); break;
                case '\t': o.Append(@"\t"); break;
                default: o.Append(c); break;
            }
        }

        return o.ToString();
    }

    /// <returns>Пустой список если не найдено ни одного блока с <c>$$</c>.</returns>
    public static List<LizardHookConfigEntry> Parse(string utf8Content)
    {
        var content = StripLineComments(utf8Content);
        var hooks = new List<LizardHookConfigEntry>();
        var searchStart = 0;
        while (searchStart < content.Length)
        {
            var m = HeaderRe.Match(content, searchStart);
            if (!m.Success)
                break;

            var fullName = m.Groups[1].Value;
            if (!fullName.Contains("$$", StringComparison.Ordinal))
            {
                searchStart = m.Index + 1;
                continue;
            }

            var braceOpen = m.Index + m.Length - 1;
            if (braceOpen >= content.Length || content[braceOpen] != '{')
            {
                searchStart = m.Index + 1;
                continue;
            }

            var braceClose = -1;
            var depth = 0;
            for (var i = braceOpen; i < content.Length; i++)
            {
                if (content[i] == '{')
                    depth++;
                else if (content[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        braceClose = i;
                        break;
                    }
                }
            }

            if (braceClose < 0)
                break;

            var body = content.Substring(braceOpen + 1, braceClose - braceOpen - 1);
            var paramsInside = m.Groups[2].Value;

            var def = new LizardHookConfigEntry
            {
                FullName = fullName,
                ParamsInsideParens = paramsInside,
                Signature = InferSignatureFromParamList(paramsInside),
            };

            def.ParamCount = DefaultParamCountFromSignature(def.Signature);
            def.EnabledOnStart = true;
            def.ReturnLiteral = "false";
            def.LogLine = "";
            def.DisplayName = def.FullName;

            var pm = ParamRe.Match(body);
            if (pm.Success && int.TryParse(pm.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var pc))
                def.ParamCount = pc;

            var rm = ReturnRe.Match(body);
            if (rm.Success)
                def.ReturnLiteral = rm.Groups[1].Value.Trim();

            var fm = PrintfRe.Match(body);
            if (fm.Success)
                def.LogLine = UnescapeCString(fm.Groups[1].Value);

            var em = EnabledRe.Match(body);
            if (em.Success)
                def.EnabledOnStart = em.Groups[2].Value == "true";

            var nm = NameRe.Match(body);
            if (nm.Success)
                def.DisplayName = UnescapeCString(nm.Groups[2].Value);

            hooks.Add(def);
            searchStart = braceClose + 1;
        }

        return hooks;
    }

    public static string Serialize(IReadOnlyList<LizardHookConfigEntry> hooks, bool writeBom = true)
    {
        var sb = new StringBuilder();
        if (writeBom)
            sb.Append('\uFEFF');

        foreach (var d in hooks)
        {
            var display = string.IsNullOrEmpty(d.DisplayName) ? d.FullName : d.DisplayName;
            sb.Append(d.FullName);
            sb.Append('(');
            sb.Append(SignatureParamPrototype(d.Signature));
            sb.Append(") {\n");
            sb.Append("    name \"");
            sb.Append(EscapeCString(display));
            sb.Append("\";\n");
            sb.Append("    enabled ");
            sb.Append(d.EnabledOnStart ? "true;\n" : "false;\n");
            sb.Append("    param_count ");
            sb.Append(d.ParamCount.ToString(CultureInfo.InvariantCulture));
            sb.Append(";\n");
            sb.Append("    return ");
            sb.Append(NormalizeHookReturnLiteral(d.ReturnLiteral));
            sb.Append(";\n");
            if (!string.IsNullOrEmpty(d.LogLine))
            {
                sb.Append("    printf(\"");
                sb.Append(EscapeCString(d.LogLine));
                sb.Append("\");\n");
            }

            sb.Append("}\n\n");
        }

        return sb.ToString();
    }
}
