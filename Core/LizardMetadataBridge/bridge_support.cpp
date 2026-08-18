#include "../Lizard/lizard_log.h"

#include <cstdint>
#include <cstdarg>

void LizardResolverLogf(const char* fmt, ...) {
    (void)fmt;
}

// Matches il2cpp_resolver.h / metadata_explorer.cpp — one definition per DLL for MetaLayoutUnity242Plus().
struct Il2CppGlobalMetadataHeader;

thread_local const Il2CppGlobalMetadataHeader* s_il2cppMetaLayoutHdr = nullptr;
thread_local int32_t s_il2cppMetaLayoutVer = 0;
