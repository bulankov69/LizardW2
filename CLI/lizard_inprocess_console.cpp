#include "pch.h"
#include "lizard_inprocess_console.h"

#include "hook_config.h"
#include "metadata_explorer.h"
#include "banner_logo.inc"

#include <algorithm>
#include <conio.h>
#include <cstdio>
#include <cstring>
#include <cwchar>
#include <string>
#include <unordered_map>
#include <unordered_set>
#include <vector>
#include <wincon.h>

enum class MainTab { Cheats = 0, Logs = 1, Explorer = 2 };

static std::string ReturnLiteralForEditor(const HookDefinition& def) {
    if (def.return_value_type == HookReturnValueType::Text)
        return "\"" + def.return_literal + "\"";
    return def.return_literal.empty() ? "false" : def.return_literal;
}

static void ParseReturnLiteralFromEditor(const std::string& input, HookDefinition& def) {
    std::string token = input;
    while (!token.empty() && (token.front() == ' ' || token.front() == '\t')) token.erase(token.begin());
    while (!token.empty() && (token.back() == ' ' || token.back() == '\t')) token.pop_back();
    if (token.empty()) token = "false";
    if (token.size() >= 2 && token.front() == '"' && token.back() == '"') {
        def.return_value_type = HookReturnValueType::Text;
        def.return_literal = token.substr(1, token.size() - 2);
        return;
    }
    std::string low = token;
    for (char& ch : low) ch = (char)std::tolower((unsigned char)ch);
    if (low == "true" || low == "false") {
        def.return_value_type = HookReturnValueType::Bool;
        def.return_literal = low == "true" ? "true" : "false";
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

static void ApplyReturnDefToRuntimeSlot(const HookDefinition& def, HookSlotRuntime& slot) {
    slot.return_value_type = def.return_value_type;
    slot.return_bool = false;
    slot.return_int32 = 0;
    slot.return_float = 0.0f;
    slot.return_text.clear();
    switch (def.return_value_type) {
    case HookReturnValueType::Text:
        slot.return_text = def.return_literal;
        break;
    case HookReturnValueType::Float:
        slot.return_float = strtof(def.return_literal.c_str(), nullptr);
        break;
    case HookReturnValueType::Int32:
        slot.return_int32 = (int32_t)strtol(def.return_literal.c_str(), nullptr, 0);
        break;
    case HookReturnValueType::Bool:
    default: {
        std::string t = def.return_literal;
        for (char& ch : t) ch = (char)std::tolower((unsigned char)ch);
        slot.return_bool = (t == "1" || t == "true" || t == "yes");
        break;
    }
    }
}

static void WriteConsoleUtf8(WORD color, const char* utf8) {
    if (!utf8) return;
    if (g_console && g_console != INVALID_HANDLE_VALUE) {
        SetConsoleTextAttribute(g_console, color);
        int n = MultiByteToWideChar(CP_UTF8, 0, utf8, -1, nullptr, 0);
        if (n > 0) {
            std::vector<wchar_t> buf((size_t)n);
            MultiByteToWideChar(CP_UTF8, 0, utf8, -1, buf.data(), n);
            DWORD written = 0;
            WriteConsoleW(g_console, buf.data(), (DWORD)(n - 1), &written, nullptr);
        }
        DWORD w2 = 0;
        WriteConsoleW(g_console, L"\n", 1, &w2, nullptr);
        SetConsoleTextAttribute(g_console, g_colorInfo);
        return;
    }
    LizardLogf(color, "%s\n", utf8);
}

void LizardInProcessConsole_PrintBannerLogoToConsole() {
    WriteConsoleUtf8(g_colorOffset, GetLizardBannerLogoUtf8());
}

static void ClearConsoleScreen() {
    if (!g_console) return;
    CONSOLE_SCREEN_BUFFER_INFO csbi{};
    if (!GetConsoleScreenBufferInfo(g_console, &csbi)) return;
    DWORD cellCount = (DWORD)csbi.dwSize.X * (DWORD)csbi.dwSize.Y;
    DWORD written = 0;
    COORD home = { 0, 0 };
    FillConsoleOutputCharacterA(g_console, ' ', cellCount, home, &written);
    FillConsoleOutputAttribute(g_console, csbi.wAttributes, cellCount, home, &written);
    SetConsoleCursorPosition(g_console, home);
}

static void GetConsoleSize(short& rows, short& cols) {
    CONSOLE_SCREEN_BUFFER_INFO csbi{};
    if (g_console && GetConsoleScreenBufferInfo(g_console, &csbi)) {
        cols = csbi.dwSize.X;
        rows = csbi.dwSize.Y;
    } else {
        cols = 80;
        rows = 25;
    }
}

static void PrintTabBar(MainTab current) {
    const char* t1 = (current == MainTab::Cheats) ? "[1] Cheats *" : "[1] Cheats";
    const char* t2 = (current == MainTab::Logs) ? "[2] Logs *" : "[2] Logs";
    const char* t3 = (current == MainTab::Explorer) ? "[3] Explorer *" : "[3] Explorer";
    LizardLogf(g_colorOk, "%s  %s  %s\n\n", t1, t2, t3);
}

static void DrawCheatsPanel(GameRuntimeMode runtimeMode, const std::vector<HookDefinition>& defs, size_t itemCount, int selected) {
    ClearConsoleScreen();
    LizardInProcessConsole_PrintBannerLogoToConsole();
    LizardLogf(g_colorOk, "LizardW2Hack by PotJoke\n");
    PrintTabBar(MainTab::Cheats);
    LizardLogf(g_colorInfo, "Cheats: Up/Down, Enter toggle runtime, R reload config, E edit selected, Esc exit. Keys 1-3 switch tabs.\n");
    if (runtimeMode == GameRuntimeMode::Mono) {
        LizardLogf(g_colorInfo, "Mono mode: bool methods are hookable (supported arg shapes: total native args 0..5).\n");
    }
    LizardLogf(g_colorInfo, "\n");
    if (itemCount == 0) {
        LizardLogf(g_colorWarn, "No hooks loaded (check LizardHooks.txt).\n");
        return;
    }
    for (size_t i = 0; i < itemCount; ++i) {
        const HookSlotRuntime& s = g_hook_slots[(int)i];
        const char* mark = ((int)i == selected) ? "*" : " ";
        const char* state = s.enabled ? "ON " : "OFF";
        WORD stateColor = s.enabled ? g_colorOk : g_colorError;
        LizardLogf(g_colorInfo, "%s [%02d] ", mark, (int)i + 1);
        LizardLogf(stateColor, "%s ", state);
        LizardLogf(g_colorInfo, "- %s\n", s.display_name.c_str());
    }
}

static void DrawCheatsEditPanel(const HookDefinition& def, int selectedField, const std::string& status) {
    ClearConsoleScreen();
    LizardInProcessConsole_PrintBannerLogoToConsole();
    LizardLogf(g_colorOk, "LizardW2Hack by PotJoke\n");
    PrintTabBar(MainTab::Cheats);
    LizardLogf(g_colorWarn, "Config Editor: Up/Down select field, Enter edit/toggle, S save, Esc cancel.\n\n");
    if (!status.empty()) LizardLogf(g_colorOk, "%s\n\n", status.c_str());

    auto printField = [&](int idx, const char* label, const std::string& value) {
        LizardLogf(idx == selectedField ? g_colorOffset : g_colorInfo, "%s %-16s: %s\n",
            idx == selectedField ? ">" : " ", label, value.c_str());
    };

    if (def.kind == HookTargetKind::Field) {
        const char* typeText = "int32";
        if (def.field_value_type == FieldValueType::Bool) typeText = "bool";
        else if (def.field_value_type == FieldValueType::Float) typeText = "float";
        else if (def.field_value_type == FieldValueType::Double) typeText = "double";
        const char* updateText = def.field_update_policy == FieldUpdatePolicy::Once ? "once" : "always";
        char ptrBuf[32];
        if (def.field_instance_ptr != 0) snprintf(ptrBuf, sizeof(ptrBuf), "%p", (void*)def.field_instance_ptr);
        else strcpy_s(ptrBuf, sizeof(ptrBuf), "(auto)");

        printField(0, "display_name", def.display_name);
        printField(1, "enabled_on_start", def.enabled_on_start ? "true" : "false");
        printField(2, "field_type", typeText);
        printField(3, "value", def.field_value.empty() ? "0" : def.field_value);
        printField(4, "update", updateText);
        printField(5, "interval_ms", std::to_string(def.field_interval_ms));
        printField(6, "instance_ptr", ptrBuf);
    } else {
        printField(0, "display_name", def.display_name);
        printField(1, "enabled_on_start", def.enabled_on_start ? "true" : "false");
        printField(2, "return", ReturnLiteralForEditor(def));
        printField(3, "param_count", std::to_string(def.param_count));
        printField(4, "log_line", def.log_line.empty() ? "(empty)" : def.log_line);
    }
}

static bool ReadAsciiLineInline(const std::string& title, std::string& inOut) {
    std::string value = inOut;
    for (;;) {
        ClearConsoleScreen();
        LizardInProcessConsole_PrintBannerLogoToConsole();
        LizardLogf(g_colorOk, "LizardW2Hack by PotJoke\n");
        PrintTabBar(MainTab::Cheats);
        LizardLogf(g_colorInfo, "%s\n", title.c_str());
        LizardLogf(g_colorWarn, "Enter apply, Esc cancel, Backspace delete.\n\n");
        LizardLogf(g_colorOffset, "> %s", value.c_str());

        int ch = _getch();
        if (ch == 27) return false;
        if (ch == 13) {
            inOut = value;
            return true;
        }
        if (ch == 8) {
            if (!value.empty()) value.pop_back();
            continue;
        }
        if (ch >= 32 && ch < 127) value += (char)ch;
    }
}

static void DrawLogsPanel(int scroll) {
    ClearConsoleScreen();
    LizardLogf(g_colorOk, "LizardW2Hack by PotJoke\n");
    PrintTabBar(MainTab::Logs);
    LizardLogf(g_colorInfo, "Logs: PgUp/PgDn scroll, 1-3 tabs, Esc exit.\n\n");

    std::vector<std::string> lines;
    LizardGetLogSnapshot(lines);
    short rows = 25, cols = 80;
    GetConsoleSize(rows, cols);
    (void)cols;
    int visible = (int)rows - 10;
    if (visible < 5) visible = 5;
    int maxScroll = (int)lines.size() > visible ? (int)lines.size() - visible : 0;
    if (scroll > maxScroll) scroll = maxScroll;
    if (scroll < 0) scroll = 0;

    size_t end = lines.empty() ? 0 : (size_t)std::min<int>((int)lines.size(), scroll + visible);
    LizardLogf(g_colorOffset, "--- %zu lines, view %d-%d ---\n", lines.size(), scroll + 1, (int)end);
    for (int i = scroll; i < (int)lines.size() && i < scroll + visible; ++i) {
        LizardLogf(g_colorInfo, "%s\n", lines[(size_t)i].c_str());
    }
}

static std::string ExplorerEllipsizeAscii(const std::string& s, size_t maxChars) {
    if (s.size() <= maxChars) return s;
    if (maxChars <= 3) return s.substr(0, maxChars);
    return s.substr(0, maxChars - 3) + "...";
}

static std::string ExplorerQualifiedToHookFullName(const std::string& qualifiedMethod) {
    std::string out = qualifiedMethod;
    size_t p = out.rfind("::");
    if (p != std::string::npos) out.replace(p, 2, "$$");
    return out;
}

static int ExplorerParamCountFromParamList(const std::string& paramList) {
    size_t l = paramList.find('(');
    size_t r = paramList.rfind(')');
    if (l == std::string::npos || r == std::string::npos || r <= l + 1) return 0;
    std::string inside = paramList.substr(l + 1, r - l - 1);
    while (!inside.empty() && (inside.front() == ' ' || inside.front() == '\t')) inside.erase(inside.begin());
    while (!inside.empty() && (inside.back() == ' ' || inside.back() == '\t')) inside.pop_back();
    if (inside.empty() || inside == "void") return 0;
    int n = 1;
    for (char c : inside)
        if (c == ',') n++;
    return n;
}

static void DrawExplorerPanel(
    GameRuntimeMode runtimeMode,
    const std::string& query,
    const std::vector<ExplorerMethodHit>& results,
    int selectedResult,
    const std::unordered_set<std::string>& configuredMethods,
    const std::string& status,
    const char* memberFilterLabel,
    size_t bankTotal,
    int pageIdx,
    int pageSize
) {
    ClearConsoleScreen();
    LizardLogf(g_colorOk, "LizardW2Hack by PotJoke\n");
    PrintTabBar(MainTab::Explorer);
    LizardLogf(g_colorInfo,
        "Explorer: Up/Down select. '+' add / '-' remove. F filter(all/function/field). Enter search; empty Enter browse. [ / ] page.\n");
    LizardLogf(g_colorWarn, "Note: keys 1-3 switch tabs (avoid leading digits in query).\n");
    if (runtimeMode == GameRuntimeMode::Mono) {
        LizardLogf(g_colorInfo, "Mono runtime: in-memory loaded assemblies (functions + fields).\n\n");
    } else {
        LizardLogf(g_colorInfo, "If search says path empty, wait until GameAssembly is loaded (e.g. main menu) and try again.\n\n");
    }
    LizardLogf(g_colorOffset, "Query: %s\n", query.c_str());
    LizardLogf(g_colorOffset, "Filter: %s\n", memberFilterLabel ? memberFilterLabel : "all");
    if (!status.empty()) LizardLogf(g_colorOk, "%s\n", status.c_str());
    if (bankTotal > (size_t)pageSize && pageSize > 0) {
        int totalPages = (int)((bankTotal + (size_t)pageSize - 1) / (size_t)pageSize);
        LizardLogf(g_colorOffset, "Page %d / %d — %zu hit(s) in memory (this screen: up to %d).\n", pageIdx + 1, totalPages, bankTotal, pageSize);
    }

    int selected = selectedResult;
    if (selected < 0) selected = 0;
    if (!results.empty() && selected >= (int)results.size()) selected = (int)results.size() - 1;

    LizardLogf(g_colorOffset, "--- %zu row(s) on this page ---\n", results.size());

    const WORD colorRet = FOREGROUND_GREEN | FOREGROUND_INTENSITY;
    const WORD colorName = FOREGROUND_RED | FOREGROUND_GREEN | FOREGROUND_BLUE | FOREGROUND_INTENSITY;
    const WORD colorParams = FOREGROUND_RED | FOREGROUND_GREEN | FOREGROUND_INTENSITY;
    const WORD colorSelected = FOREGROUND_GREEN | FOREGROUND_BLUE | FOREGROUND_INTENSITY;
    const WORD colorConfigured = FOREGROUND_GREEN | FOREGROUND_INTENSITY;
    const WORD colorMissing = FOREGROUND_RED | FOREGROUND_INTENSITY;
    const WORD colorKindFunction = FOREGROUND_GREEN | FOREGROUND_INTENSITY;
    const WORD colorKindField = FOREGROUND_RED | FOREGROUND_GREEN | FOREGROUND_INTENSITY;

    for (int i = 0; i < (int)results.size(); ++i) {
        const ExplorerMethodHit& h = results[(size_t)i];
        const bool isSelected = (i == selected);
        const bool isConfigured = configuredMethods.find(ExplorerQualifiedToHookFullName(h.qualifiedMethod)) != configuredMethods.end();
        const bool isField = _stricmp(h.memberKind.c_str(), "field") == 0;
        std::string retCol = ExplorerEllipsizeAscii(h.returnType, 28);
        std::string nameCol = ExplorerEllipsizeAscii(h.qualifiedMethod, 72);
        LizardLogf(isSelected ? colorSelected : g_colorInfo, "%s ", isSelected ? ">" : " ");
        LizardLogf(isField ? colorKindField : colorKindFunction, "%s ", isField ? "[FIELD]" : "[FUNC]");
        LizardLogf(colorRet, "%s  ", retCol.c_str());
        LizardLogf(isConfigured ? colorConfigured : colorName, "%s\n", nameCol.c_str());
        LizardLogf(g_colorInfo, "  ");
        LizardLogf(colorParams, "%s", h.paramList.c_str());
        if (h.paramList.empty()) {
            LizardLogf(colorParams, "%s", isField ? "(field)" : "(no params)");
        }
        if (!h.rvaText.empty()) {
            LizardLogf(g_colorInfo, "  ");
            LizardLogf(g_colorOffset, "%s", h.rvaText.c_str());
        }
        LizardLogf(g_colorInfo, "  ");
        LizardLogf(isConfigured ? colorConfigured : colorMissing, "%s", isConfigured ? "[IN CONFIG]" : "[NOT IN CONFIG]");
        LizardLogf(g_colorInfo, "\n");
    }
}

bool CreateHookWithResolvedOffset(const char* hookName, uintptr_t offset, LPVOID detour, LPVOID* original) {
    if (offset == 0) {
        LizardSessionLogf(g_colorWarn, "[Hook] Skip %s: resolved address is 0x0\n", hookName);
        return false;
    }

    uintptr_t targetAddr = offset;
    if (g_hookedTargets.find(targetAddr) != g_hookedTargets.end()) {
        LizardSessionLogf(g_colorWarn, "[Hook] Skip %s: duplicate target 0x%p already hooked\n", hookName, (void*)targetAddr);
        return false;
    }

    LPVOID target = reinterpret_cast<LPVOID>(targetAddr);
    MH_STATUS status = MH_CreateHook(target, detour, original);
    if (status != MH_OK) {
        LizardSessionLogf(g_colorError, "[Hook] Failed %s: address=0x%p, MH_STATUS=%d\n", hookName, (void*)targetAddr, (int)status);
        return false;
    }

    g_hookedTargets.insert(targetAddr);
    LizardSessionLogf(g_colorOk, "[Hook] Ready %s: address=0x%p\n", hookName, (void*)targetAddr);
    return true;
}

bool(__fastcall* getStoryModeEnabled_o)(DWORD*, DWORD*);
bool __stdcall getStoryModeEnabled(DWORD* __this, DWORD* method) {
    printf("getStoryModeEnabled called\n");
    return false;
}

bool(__fastcall* StoryModeEnabled_o)(DWORD*);
bool __stdcall StoryModeEnabled(DWORD* method) {
    return false;
}

bool(__fastcall* CheckOneOfScenariosUnlocked_o)(DWORD*, DWORD*, DWORD*);
bool(__fastcall* CheckSetOfScenariosUnlocked_o)(DWORD*, DWORD*, DWORD*);
bool __stdcall CheckScenariosUnlocked(DWORD* __this, DWORD* scenes, DWORD* method) {
    printf("CheckScenariosUnlocked called\n");
    return true;
}

bool(__fastcall* isSceneOpened_o)(DWORD*, DWORD*, DWORD*, DWORD*);
bool __stdcall isSceneOpened(DWORD* __this, DWORD* novelId, DWORD* scenario, DWORD* method) {
    printf("isSceneOpened called\n");
    return true;
}

bool(__fastcall* isLevelCleared_o)(DWORD*, DWORD*);
bool __stdcall isLevelCleared(DWORD* __this, DWORD* method) {
    printf("isLevelCompleted called\n");
    return true;
}

bool(__fastcall* isEnoughMoney_o)(DWORD*, DWORD*, DWORD*, DWORD*, DWORD*);
bool __stdcall isEnoughMoney(DWORD* __this, DWORD* price, DWORD* showAlert, DWORD* callback, DWORD* method) {
    printf("isEnoughMoney called\n");
    return true;
bool(__fastcall* isEnoughMoney_o)(DWORD*, DWORD*, DWORD*, DWORD*, DWORD*);
bool __stdcall isEnoughMoney(DWORD* __this, DWORD* price, DWORD* showAlert, DWORD* callback, DWORD* method) {
    printf("isEnoughMoney called\n");
    return true;
}

static DWORD WINAPI ThreadMain(LPVOID /*param*/) {
    g_quietLaunch = ReadQuietLaunchFromEnv();
    Init();
    PrintBanner();
    LizardSessionLogf(g_colorInfo, "Ready to serve master!\n");
    if (!g_quietLaunch)
        LizardSessionLogf(g_colorWarn, "Please do NOT close console\n");
    for (int i = 0; i < 120 && g_runtimeMode == GameRuntimeMode::Unknown; ++i) {
        g_runtimeMode = DetectGameRuntimeMode();
        if (g_runtimeMode != GameRuntimeMode::Unknown) break;
        Sleep(250);
    }
    LizardSessionLogf(g_colorInfo, "[Runtime] detected mode: %s\n", RuntimeModeToString(g_runtimeMode));
    if (g_runtimeMode == GameRuntimeMode::Il2Cpp) {
        ResolvePathsRelativeToGameAssembly();
        LizardSessionLogf(g_colorInfo, "[Resolver] global-metadata path: %s\n", g_globalMetadataPath.c_str());
        LizardSessionLogf(g_colorInfo, "[Resolver] GameAssembly path: %s\n", g_gameAssemblyPath.c_str());
        LizardSessionLogf(g_colorInfo, "[Resolver] methodPointers RVA cache/current: 0x%p\n", (void*)g_methodPointersRva);

        HMODULE gaWait = GetModuleHandleA("GameAssembly.dll");
        if (gaWait) {
            LizardSessionLogf(g_colorInfo, "[Il2Cpp] Waiting for il2cpp_domain_get() (up to 60s) for runtime resolver fallback...\n");
            if (WaitForIl2CppDomainReady(gaWait, 60000))
                LizardSessionLogf(g_colorOk, "[Il2Cpp] Domain ready.\n");
            else
                LizardSessionLogf(g_colorWarn, "[Il2Cpp] Domain still null — runtime API fallback may fail until the game finishes IL2CPP init. Retry hooks with R later.\n");
        }
    } else if (g_runtimeMode == GameRuntimeMode::Mono) {
        HMODULE monoMod = GetMonoModuleHandle();
        LizardSessionLogf(g_colorInfo, "[MonoResolver] module: 0x%p\n", monoMod);
    } else {
        LizardSessionLogf(g_colorWarn, "[Runtime] failed to detect runtime. Hooks will not be resolved.\n");
    }

    std::vector<HookDefinition> defs;
    std::wstring cfgPath;
    for (int i = 0; i < kMaxHookSlots; ++i) g_hook_originals[i] = nullptr;
    auto rehookFromCurrentDefs = [&]() -> int {
        MH_DisableHook(MH_ALL_HOOKS);
        std::vector<uintptr_t> targets(g_hookedTargets.begin(), g_hookedTargets.end());
        for (uintptr_t targetAddr : targets) {
            MH_RemoveHook(reinterpret_cast<LPVOID>(targetAddr));
        }
        g_hookedTargets.clear();
        for (int i = 0; i < kMaxHookSlots; ++i) g_hook_originals[i] = nullptr;

        int unresolved = 0;
        for (size_t i = 0; i < defs.size() && i < (size_t)kMaxHookSlots; ++i) {
            const HookDefinition& d = defs[i];
            uintptr_t methodAddr = 0;
            void* det = nullptr;

            if (g_runtimeMode == GameRuntimeMode::Mono) {
                MonoResolvedMethodInfo mi = ResolveMonoMethodForHook(
                    d.namespaze.c_str(), d.class_name.c_str(), d.method_name.c_str(), d.param_count);
                if (!mi.found || mi.address == 0) {
                    LizardSessionLogf(g_colorError, "[MonoHook] %s -> not found\n", d.full_name.c_str());
                    unresolved++;
                    continue;
                }
                if (!mi.returnsBool) {
                    LizardSessionLogf(g_colorWarn, "[MonoHook] %s skipped: return type is not bool.\n", d.full_name.c_str());
                    unresolved++;
                    continue;
                }
                int totalArgs = (mi.isStatic ? 0 : 1) + mi.managedParamCount;
                det = GetMonoDetourForTotalArgs(totalArgs, (int)i);
                if (!det) {
                    LizardSessionLogf(g_colorWarn, "[MonoHook] %s skipped: unsupported arg shape (total native args=%d).\n", d.full_name.c_str(), totalArgs);
                    unresolved++;
                    continue;
                }
                methodAddr = mi.address;
                LizardSessionLogf(g_colorOffset, "[MonoHook] %s -> addr=0x%p static=%s managedParams=%d totalArgs=%d\n",
                    d.full_name.c_str(), (void*)methodAddr, mi.isStatic ? "true" : "false", mi.managedParamCount, totalArgs);
            } else {
                methodAddr = ResolveMethodAddressByRuntime(
                    g_runtimeMode,
                    d.namespaze.c_str(), d.class_name.c_str(), d.method_name.c_str(), d.param_count);
                LizardSessionLogf(methodAddr == 0 ? g_colorError : g_colorOffset, "[Resolver] %s -> 0x%p\n", d.full_name.c_str(), (void*)methodAddr);
                det = GetDetourForSignature(d.signature, (int)i);
                if (methodAddr == 0 || det == nullptr) {
                    unresolved++;
                    continue;
                }
            }

            if (!CreateHookWithResolvedOffset(d.full_name.c_str(), methodAddr, det, &g_hook_originals[(int)i])) {
                unresolved++;
            }
        }

        MH_EnableHook(MH_ALL_HOOKS);
        return unresolved;
    };

    if (!LoadGameHookDefinitions(defs, cfgPath)) {
        LizardSessionLogf(g_colorWarn, "[Hooks] Cannot read config: %ls\n", cfgPath.c_str());
    } else {
        LizardSessionLogf(g_colorInfo, "[Hooks] Config: %ls (%zu hook(s))\n", cfgPath.c_str(), defs.size());
        for (size_t i = 0; i < defs.size() && i < (size_t)kMaxHookSlots; ++i) {
            const HookDefinition& d = defs[i];
            g_hook_slots[(int)i].display_name = d.display_name;
            g_hook_slots[(int)i].full_name = d.full_name;
            g_hook_slots[(int)i].enabled = d.enabled_on_start;
            g_hook_slots[(int)i].log_line = d.log_line;
            g_hook_slots[(int)i].return_bool = d.return_bool;
        }
        int unresolved = rehookFromCurrentDefs();
        // Auto-start fix: many games load GameAssembly/metadata slightly later.
        for (int attempt = 0; unresolved > 0 && attempt < 40; ++attempt) {
            Sleep(500);
            unresolved = rehookFromCurrentDefs();
        }
        if (unresolved > 0) {
            LizardSessionLogf(g_colorWarn, "[Hooks] Startup finished with %d unresolved hook(s). Press R later to retry.\n", unresolved);
        }
    }
    size_t menuCount = (defs.size() < (size_t)kMaxHookSlots) ? defs.size() : (size_t)kMaxHookSlots;

    if (g_quietLaunch) {
        LizardSessionLogf(g_colorInfo,
            "[Quiet] Console UI skipped (set by LIZARD_QUIET_LAUNCH). Hooks active — see LizardSession.log.\n");
        return 0;
    }

    Sleep(2000);
    LizardSetSessionConsoleEchoEnabled(false);

    MainTab tab = MainTab::Cheats;
    int selected = 0;
    int logScroll = 0;
    bool cheatsEditMode = false;
    int cheatsEditField = 0;
    int cheatsEditIndex = -1;
    HookDefinition cheatsEditBuffer;
    HookDefinition cheatsEditOriginal;
    std::string cheatsEditStatus;
    std::string explorerQuery;
    std::vector<ExplorerMethodHit> explorerResults;
    std::vector<ExplorerMethodHit> explorerHitBankRaw;
    std::vector<ExplorerMethodHit> explorerHitBank;
    constexpr int kExplorerPageSize = 5;
    constexpr int kExplorerBrowseBankCap = 200;
    int explorerPage = 0;
    int explorerSelected = 0;
    std::string explorerStatus;
    std::unordered_set<std::string> configuredMethods;
    for (const HookDefinition& d : defs) configuredMethods.insert(d.full_name);
    enum class ExplorerMemberFilter { All = 0, Functions = 1, Fields = 2 };
    ExplorerMemberFilter explorerFilter = ExplorerMemberFilter::All;

    size_t menuCount = (defs.size() < (size_t)kMaxHookSlots) ? defs.size() : (size_t)kMaxHookSlots;

    auto explorerSyncPageWindow = [&]() {
        explorerResults.clear();
        const int start = explorerPage * kExplorerPageSize;
        for (int i = 0; i < kExplorerPageSize && start + i < (int)explorerHitBank.size(); ++i)
            explorerResults.push_back(explorerHitBank[(size_t)(start + i)]);
        if (explorerSelected >= (int)explorerResults.size())
            explorerSelected = explorerResults.empty() ? 0 : (int)explorerResults.size() - 1;
        if (explorerSelected < 0) explorerSelected = 0;
    };

    auto explorerFilterLabel = [&]() -> const char* {
        switch (explorerFilter) {
        case ExplorerMemberFilter::Functions: return "function";
        case ExplorerMemberFilter::Fields: return "field";
        default: return "all";
        }
    };

    auto explorerApplyFilter = [&]() {
        std::vector<ExplorerMethodHit> filtered;
        filtered.reserve(explorerHitBankRaw.size());
        for (const ExplorerMethodHit& h : explorerHitBankRaw) {
            bool isField = _stricmp(h.memberKind.c_str(), "field") == 0;
            if (explorerFilter == ExplorerMemberFilter::Functions && isField) continue;
            if (explorerFilter == ExplorerMemberFilter::Fields && !isField) continue;
            filtered.push_back(h);
        }
        explorerHitBank.swap(filtered);
        explorerPage = 0;
        explorerSelected = 0;
        explorerSyncPageWindow();
    };

    auto explorerEnsureBrowseBank = [&]() {
        if (!explorerHitBankRaw.empty())
            return;
        std::string err;
        if (RunMetadataMethodSearch("", kExplorerBrowseBankCap, explorerHitBankRaw, &err)) {
            explorerApplyFilter();
            explorerPage = 0;
            explorerSyncPageWindow();
            explorerSelected = 0;
            explorerStatus = explorerHitBank.empty()
                ? "Browse: no methods returned."
                : "Browse: first methods loaded. [ / ] change page (5 per page). Empty Enter refreshes browse.";
        } else {
            explorerStatus = err.empty() ? "Browse failed." : err;
            explorerHitBankRaw.clear();
            explorerHitBank.clear();
            explorerResults.clear();
            explorerSelected = 0;
        }
    };

    auto reloadConfigFromFile = [&]() -> bool {
        std::unordered_map<std::string, bool> runtimeEnabledByName;
        runtimeEnabledByName.reserve((size_t)kMaxHookSlots);
        for (int i = 0; i < kMaxHookSlots; ++i) {
            if (!g_hook_slots[i].full_name.empty()) {
                runtimeEnabledByName[g_hook_slots[i].full_name] = g_hook_slots[i].enabled;
            }
        }

        std::vector<HookDefinition> reloaded;
        std::wstring reloadedPath;
        if (!LoadGameHookDefinitions(reloaded, reloadedPath)) {
            LizardSessionLogf(g_colorError, "[Hooks] Reload failed: %ls\n", reloadedPath.c_str());
            return false;
        }
        defs = std::move(reloaded);
        cfgPath = std::move(reloadedPath);
        configuredMethods.clear();
        for (const HookDefinition& d : defs) configuredMethods.insert(d.full_name);
        for (int i = 0; i < kMaxHookSlots; ++i) {
            if (i < (int)defs.size()) {
                g_hook_slots[i].display_name = defs[(size_t)i].display_name;
                g_hook_slots[i].full_name = defs[(size_t)i].full_name;
                auto itRuntimeState = runtimeEnabledByName.find(defs[(size_t)i].full_name);
                g_hook_slots[i].enabled = (itRuntimeState != runtimeEnabledByName.end())
                    ? itRuntimeState->second
                    : defs[(size_t)i].enabled_on_start;
                g_hook_slots[i].log_line = defs[(size_t)i].log_line;
                ApplyReturnDefToRuntimeSlot(defs[(size_t)i], g_hook_slots[i]);
            } else {
                g_hook_slots[i].display_name.clear();
                g_hook_slots[i].full_name.clear();
                g_hook_slots[i].enabled = false;
                g_hook_slots[i].log_line.clear();
                g_hook_slots[i].return_value_type = HookReturnValueType::Bool;
                g_hook_slots[i].return_bool = false;
                g_hook_slots[i].return_int32 = 0;
                g_hook_slots[i].return_float = 0.0f;
                g_hook_slots[i].return_text.clear();
            }
        }
        menuCount = (defs.size() < (size_t)kMaxHookSlots) ? defs.size() : (size_t)kMaxHookSlots;
        if (selected >= (int)menuCount) selected = menuCount > 0 ? (int)menuCount - 1 : 0;
        rehookFromCurrentDefs();
        LizardSessionLogf(g_colorOk, "[Hooks] Reloaded config: %ls (%zu hook(s))\n", cfgPath.c_str(), defs.size());
        return true;
    };

    auto redraw = [&]() {
        LizardSetSessionConsoleEchoEnabled(tab == MainTab::Logs);
        switch (tab) {
        case MainTab::Cheats:
            if (cheatsEditMode) DrawCheatsEditPanel(cheatsEditBuffer, cheatsEditField, cheatsEditStatus);
            else DrawCheatsPanel(runtimeMode, defs, menuCount, selected);
            break;
        case MainTab::Logs:
            DrawLogsPanel(logScroll);
            break;
        case MainTab::Explorer:
            DrawExplorerPanel(
                runtimeMode,
                explorerQuery,
                explorerResults,
                explorerSelected,
                configuredMethods,
                explorerStatus,
                explorerFilterLabel(),
                explorerHitBank.size(),
                explorerPage,
                kExplorerPageSize);
            break;
        }
    };

    redraw();

    for (;;) {
        int ch = _getch();
        if (ch == '1') {
            tab = MainTab::Cheats;
            redraw();
            continue;
        }
        if (ch == '2') {
            tab = MainTab::Logs;
            redraw();
            continue;
        }
        if (ch == '3') {
            tab = MainTab::Explorer;
            explorerEnsureBrowseBank();
            redraw();
            continue;
        }

        if (tab == MainTab::Cheats) {
            if (cheatsEditMode) {
                const bool editIsField = cheatsEditBuffer.kind == HookTargetKind::Field;
                const int editFieldMax = editIsField ? 6 : 4;
                if (ch == 224 || ch == 0) {
                    int k = _getch();
                    if (k == 72) {
                        cheatsEditField--;
                        if (cheatsEditField < 0) cheatsEditField = editFieldMax;
                        redraw();
                    } else if (k == 80) {
                        cheatsEditField++;
                        if (cheatsEditField > editFieldMax) cheatsEditField = 0;
                        redraw();
                    }
                    continue;
                }
                if (ch == 13) {
                    if (editIsField) {
                        if (cheatsEditField == 0) {
                            std::string v = cheatsEditBuffer.display_name;
                            if (ReadAsciiLineInline("Edit display_name", v)) {
                                cheatsEditBuffer.display_name = v;
                                cheatsEditStatus = "display_name updated.";
                            }
                        } else if (cheatsEditField == 1) {
                            cheatsEditBuffer.enabled_on_start = !cheatsEditBuffer.enabled_on_start;
                            cheatsEditStatus = "enabled_on_start toggled.";
                        } else if (cheatsEditField == 2) {
                            if (cheatsEditBuffer.field_value_type == FieldValueType::Bool)
                                cheatsEditBuffer.field_value_type = FieldValueType::Int32;
                            else if (cheatsEditBuffer.field_value_type == FieldValueType::Int32)
                                cheatsEditBuffer.field_value_type = FieldValueType::Float;
                            else if (cheatsEditBuffer.field_value_type == FieldValueType::Float)
                                cheatsEditBuffer.field_value_type = FieldValueType::Double;
                            else
                                cheatsEditBuffer.field_value_type = FieldValueType::Bool;
                            cheatsEditStatus = "field_type switched.";
                        } else if (cheatsEditField == 3) {
                            std::string v = cheatsEditBuffer.field_value.empty() ? "0" : cheatsEditBuffer.field_value;
                            if (ReadAsciiLineInline("Edit field value", v)) {
                                cheatsEditBuffer.field_value = v.empty() ? "0" : v;
                                cheatsEditStatus = "value updated.";
                            }
                        } else if (cheatsEditField == 4) {
                            cheatsEditBuffer.field_update_policy =
                                cheatsEditBuffer.field_update_policy == FieldUpdatePolicy::Once
                                ? FieldUpdatePolicy::Always
                                : FieldUpdatePolicy::Once;
                            cheatsEditStatus = "update policy toggled.";
                        } else if (cheatsEditField == 5) {
                            std::string v = std::to_string(cheatsEditBuffer.field_interval_ms);
                            if (ReadAsciiLineInline("Edit interval_ms (10..60000)", v)) {
                                int iv = (int)strtol(v.c_str(), nullptr, 10);
                                if (iv < 10) iv = 10;
                                if (iv > 60000) iv = 60000;
                                cheatsEditBuffer.field_interval_ms = iv;
                                cheatsEditStatus = "interval_ms updated.";
                            }
                        } else if (cheatsEditField == 6) {
                            std::string v;
                            if (cheatsEditBuffer.field_instance_ptr != 0) {
                                char buf[32];
                                snprintf(buf, sizeof(buf), "0x%llX", (unsigned long long)cheatsEditBuffer.field_instance_ptr);
                                v = buf;
                            }
                            if (ReadAsciiLineInline("Edit instance_ptr (empty=auto, hex or dec)", v)) {
                                if (v.empty()) cheatsEditBuffer.field_instance_ptr = 0;
                                else cheatsEditBuffer.field_instance_ptr = (uintptr_t)strtoull(v.c_str(), nullptr, 0);
                                cheatsEditStatus = "instance_ptr updated.";
                            }
                        }
                    } else {
                        if (cheatsEditField == 0) {
                            std::string v = cheatsEditBuffer.display_name;
                            if (ReadAsciiLineInline("Edit display_name", v)) {
                                cheatsEditBuffer.display_name = v;
                                cheatsEditStatus = "display_name updated.";
                            }
                        } else if (cheatsEditField == 1) {
                            cheatsEditBuffer.enabled_on_start = !cheatsEditBuffer.enabled_on_start;
                            cheatsEditStatus = "enabled_on_start toggled.";
                        } else if (cheatsEditField == 2) {
                            std::string v = ReturnLiteralForEditor(cheatsEditBuffer);
                            if (ReadAsciiLineInline("Edit return (true/false/int/float/\"text\")", v)) {
                                ParseReturnLiteralFromEditor(v, cheatsEditBuffer);
                                cheatsEditStatus = "return updated.";
                            }
                        } else if (cheatsEditField == 3) {
                            cheatsEditBuffer.param_count++;
                            cheatsEditStatus = "param_count increased.";
                        } else if (cheatsEditField == 4) {
                            std::string v = cheatsEditBuffer.log_line;
                            if (ReadAsciiLineInline("Edit log_line", v)) {
                                cheatsEditBuffer.log_line = v;
                                cheatsEditStatus = "log_line updated.";
                            }
                        }
                    }
                    redraw();
                    continue;
                }
                if (ch == 's' || ch == 'S') {
                    if (cheatsEditIndex >= 0 && cheatsEditIndex < (int)defs.size()) {
                        defs[(size_t)cheatsEditIndex] = cheatsEditBuffer;
                        if (SaveGameHookDefinitions(defs, cfgPath)) {
                            if (reloadConfigFromFile()) {
                                cheatsEditMode = false;
                            } else {
                                cheatsEditStatus = "Saved, but auto-reload failed.";
                            }
                        } else {
                            defs[(size_t)cheatsEditIndex] = cheatsEditOriginal;
                            cheatsEditStatus = "Failed to write config file.";
                        }
                    } else {
                        cheatsEditMode = false;
                    }
                    redraw();
                    continue;
                }
                if (ch == '-') {
                    if (editIsField) {
                        if (cheatsEditField == 5 && cheatsEditBuffer.field_interval_ms > 10) {
                            int iv = cheatsEditBuffer.field_interval_ms - 10;
                            if (iv < 10) iv = 10;
                            cheatsEditBuffer.field_interval_ms = iv;
                            cheatsEditStatus = "interval_ms decreased.";
                            redraw();
                        }
                    } else {
                        if (cheatsEditField == 3 && cheatsEditBuffer.param_count > 0) {
                            cheatsEditBuffer.param_count--;
                            cheatsEditStatus = "param_count decreased.";
                            redraw();
                        }
                    }
                    continue;
                }
                if (ch == '+') {
                    if (editIsField && cheatsEditField == 5) {
                        int iv = cheatsEditBuffer.field_interval_ms + 10;
                        if (iv > 60000) iv = 60000;
                        cheatsEditBuffer.field_interval_ms = iv;
                        cheatsEditStatus = "interval_ms increased.";
                        redraw();
                    }
                    continue;
                }
                if (ch == 27) {
                    cheatsEditMode = false;
                    redraw();
                    continue;
                }
                continue;
            }
            if (ch == 27) break;
            if (ch == 13) {
                if (menuCount > 0) {
                    g_hook_slots[selected].enabled = !g_hook_slots[selected].enabled;
                    redraw();
                }
                continue;
            }
            if (ch == 'r' || ch == 'R') {
                reloadConfigFromFile();
                redraw();
                continue;
            }
            if (ch == 'e' || ch == 'E') {
                if (menuCount > 0 && selected >= 0 && selected < (int)menuCount) {
                    cheatsEditIndex = selected;
                    cheatsEditOriginal = defs[(size_t)selected];
                    cheatsEditBuffer = defs[(size_t)selected];
                    cheatsEditField = 0;
                    cheatsEditStatus = "Editing selected config entry.";
                    cheatsEditMode = true;
                    redraw();
                }
                continue;
            }
            if (ch == 224 || ch == 0) {
                int k = _getch();
                if (menuCount == 0) continue;
                if (k == 72) {
                    selected = (selected - 1 + (int)menuCount) % (int)menuCount;
                    redraw();
                } else if (k == 80) {
                    selected = (selected + 1) % (int)menuCount;
                    redraw();
                }
            }
            continue;
        }

        if (tab == MainTab::Logs) {
            if (ch == 27) break;
            if (ch == 224 || ch == 0) {
                int k = _getch();
                std::vector<std::string> lines;
                LizardGetLogSnapshot(lines);
                short rows = 25, cols = 80;
                GetConsoleSize(rows, cols);
                (void)cols;
                int visible = (int)rows - 10;
                if (visible < 5) visible = 5;
                int maxScroll = (int)lines.size() > visible ? (int)lines.size() - visible : 0;
                if (k == 73) {
                    logScroll -= visible;
                    if (logScroll < 0) logScroll = 0;
                    redraw();
                } else if (k == 81) {
                    logScroll += visible;
                    if (logScroll > maxScroll) logScroll = maxScroll;
                    redraw();
                }
            }
            continue;
        }

        if (tab == MainTab::Explorer) {
            if (ch == 27) break;
            if (ch == 224 || ch == 0) {
                int k = _getch();
                if (k == 72) {
                    if (!explorerResults.empty()) {
                        explorerSelected--;
                        if (explorerSelected < 0) explorerSelected = 0;
                    }
                    redraw();
                } else if (k == 80) {
                    if (!explorerResults.empty()) {
                        explorerSelected++;
                        if (explorerSelected >= (int)explorerResults.size()) explorerSelected = (int)explorerResults.size() - 1;
                    }
                    redraw();
                }
                continue;
            }
            if (ch == 8) {
                if (!explorerQuery.empty()) explorerQuery.pop_back();
                explorerStatus.clear();
                redraw();
                continue;
            }
            if (ch == 13) {
                explorerStatus = "Searching...";
                redraw();
                std::string searchErr;
                explorerHitBankRaw.clear();
                explorerHitBank.clear();
                explorerPage = 0;
                size_t qs = explorerQuery.find_first_not_of(" \t\r\n");
                const bool emptyQ = qs == std::string::npos;
                const int cap = emptyQ ? kExplorerBrowseBankCap : 4000;
                if (RunMetadataMethodSearch(emptyQ ? std::string() : explorerQuery, cap, explorerHitBankRaw, &searchErr)) {
                    explorerApplyFilter();
                    explorerSyncPageWindow();
                    explorerSelected = 0;
                    if (explorerHitBank.empty()) {
                        explorerStatus = emptyQ ? "Browse: no methods." : "No matches (see session log line [Explorer]).";
                    } else {
                        explorerStatus = emptyQ
                            ? ("Browse: " + std::to_string(explorerHitBank.size()) + " in memory; [ / ] pages (5 per page).")
                            : ("Done: " + std::to_string(explorerHitBank.size()) + " hit(s); [ / ] pages (5 per page).");
                    }
                } else {
                    explorerStatus = searchErr.empty() ? "Search failed." : searchErr;
                    explorerHitBankRaw.clear();
                    explorerHitBank.clear();
                    explorerResults.clear();
                    explorerSelected = 0;
                }
                redraw();
                continue;
            }
            if (ch == '[') {
                if (explorerPage > 0) {
                    explorerPage--;
                    explorerSyncPageWindow();
                    explorerSelected = 0;
                }
                redraw();
                continue;
            }
            if (ch == ']') {
                if (!explorerHitBank.empty()) {
                    const int maxPage = (int)((explorerHitBank.size() + (size_t)kExplorerPageSize - 1) / (size_t)kExplorerPageSize) - 1;
                    if (explorerPage < maxPage) {
                        explorerPage++;
                        explorerSyncPageWindow();
                        explorerSelected = 0;
                    }
                }
                redraw();
                continue;
            }
            if (ch == 'f' || ch == 'F') {
                if (explorerFilter == ExplorerMemberFilter::All) explorerFilter = ExplorerMemberFilter::Functions;
                else if (explorerFilter == ExplorerMemberFilter::Functions) explorerFilter = ExplorerMemberFilter::Fields;
                else explorerFilter = ExplorerMemberFilter::All;
                explorerApplyFilter();
                explorerStatus = std::string("Filter switched to: ") + explorerFilterLabel();
                redraw();
                continue;
            }
            if (ch == '+') {
                if (explorerResults.empty()) {
                    explorerStatus = "Nothing to add: result list is empty.";
                    redraw();
                    continue;
                }
                const ExplorerMethodHit& h = explorerResults[(size_t)explorerSelected];
                std::string fullName = ExplorerQualifiedToHookFullName(h.qualifiedMethod);
                if (configuredMethods.find(fullName) != configuredMethods.end()) {
                    explorerStatus = "Already in config.";
                    redraw();
                    continue;
                }
                HookDefinition d;
                d.full_name = fullName;
                d.display_name = fullName;
                SplitIl2CppFullName(d.full_name, d.namespaze, d.class_name, d.method_name);
                d.signature = InferSignatureFromParamList(h.paramList);
                d.param_count = ExplorerParamCountFromParamList(h.paramList);
                if (_stricmp(h.memberKind.c_str(), "field") == 0)
                    d.kind = HookTargetKind::Field;
                else
                    d.kind = h.isStatic ? HookTargetKind::Function : HookTargetKind::Method;
                d.enabled_on_start = true;
                d.return_value_type = HookReturnValueType::Bool;
                d.return_literal = "false";
                defs.push_back(d);
                configuredMethods.insert(fullName);
                if (SaveGameHookDefinitions(defs, cfgPath)) {
                    if (reloadConfigFromFile()) explorerStatus = (_stricmp(h.memberKind.c_str(), "field") == 0)
                        ? "Field added to config; runtime writer applies it (see Logs tab)."
                        : "Function added and auto-reloaded config.";
                    else explorerStatus = "Added, but auto-reload failed.";
                } else {
                    defs.pop_back();
                    configuredMethods.erase(fullName);
                    explorerStatus = "Failed to write config file.";
                }
                redraw();
                continue;
            }
            if (ch == '-') {
                if (explorerResults.empty()) {
                    explorerStatus = "Nothing to delete: result list is empty.";
                    redraw();
                    continue;
                }
                const ExplorerMethodHit& h = explorerResults[(size_t)explorerSelected];
                std::string fullName = ExplorerQualifiedToHookFullName(h.qualifiedMethod);
                auto it = std::find_if(defs.begin(), defs.end(), [&](const HookDefinition& d) {
                    return d.full_name == fullName;
                });
                if (it == defs.end()) {
                    explorerStatus = "Method is not in config.";
                    redraw();
                    continue;
                }
                HookDefinition backup = *it;
                defs.erase(it);
                configuredMethods.erase(fullName);
                if (SaveGameHookDefinitions(defs, cfgPath)) {
                    if (reloadConfigFromFile()) explorerStatus = "Removed and auto-reloaded config.";
                    else explorerStatus = "Removed, but auto-reload failed.";
                } else {
                    defs.push_back(std::move(backup));
                    configuredMethods.insert(fullName);
                    explorerStatus = "Failed to write config file.";
                }
                redraw();
                continue;
            }
            if (ch >= 32 && ch < 127) {
                explorerQuery += (char)ch;
                explorerStatus.clear();
                redraw();
            }
        }
    }
    LizardSetSessionConsoleEchoEnabled(true);
    return 0;
}
