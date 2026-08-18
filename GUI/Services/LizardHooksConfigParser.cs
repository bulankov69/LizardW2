using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace LizardLauncher.Services;

public enum LizardHookSignatureKind
{
    BoolMethod,
    BoolThisMethod,
    BoolThisScenes,
    BoolThis4,
    BoolThis5,
}

public enum LizardHookTargetKind
{
    Any,
    Function,
    Method,
    Field,
}

public enum LizardFieldValueType
{
    Bool,
    Int32,
    Float,
    Double,
}

public enum LizardFieldUpdatePolicy
{
    Once,
    Always,
}

public sealed class LizardHookConfigEntry : INotifyPropertyChanged
{
    public string FullName { get; set; } = "";

    public string ParamsInsideParens { get; set; } = "";

    public LizardHookSignatureKind Signature { get; set; } = LizardHookSignatureKind.BoolThisMethod;
    public LizardHookTargetKind Kind { get; set; } = LizardHookTargetKind.Any;
    public LizardFieldValueType FieldValueType { get; set; } = LizardFieldValueType.Int32;
    public LizardFieldUpdatePolicy FieldUpdatePolicy { get; set; } = LizardFieldUpdatePolicy.Always;
    public string FieldValue { get; set; } = "0";
    public ulong FieldInstancePtr { get; set; }
    public int FieldIntervalMs { get; set; } = 250;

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

    public string ReturnLiteral { get; set; } = "false";

    public string LogLine { get; set; } = "";

    public LizardHookConfigEntry Clone() =>
        new()
        {
            FullName = FullName,
            ParamsInsideParens = ParamsInsideParens,
            Signature = Signature,
            Kind = Kind,
            FieldValueType = FieldValueType,
            FieldUpdatePolicy = FieldUpdatePolicy,
            FieldValue = FieldValue,
            FieldInstancePtr = FieldInstancePtr,
            FieldIntervalMs = FieldIntervalMs,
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
    private static readonly Regex KindRe = new(@"\bkind\s+(function|method|field|any)\s*[;]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FieldTypeRe = new(@"\b(?:field_type|field_value_type|value_type|type)\s+(bool|int32|float|double)\s*[;]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FieldValueRe = new(@"\b(?:field_value|value)\s+([^;\r\n]+)\s*[;]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FieldUpdateRe = new(@"\b(?:update|field_update_policy|update_policy)\s+(once|always)\s*[;]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FieldInstancePtrRe = new(@"\binstance_ptr\s+(0x[0-9a-fA-F]+|\d+)\s*[;]", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex FieldIntervalMsRe = new(@"\binterval_ms\s+(\d+)\s*[;]", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static void SkipUtf8Bom(ref ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            bytes = bytes.Slice(3);
    }

    public static string StripLeadingUtf8Bom(string utf8Content) =>
        !string.IsNullOrEmpty(utf8Content) && utf8Content[0] == '\uFEFF' ? utf8Content[1..] : utf8Content;

    public static string NormalizeHookReturnLiteral(string? token)
    {
        var t = (token ?? "").Trim();
        if (string.IsNullOrEmpty(t))
            return "false";
        if (t.Length >= 2 && t[0] == '"' && t[^1] == '"')
            return t;
        if (string.Equals(t, "true", StringComparison.OrdinalIgnoreCase))
            return "true";
        if (string.Equals(t, "false", StringComparison.OrdinalIgnoreCase))
            return "false";
        if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
            return t;
        return $"\"{EscapeCString(t)}\"";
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
            def.Kind = LizardHookTargetKind.Any;
            def.FieldValueType = LizardFieldValueType.Int32;
            def.FieldUpdatePolicy = LizardFieldUpdatePolicy.Always;
            def.FieldValue = "0";
            def.FieldInstancePtr = 0;
            def.FieldIntervalMs = 250;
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

            var km = KindRe.Match(body);
            if (km.Success)
            {
                def.Kind = km.Groups[1].Value.Trim().ToLowerInvariant() switch
                {
                    "function" => LizardHookTargetKind.Function,
                    "method" => LizardHookTargetKind.Method,
                    "field" => LizardHookTargetKind.Field,
                    _ => LizardHookTargetKind.Any
                };
            }

            var ftr = FieldTypeRe.Match(body);
            if (ftr.Success)
            {
                def.FieldValueType = ftr.Groups[1].Value.Trim().ToLowerInvariant() switch
                {
                    "bool" => LizardFieldValueType.Bool,
                    "float" => LizardFieldValueType.Float,
                    "double" => LizardFieldValueType.Double,
                    _ => LizardFieldValueType.Int32,
                };
            }

            var fvr = FieldValueRe.Match(body);
            if (fvr.Success)
                def.FieldValue = fvr.Groups[1].Value.Trim();

            var fur = FieldUpdateRe.Match(body);
            if (fur.Success)
                def.FieldUpdatePolicy = string.Equals(fur.Groups[1].Value, "once", StringComparison.OrdinalIgnoreCase)
                    ? LizardFieldUpdatePolicy.Once
                    : LizardFieldUpdatePolicy.Always;

            var fpr = FieldInstancePtrRe.Match(body);
            if (fpr.Success)
            {
                var token = fpr.Groups[1].Value.Trim();
                try
                {
                    def.FieldInstancePtr = token.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                        ? Convert.ToUInt64(token[2..], 16)
                        : Convert.ToUInt64(token, CultureInfo.InvariantCulture);
                }
                catch
                {
                    def.FieldInstancePtr = 0;
                }
            }

            var fir = FieldIntervalMsRe.Match(body);
            if (fir.Success && int.TryParse(fir.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var iv))
                def.FieldIntervalMs = Math.Clamp(iv, 10, 60000);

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
            sb.Append(d.Kind == LizardHookTargetKind.Field ? "" : SignatureParamPrototype(d.Signature));
            sb.Append(") {\n");
            sb.Append("    name \"");
            sb.Append(EscapeCString(display));
            sb.Append("\";\n");
            sb.Append("    enabled ");
            sb.Append(d.EnabledOnStart ? "true;\n" : "false;\n");
            sb.Append("    kind ");
            sb.Append(d.Kind switch
            {
                LizardHookTargetKind.Function => "function;\n",
                LizardHookTargetKind.Method => "method;\n",
                LizardHookTargetKind.Field => "field;\n",
                _ => "any;\n"
            });
            if (d.Kind == LizardHookTargetKind.Field)
            {
                sb.Append("    field_type ");
                sb.Append(d.FieldValueType switch
                {
                    LizardFieldValueType.Bool => "bool",
                    LizardFieldValueType.Float => "float",
                    LizardFieldValueType.Double => "double",
                    _ => "int32"
                });
                sb.Append(";\n");
                sb.Append("    value ");
                sb.Append(string.IsNullOrWhiteSpace(d.FieldValue) ? "0" : d.FieldValue.Trim());
                sb.Append(";\n");
                sb.Append("    update ");
                sb.Append(d.FieldUpdatePolicy == LizardFieldUpdatePolicy.Once ? "once" : "always");
                sb.Append(";\n");
                sb.Append("    interval_ms ");
                sb.Append(Math.Clamp(d.FieldIntervalMs, 10, 60000).ToString(CultureInfo.InvariantCulture));
                sb.Append(";\n");
                if (d.FieldInstancePtr != 0)
                {
                    sb.Append("    instance_ptr 0x");
                    sb.Append(d.FieldInstancePtr.ToString("X", CultureInfo.InvariantCulture));
                    sb.Append(";\n");
                }
            }
            else
            {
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
            }

            sb.Append("}\n\n");
        }

        return sb.ToString();
    }
}
