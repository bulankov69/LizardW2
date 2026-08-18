#pragma once

#include "hook_config.h"
#include "runtime_resolver.h"

#include <functional>
#include <string>
#include <vector>

/// UTF-8 banner line (Braille art) to the Win32 console; uses current <c>g_console</c>.
void LizardInProcessConsole_PrintBannerLogoToConsole();

/// Interactive Win32 console UI inside the game process: tabs Cheats / Logs / Explorer.
/// Blocks until the user exits with Esc from the active tab. Returns 0.
int LizardInProcessConsole_Run(
    GameRuntimeMode runtimeMode,
    std::vector<HookDefinition>& defs,
    std::wstring& cfgPath,
    const std::function<int()>& rehookFromCurrentDefs);
