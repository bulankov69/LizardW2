#pragma once

#include <Windows.h>
#include <cstdint>

#include "il2cpp_resolver.h"
#include "mono_resolver.h"

enum class GameRuntimeMode {
    Unknown = 0,
    Il2Cpp,
    Mono,
};

static GameRuntimeMode DetectGameRuntimeMode() {
    if (GetModuleHandleA("GameAssembly.dll")) return GameRuntimeMode::Il2Cpp;
    if (GetMonoModuleHandle()) return GameRuntimeMode::Mono;
    return GameRuntimeMode::Unknown;
}

// File-based RVA resolution does not need Il2CPP init; runtime fallback (ResolveMethodOffsetFromRuntimeApi) does.
// Domain appears shortly after GameAssembly loads — poll so hooks resolve without relying only on disk/codegen heuristics.
static bool WaitForIl2CppDomainReady(HMODULE gameAssembly, DWORD timeoutMs) {
    if (!gameAssembly || timeoutMs == 0) return false;
    typedef void* (*il2cpp_domain_get_func)();
    auto domainGet = (il2cpp_domain_get_func)GetProcAddress(gameAssembly, "il2cpp_domain_get");
    if (!domainGet) return false;

    const DWORD stepMs = 25;
    DWORD waited = 0;
    while (waited < timeoutMs) {
        if (domainGet()) return true;
        Sleep(stepMs);
        waited += stepMs;
    }
    return domainGet() != nullptr;
}

static const char* RuntimeModeToString(GameRuntimeMode mode) {
    switch (mode) {
    case GameRuntimeMode::Il2Cpp: return "Il2CPP";
    case GameRuntimeMode::Mono: return "Mono";
    default: return "Unknown";
    }
}

static uintptr_t ResolveMethodAddressByRuntime(
    GameRuntimeMode mode,
    const char* namespaze,
    const char* className,
    const char* methodName,
    int paramCount
) {
    if (mode == GameRuntimeMode::Il2Cpp) {
        HMODULE gameAssembly = GetModuleHandleA("GameAssembly.dll");
        if (!gameAssembly) return 0;
        uintptr_t rva = FindMethodOffsetByClassAndMethod(namespaze, className, methodName, paramCount);
        if (!rva) return 0;
        return (uintptr_t)gameAssembly + rva;
    }

    if (mode == GameRuntimeMode::Mono) {
        return FindMonoMethodAddressByClassAndMethod(namespaze, className, methodName, paramCount);
    }

    return 0;
}
