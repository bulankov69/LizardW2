#include "pch.h"
#include "hook_config.h"

#include <cctype>
#include <cstdio>
#include <cstdlib>
#include <regex>

static void StripLineComments(std::string& s) {
    size_t i = 0;
    while (i < s.size()) {
        if (i + 1 < s.size() && s[i] == '/' && s[i + 1] == '/') {
            size_t end = s.find('\n', i);
            if (end == std::string::npos) {
                s.erase(i);
                break;
            }
            s.erase(i, end - i);
            continue;
        }
        ++i;
    }
}

static void SkipUtf8Bom(std::string& s) {
    if (s.size() >= 3 && (unsigned char)s[0] == 0xEF && (unsigned char)s[1] == 0xBB && (unsigned char)s[2] == 0xBF) {
        s.erase(0, 3);
    }
}

static bool ReadWholeFile(const std::wstring& path, std::string& out) {
    FILE* f = nullptr;
    if (_wfopen_s(&f, path.c_str(), L"rb") != 0 || !f) return false;
    if (fseek(f, 0, SEEK_END) != 0) {
        fclose(f);
        return false;
    }
    long sz = ftell(f);
    if (sz < 0) {
        fclose(f);
        return false;
    }
    if (fseek(f, 0, SEEK_SET) != 0) {
        fclose(f);
        return false;
    }
    out.resize((size_t)sz);
    size_t rd = fread(out.data(), 1, (size_t)sz, f);
    fclose(f);
    if (rd != (size_t)sz) return false;
    return true;
}

static std::string UnescapeCString(const std::string& in) {
    std::string o;
    o.reserve(in.size());
    for (size_t i = 0; i < in.size(); ++i) {
        if (in[i] != '\\' || i + 1 >= in.size()) {
            o += in[i];
            continue;
        }
        char c = in[++i];
        switch (c) {
        case 'n': o += '\n'; break;
        case 'r': o += '\r'; break;
        case 't': o += '\t'; break;
        case '\\': o += '\\'; break;
        case '"': o += '"'; break;
        default: o += '\\'; o += c; break;
        }
    }
    return o;
}

static std::string EscapeCString(const std::string& in) {
    std::string out;
    out.reserve(in.size());
    for (char c : in) {
        switch (c) {
        case '\\': out += "\\\\"; break;
        case '"': out += "\\\""; break;
        case '\n': out += "\\n"; break;
        case '\r': out += "\\r"; break;
        case '\t': out += "\\t"; break;
        default: out += c; break;
        }
    }
    return out;
}

static std::string TrimCopy(const std::string& s) {
    size_t b = 0;
    while (b < s.size() && (s[b] == ' ' || s[b] == '\t' || s[b] == '\r' || s[b] == '\n')) b++;
    size_t e = s.size();
    while (e > b && (s[e - 1] == ' ' || s[e - 1] == '\t' || s[e - 1] == '\r' || s[e - 1] == '\n')) e--;
    return s.substr(b, e - b);
}

static void ParseReturnLiteral(const std::string& tokenRaw, HookDefinition& def) {
    std::string token = TrimCopy(tokenRaw);
    if (token.empty()) {
        def.return_value_type = HookReturnValueType::Bool;
        def.return_literal = "false";
        return;
    }
    if (token.size() >= 2 && token.front() == '"' && token.back() == '"') {
        def.return_value_type = HookReturnValueType::Text;
        def.return_literal = UnescapeCString(token.substr(1, token.size() - 2));
        return;
    }
    std::string low = token;
    for (char& ch : low) ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));
    if (low == "true" || low == "false") {
        def.return_value_type = HookReturnValueType::Bool;
        def.return_literal = (low == "true") ? "true" : "false";
        return;
    }
    if (token.find_first_of(".eE") != std::string::npos) {
        def.return_value_type = HookReturnValueType::Float;
        def.return_literal = token;
        return;
    }
    def.return_value_type = HookReturnValueType::Int32;
    def.return_literal = token;
}

static std::string BuildReturnLiteralForSave(const HookDefinition& def) {
    switch (def.return_value_type) {
    case HookReturnValueType::Text:
        return "\"" + EscapeCString(def.return_literal) + "\"";
    case HookReturnValueType::Float:
    case HookReturnValueType::Int32:
        return def.return_literal.empty() ? "0" : def.return_literal;
    case HookReturnValueType::Bool:
    default: {
        std::string t = def.return_literal;
        for (char& ch : t) ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));
        return (t == "true") ? "true" : "false";
    }
    }
}

static int CountDWORDPointers(const std::string& p) {
    int n = 0;
    for (size_t pos = 0; pos < p.size();) {
        pos = p.find("DWORD", pos);
        if (pos == std::string::npos) break;
        size_t after = pos + 5;
        while (after < p.size() && (p[after] == ' ' || p[after] == '\t')) after++;
        if (after < p.size() && p[after] == '*') n++;
        pos += 5;
    }
    return n;
}

static int DefaultParamCountFromSignature(HookSignature sig) {
    switch (sig) {
    case HookSignature::BoolMethod: return 0;
    case HookSignature::BoolThisMethod: return 0;
    case HookSignature::BoolThisScenes: return 1;
    case HookSignature::BoolThis4: return 2;
    case HookSignature::BoolThis5: return 3;
    default: return 0;
    }
}

static HookTargetKind ParseHookTargetKind(const std::string& body) {
    std::regex kindRe(R"(\bkind\s+(function|method|field|any)\s*[;])", std::regex::icase);
    std::smatch km;
    if (!std::regex_search(body, km, kindRe))
        return HookTargetKind::Any;
    std::string tok = km[1].str();
    for (char& ch : tok) ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));
    if (tok == "function") return HookTargetKind::Function;
    if (tok == "method") return HookTargetKind::Method;
    if (tok == "field") return HookTargetKind::Field;
    return HookTargetKind::Any;
}

static const char* HookTargetKindToString(HookTargetKind kind) {
    switch (kind) {
    case HookTargetKind::Function: return "function";
    case HookTargetKind::Method: return "method";
    case HookTargetKind::Field: return "field";
    default: return "any";
    }
}

static FieldValueType ParseFieldValueType(const std::string& body) {
    std::regex re(R"(\bfield_type\s+(bool|int32|float|double)\s*[;])", std::regex::icase);
    std::smatch m;
    if (!std::regex_search(body, m, re))
        return FieldValueType::Int32;
    std::string tok = m[1].str();
    for (char& ch : tok) ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));
    if (tok == "bool") return FieldValueType::Bool;
    if (tok == "float") return FieldValueType::Float;
    if (tok == "double") return FieldValueType::Double;
    return FieldValueType::Int32;
}

static const char* FieldValueTypeToString(FieldValueType t) {
    switch (t) {
    case FieldValueType::Bool: return "bool";
    case FieldValueType::Float: return "float";
    case FieldValueType::Double: return "double";
    default: return "int32";
    }
}

static FieldUpdatePolicy ParseFieldUpdatePolicy(const std::string& body) {
    std::regex re(R"(\bupdate\s+(once|always)\s*[;])", std::regex::icase);
    std::smatch m;
    if (!std::regex_search(body, m, re))
        return FieldUpdatePolicy::Always;
    std::string tok = m[1].str();
    for (char& ch : tok) ch = static_cast<char>(std::tolower(static_cast<unsigned char>(ch)));
    return tok == "once" ? FieldUpdatePolicy::Once : FieldUpdatePolicy::Always;
}

static const char* FieldUpdatePolicyToString(FieldUpdatePolicy p) {
    return p == FieldUpdatePolicy::Once ? "once" : "always";
}

static const char* SignatureParamPrototype(HookSignature sig) {
    switch (sig) {
    case HookSignature::BoolMethod: return "DWORD* method";
    case HookSignature::BoolThisMethod: return "DWORD* __this, DWORD* method";
    case HookSignature::BoolThisScenes: return "DWORD* __this, DWORD* scenes, DWORD* method";
    case HookSignature::BoolThis4: return "DWORD* __this, DWORD* a2, DWORD* a3, DWORD* method";
    case HookSignature::BoolThis5: return "DWORD* __this, DWORD* a2, DWORD* a3, DWORD* a4, DWORD* method";
    default: return "DWORD* __this, DWORD* method";
    }
}

HookSignature InferSignatureFromParamList(const std::string& params_inside_parens) {
    int count = CountDWORDPointers(params_inside_parens);
    switch (count) {
    case 1: return HookSignature::BoolMethod;
    case 2: return HookSignature::BoolThisMethod;
    case 3: return HookSignature::BoolThisScenes;
    case 4: return HookSignature::BoolThis4;
    case 5: return HookSignature::BoolThis5;
    default: return HookSignature::BoolThisMethod;
    }
}

void SplitIl2CppFullName(const std::string& full_name, std::string& namespaze, std::string& class_name, std::string& method_name) {
    namespaze.clear();
    class_name.clear();
    method_name.clear();
    const size_t p = full_name.rfind("$$");
    if (p == std::string::npos) {
        class_name = full_name;
        return;
    }
    std::string left = full_name.substr(0, p);
    method_name = full_name.substr(p + 2);
    const size_t dot = left.rfind('.');
    if (dot == std::string::npos) {
        class_name = left;
    } else {
        namespaze = left.substr(0, dot);
        class_name = left.substr(dot + 1);
    }
}

static void ParseHookBody(const std::string& body, HookDefinition& def) {
    def.kind = ParseHookTargetKind(body);
    def.field_value_type = ParseFieldValueType(body);
    def.field_update_policy = ParseFieldUpdatePolicy(body);
    def.field_value = "0";
    def.field_instance_ptr = 0;
    def.field_interval_ms = 250;
    def.param_count = DefaultParamCountFromSignature(def.signature);
    def.enabled_on_start = true;
    def.return_value_type = HookReturnValueType::Bool;
    def.return_literal = "false";
    def.log_line.clear();
    def.display_name = def.full_name;

    std::regex paramRe(R"(\bparam(?:_count)?\s+(\d+)\s*[;])");
    std::smatch pm;
    if (std::regex_search(body, pm, paramRe)) {
        def.param_count = (int)strtol(pm[1].str().c_str(), nullptr, 10);
    }

    std::regex retRe(R"(\breturn\s+([^;\r\n]+)\s*;)");
    std::smatch rm;
    if (std::regex_search(body, rm, retRe)) {
        ParseReturnLiteral(rm[1].str(), def);
    }

    std::regex printfRe(R"rx(printf\s*\(\s*"((?:\\.|[^"\\])*)"\s*\))rx");
    std::smatch fm;
    if (std::regex_search(body, fm, printfRe)) {
        def.log_line = UnescapeCString(fm[1]);
    }

    std::regex enabledRe(R"(\b(enabled|enabled_on_start|start_enabled)\s+(true|false)\s*[;])");
    std::smatch em;
    if (std::regex_search(body, em, enabledRe)) {
        def.enabled_on_start = (em[2] == "true");
    }

    std::regex nameRe(R"rx(\b(name|title)\s*"((?:\\.|[^"\\])*)"\s*[;])rx");
    std::smatch nm;
    if (std::regex_search(body, nm, nameRe)) {
        def.display_name = UnescapeCString(nm[2]);
    }

    std::regex valueRe(R"(\bvalue\s+([^;\r\n]+)\s*[;])", std::regex::icase);
    std::smatch vm;
    if (std::regex_search(body, vm, valueRe)) {
        std::string raw = vm[1].str();
        while (!raw.empty() && (raw.front() == ' ' || raw.front() == '\t')) raw.erase(raw.begin());
        while (!raw.empty() && (raw.back() == ' ' || raw.back() == '\t')) raw.pop_back();
        if (!raw.empty()) def.field_value = raw;
    }

    std::regex ptrRe(R"(\binstance_ptr\s+(0x[0-9a-fA-F]+|\d+)\s*[;])", std::regex::icase);
    std::smatch pm2;
    if (std::regex_search(body, pm2, ptrRe)) {
        def.field_instance_ptr = (uintptr_t)strtoull(pm2[1].str().c_str(), nullptr, 0);
    }

    std::regex intervalRe(R"(\binterval_ms\s+(\d+)\s*[;])", std::regex::icase);
    std::smatch im;
    if (std::regex_search(body, im, intervalRe)) {
        def.field_interval_ms = (int)strtol(im[1].str().c_str(), nullptr, 10);
        if (def.field_interval_ms < 10) def.field_interval_ms = 10;
        if (def.field_interval_ms > 60000) def.field_interval_ms = 60000;
    }
}

static void ParseHookDefinitionsFromText(const std::string& s, std::vector<HookDefinition>& out) {
    std::string content = s;
    StripLineComments(content);
    std::regex headerRe(R"(([^\s(]+)\s*\(([^)]*)\)\s*\{)");
    size_t searchStart = 0;
    while (searchStart < content.size()) {
        std::smatch m;
        std::string sub = content.substr(searchStart);
        if (!std::regex_search(sub, m, headerRe)) break;
        size_t relPos = (size_t)m.position(0);
        std::string fullName = m[1].str();
        if (fullName.find("$$") == std::string::npos) {
            searchStart += relPos + 1;
            continue;
        }
        size_t matchLen = (size_t)m.length(0);
        size_t braceOpen = searchStart + relPos + matchLen - 1;
        if (braceOpen >= content.size() || content[braceOpen] != '{') {
            searchStart += relPos + 1;
            continue;
        }
        int depth = 0;
        size_t braceClose = content.size();
        bool found = false;
        for (size_t i = braceOpen; i < content.size(); ++i) {
            if (content[i] == '{') depth++;
            else if (content[i] == '}') {
                depth--;
                if (depth == 0) {
                    braceClose = i;
                    found = true;
                    break;
                }
            }
        }
        if (!found) break;

        std::string body = content.substr(braceOpen + 1, braceClose - braceOpen - 1);
        HookDefinition def;
        def.full_name = std::move(fullName);
        std::string params = m[2].str();
        SplitIl2CppFullName(def.full_name, def.namespaze, def.class_name, def.method_name);
        def.signature = InferSignatureFromParamList(params);
        ParseHookBody(body, def);

        out.push_back(std::move(def));
        searchStart = braceClose + 1;
    }
}

bool LoadGameHookDefinitions(std::vector<HookDefinition>& out_defs, std::wstring& out_config_path) {
    out_defs.clear();
    wchar_t envPath[4096];
    DWORD envLen = GetEnvironmentVariableW(L"LIZARD_HOOKS_FILE", envPath, (DWORD)(sizeof(envPath) / sizeof(envPath[0])));
    if (envLen > 0 && envLen < sizeof(envPath) / sizeof(envPath[0])) {
        out_config_path.assign(envPath);
    } else {
        wchar_t exePath[MAX_PATH];
        if (!GetModuleFileNameW(NULL, exePath, MAX_PATH)) return false;
        std::wstring dir(exePath);
        size_t slash = dir.find_last_of(L"\\/");
        if (slash != std::wstring::npos) dir.resize(slash + 1);
        else dir.clear();
        out_config_path = dir + L"LizardHooks.txt";
    }

    std::string utf8;
    if (!ReadWholeFile(out_config_path, utf8)) return false;
    SkipUtf8Bom(utf8);
    ParseHookDefinitionsFromText(utf8, out_defs);
    return true;
}

bool SaveGameHookDefinitions(const std::vector<HookDefinition>& defs, const std::wstring& config_path) {
    FILE* f = nullptr;
    if (_wfopen_s(&f, config_path.c_str(), L"wb") != 0 || !f) return false;

    static const unsigned char bom[] = { 0xEF, 0xBB, 0xBF };
    if (fwrite(bom, 1, sizeof(bom), f) != sizeof(bom)) {
        fclose(f);
        return false;
    }

    for (const HookDefinition& d : defs) {
        std::string line;
        line.reserve(256);
        line += d.full_name;
        line += "(";
        line += (d.kind == HookTargetKind::Field) ? "" : SignatureParamPrototype(d.signature);
        line += ") {\n";
        line += "    name \"";
        line += EscapeCString(d.display_name.empty() ? d.full_name : d.display_name);
        line += "\";\n";
        line += "    enabled ";
        line += d.enabled_on_start ? "true;\n" : "false;\n";
        line += "    kind ";
        line += HookTargetKindToString(d.kind);
        line += ";\n";
        if (d.kind == HookTargetKind::Field) {
            line += "    field_type ";
            line += FieldValueTypeToString(d.field_value_type);
            line += ";\n";
            line += "    value ";
            line += d.field_value.empty() ? "0" : d.field_value;
            line += ";\n";
            line += "    update ";
            line += FieldUpdatePolicyToString(d.field_update_policy);
            line += ";\n";
            line += "    interval_ms ";
            line += std::to_string(d.field_interval_ms);
            line += ";\n";
            if (d.field_instance_ptr != 0) {
                char buf[64];
                snprintf(buf, sizeof(buf), "0x%llX", (unsigned long long)d.field_instance_ptr);
                line += "    instance_ptr ";
                line += buf;
                line += ";\n";
            }
        } else {
            line += "    param_count ";
            line += std::to_string(d.param_count);
            line += ";\n";
            line += "    return ";
            line += BuildReturnLiteralForSave(d);
            line += ";\n";
            if (!d.log_line.empty()) {
                line += "    printf(\"";
                line += EscapeCString(d.log_line);
                line += "\");\n";
            }
        }
        line += "}\n\n";

        if (fwrite(line.data(), 1, line.size(), f) != line.size()) {
            fclose(f);
            return false;
        }
    }

    fclose(f);
    return true;
}
