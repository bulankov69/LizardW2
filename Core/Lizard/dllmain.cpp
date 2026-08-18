#include "pch.h"
#include "hook_config.h"

#include "../../CLI/lizard_inprocess_console.h"

#include <MinHook.h>
#include <cctype>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>

static GameRuntimeMode g_runtimeMode = GameRuntimeMode::Unknown;

/// MinHook patches IAT / trampolines early; some Mono+Doorstop builds crash if we init with zero hooks.
/// Initialized lazily on first (re)install that touches MinHook.
static bool s_minhookInitialized = false;

// Set by launcher via LIZARD_QUIET_LAUNCH=1 / true / yes (also works from Steam: cmd /c "set VAR=1 & %command%").
static bool g_quietLaunch;

static bool ReadTruthyEnv(const char* name) {
    char buf[16]{};
    DWORD n = GetEnvironmentVariableA(name, buf, (DWORD)sizeof(buf));
    if (n == 0 || n >= sizeof(buf))
        return false;
    for (char* p = buf; *p; ++p)
        *p = (char)std::tolower(static_cast<unsigned char>(*p));
    return std::strcmp(buf, "1") == 0 || std::strcmp(buf, "true") == 0 || std::strcmp(buf, "yes") == 0;
}

static bool EnsureMinHookInitialized() {
    if (s_minhookInitialized)
        return true;
    MH_STATUS mh = MH_Initialize();
    if (mh != MH_OK && mh != MH_ERROR_ALREADY_INITIALIZED) {
        LizardSessionLogf(g_colorError, "[Hook] MH_Initialize failed: %d\n", (int)mh);
        return false;
    }
    s_minhookInitialized = true;
    return true;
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

/// AllocConsole + freopen only (SEH: some Unity builds fault here instead of returning FALSE).
static DWORD AllocConsoleAndStdoutSeh() noexcept {
    __try {
        if (!AllocConsole())
            return GetLastError();
        FILE* f = nullptr;
        errno_t err = freopen_s(&f, "CONOUT$", "w", stdout);
        if (err != 0)
            return 0xA0000000u | (unsigned)(err & 0xFFFF);
        return 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return 0xE0000001u;
    }
}

static void ApplyConsoleCpFontAndHandle() {
    SetConsoleOutputCP(CP_UTF8);
    SetConsoleCP(CP_UTF8);
    g_console = GetStdHandle(STD_OUTPUT_HANDLE);
    if (g_console && g_console != INVALID_HANDLE_VALUE) {
        TrySetBrailleConsoleFont(g_console);
        SetConsoleTextAttribute(g_console, g_colorInfo);
    }
    HWND cw = GetConsoleWindow();
    if (cw) {
        ShowWindow(cw, SW_SHOW);
        BringWindowToTop(cw);
    }
}

/// When the process already has a console (launcher, `-logFile -`, Steam, debug), `AllocConsole` fails with
/// ERROR_ACCESS_DENIED — rebind stdout to the existing console instead.
static bool RebindStdoutToProcessConsole() {
    FILE* f = nullptr;
    errno_t err = freopen_s(&f, "CONOUT$", "w", stdout);
    if (err != 0) {
        LizardSessionLogf(g_colorError, "[Console] freopen_s(CONOUT$) failed, errno=%d\n", (int)err);
        return false;
    }
    ApplyConsoleCpFontAndHandle();
    return g_console != nullptr && g_console != INVALID_HANDLE_VALUE;
}

static bool CreateConsole() {
    if (GetConsoleWindow() != nullptr) {
        LizardSessionLogf(g_colorInfo, "[Console] Process already has a console — rebinding stdout only.\n");
        return RebindStdoutToProcessConsole();
    }

    DWORD seh = AllocConsoleAndStdoutSeh();
    if (seh != 0) {
        if (seh == ERROR_ACCESS_DENIED && RebindStdoutToProcessConsole()) {
            LizardSessionLogf(g_colorInfo,
                "[Console] AllocConsole returned ACCESS_DENIED — using existing process console.\n");
            return true;
        }
        LizardSessionLogf(g_colorError, "[Console] AllocConsole/freopen fault: 0x%08X\n", (unsigned)seh);
        return false;
    }

    ApplyConsoleCpFontAndHandle();
    return true;
}

static void PrintBanner() {
    if (g_quietLaunch) {
        LizardSessionLogf(g_colorOk, "=== LizardW2Hack === (quiet launch)\n");
        return;
    }
    LizardInProcessConsole_PrintBannerLogoToConsole();
    LizardLogf(g_colorOk, "=== LizardW2Hack ===\n");
    LizardLogf(g_colorInfo, "Author: PotJoke\n");
    LizardLogf(g_colorInfo, "Console ready.\n\n");
}

/// Optional sleep before AllocConsole (after runtime + hooks). `LIZARD_DEFER_CONSOLE_MS` milliseconds; unset = 0.
static DWORD ReadConsoleDeferMs() {
    char buf[32]{};
    DWORD n = GetEnvironmentVariableA("LIZARD_DEFER_CONSOLE_MS", buf, (DWORD)sizeof(buf));
    if (n == 0 || n >= sizeof(buf))
        return 0;
    unsigned long v = std::strtoul(buf, nullptr, 10);
    if (v > 0x7FFFFFFFu)
        return 0;
    return (DWORD)v;
}

/// Returns false if console UI cannot be used (caller should skip Run and rely on session log).
static bool EnsureUserConsole() {
    if (g_quietLaunch)
        return true;
    if (ReadTruthyEnv("LIZARD_SKIP_CONSOLE")) {
        LizardSessionLogf(g_colorInfo, "[Console] LIZARD_SKIP_CONSOLE set — no AllocConsole (session log only).\n");
        return false;
    }
    DWORD deferMs = ReadConsoleDeferMs();
    if (deferMs > 0) {
        LizardSessionLogf(g_colorInfo,
            "[Console] Deferring AllocConsole by %ums (LIZARD_DEFER_CONSOLE_MS).\n",
            (unsigned)deferMs);
        Sleep(deferMs);
    }
    LizardSessionLogf(g_colorInfo, "[Console] Calling AllocConsole / rebinding stdout...\n");
    if (!CreateConsole()) {
        LizardSessionLogf(g_colorWarn,
            "[Console] Failed — skipping in-process UI. Use LIZARD_QUIET_LAUNCH=1 or fix env; see LizardSession.log.\n");
        return false;
    }
    LizardSessionLogf(g_colorOk, "[Console] Attached.\n");
    return true;
}

static DWORD WINAPI ThreadMain(LPVOID /*param*/) {
    g_quietLaunch = ReadTruthyEnv("LIZARD_QUIET_LAUNCH");
    LizardSessionLogf(g_colorInfo, "Ready to serve master!\n");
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
        LizardSessionLogf(g_colorInfo,
            "[MonoResolver] Detours call mono_thread_attach per native thread (see hook_detours.cpp).\n");
    } else {
        LizardSessionLogf(g_colorWarn, "[Runtime] failed to detect runtime. Hooks will not be resolved.\n");
    }

    std::vector<HookDefinition> defs;
    std::wstring cfgPath;
    for (int i = 0; i < kMaxHookSlots; ++i) g_hook_originals[i] = nullptr;
    auto rehookFromCurrentDefs = [&]() -> int {
        if (defs.empty() && !s_minhookInitialized) {
            return 0;
        }
        if (!EnsureMinHookInitialized()) {
            LizardSessionLogf(g_colorError, "[Hook] MinHook unavailable — cannot (re)install hooks.\n");
            return defs.empty() ? 0 : (int)defs.size();
        }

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

    bool consoleUiReady = false;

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
        if (!defs.empty()) {
            int unresolved = rehookFromCurrentDefs();

            // Open console before the retry loop: unresolved hooks spin up to 40×500ms and used to block
            // EnsureUserConsole entirely — no window until the loop finished (often looks like "no console").
            if (!g_quietLaunch) {
                if (EnsureUserConsole()) {
                    PrintBanner();
                    LizardSessionLogf(g_colorWarn, "Please do NOT close the console while the game runs.\n");
                    consoleUiReady = true;
                } else {
                    LizardSessionLogf(g_colorInfo,
                        "[Console] In-process menu unavailable for now — hook retry loop continues; see LizardSession.log.\n");
                }
            }

            if (unresolved > 0) {
                LizardSessionLogf(g_colorInfo,
                    "[Hooks] %d unresolved hook(s) — retrying bind every 500ms (max 40 tries). Fix or remove bad entries in LizardHooks.txt.\n",
                    unresolved);
            }

            for (int attempt = 0; unresolved > 0 && attempt < 40; ++attempt) {
                Sleep(500);
                unresolved = rehookFromCurrentDefs();
            }
            if (unresolved > 0) {
                LizardSessionLogf(g_colorWarn, "[Hooks] Startup finished with %d unresolved hook(s). Press R later to retry.\n", unresolved);
            }
        } else {
            LizardSessionLogf(g_colorInfo, "[Hooks] Config has no entries — MinHook left idle until you add hooks or reload.\n");
        }
    }

    if (g_quietLaunch) {
        LizardSessionLogf(g_colorInfo,
            "[Quiet] Console UI skipped (set by LIZARD_QUIET_LAUNCH). Hooks active — see LizardSession.log.\n");
        return 0;
    }

    if (!consoleUiReady) {
        if (!EnsureUserConsole()) {
            LizardSessionLogf(g_colorInfo,
                "[Console] In-process menu skipped. Edit LizardHooks.txt and restart, or clear LIZARD_SKIP_CONSOLE.\n");
            return 0;
        }
        PrintBanner();
        LizardSessionLogf(g_colorWarn, "Please do NOT close the console while the game runs.\n");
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
