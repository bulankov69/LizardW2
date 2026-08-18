#include "pch.h"
#include "hook_config.h"

#include "../../CLI/lizard_inprocess_console.h"

#include <MinHook.h>
#include <algorithm>
#include <cctype>
#include <cstdio>
#include <cstring>
#include <string>
#include <vector>

static GameRuntimeMode g_runtimeMode = GameRuntimeMode::Unknown;

// Set by launcher via LIZARD_QUIET_LAUNCH=1 / true / yes (also works from Steam: cmd /c "set VAR=1 & %command%").
static bool g_quietLaunch;

static bool ReadQuietLaunchFromEnv() {
    char buf[16]{};
    DWORD n = GetEnvironmentVariableA("LIZARD_QUIET_LAUNCH", buf, (DWORD)sizeof(buf));
    if (n == 0 || n >= sizeof(buf))
        return false;
    for (char* p = buf; *p; ++p)
        *p = (char)std::tolower(static_cast<unsigned char>(*p));
    return std::strcmp(buf, "1") == 0 || std::strcmp(buf, "true") == 0 || std::strcmp(buf, "yes") == 0;
}

static void TrySetBrailleConsoleFont(HANDLE hOut) {
    if (!hOut || hOut == INVALID_HANDLE_VALUE) return;

    CONSOLE_FONT_INFOEX base{};
    base.cbSize = sizeof(base);
    if (!GetCurrentConsoleFontEx(hOut, FALSE, &base)) {
        base.dwFontSize.X = 0;
        base.dwFontSize.Y = 16;
        base.FontFamily = FF_DONTCARE;
        base.FontWeight = 400;
    }

    static const wchar_t* kFaces[] = {
        L"Cascadia Mono",
        L"Cascadia Code",
        L"Segoe UI Symbol",
        L"Segoe UI",
    };
    for (const wchar_t* face : kFaces) {
        CONSOLE_FONT_INFOEX cfi = base;
        if (wcscpy_s(cfi.FaceName, LF_FACESIZE, face) != 0) continue;
        if (SetCurrentConsoleFontEx(hOut, FALSE, &cfi)) return;
    }
}

static void CreateConsole() {
    AllocConsole();
    FILE* f;
    freopen_s(&f, "CONOUT$", "w", stdout);
    SetConsoleOutputCP(CP_UTF8);
    SetConsoleCP(CP_UTF8);
    g_console = GetStdHandle(STD_OUTPUT_HANDLE);
    if (g_console && g_console != INVALID_HANDLE_VALUE) {
        TrySetBrailleConsoleFont(g_console);
        SetConsoleTextAttribute(g_console, g_colorInfo);
    }
}

static void PrintBanner() {
    if (g_quietLaunch) {
        LizardSessionLogf(g_colorOk, "=== LizardW2Hack === (quiet launch)\n");
        return;
    }
    LizardInProcessConsole_PrintBannerLogoToConsole();
    LizardLogf(g_colorOk, "=== LizardW2Hack ===\n");
    LizardLogf(g_colorInfo, "Author: PotJoke\n");
    LizardLogf(g_colorWarn, "Starting in 5 seconds...\n\n");
}

static void Init() {
    MH_STATUS mh = MH_Initialize();
    if (!g_quietLaunch)
        CreateConsole();
    if (mh != MH_OK && mh != MH_ERROR_ALREADY_INITIALIZED) {
        LizardSessionLogf(g_colorError, "[Hook] MH_Initialize failed: %d\n", (int)mh);
    }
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
        LizardHooks_RehookPreamble();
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
        for (int attempt = 0; unresolved > 0 && attempt < 40; ++attempt) {
            Sleep(500);
            unresolved = rehookFromCurrentDefs();
        }
        if (unresolved > 0) {
            LizardSessionLogf(g_colorWarn, "[Hooks] Startup finished with %d unresolved hook(s). Press R later to retry.\n", unresolved);
        }
    }

    if (g_quietLaunch) {
        LizardSessionLogf(g_colorInfo,
            "[Quiet] Console UI skipped (set by LIZARD_QUIET_LAUNCH). Hooks active — see LizardSession.log.\n");
        return 0;
    }

    return LizardInProcessConsole_Run(g_runtimeMode, defs, cfgPath, rehookFromCurrentDefs);
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD ul_reason_for_call, LPVOID /*lpReserved*/) {
    switch (ul_reason_for_call) {
    case DLL_PROCESS_ATTACH:
        DisableThreadLibraryCalls(hModule);
        CreateThread(nullptr, 0, ThreadMain, nullptr, 0, nullptr);
        break;
    default:
        break;
    }
    return TRUE;
}
