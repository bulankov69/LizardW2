#pragma once

#if defined(_WIN32) && defined(LIZARD_METADATA_BRIDGE_BUILD)
#define LIZARD_METADATA_BRIDGE_API __declspec(dllexport)
#elif defined(_WIN32)
#define LIZARD_METADATA_BRIDGE_API __declspec(dllimport)
#else
#define LIZARD_METADATA_BRIDGE_API
#endif

#ifdef __cplusplus
extern "C" {
#endif

/**
 * Il2CPP offline metadata search (same logic as in-game Explorer).
 * On success (return 1): *outJsonUtf8 is a malloc-allocated UTF-8 JSON array of hits; *outErrorUtf8 is null.
 * On failure (return 0): *outErrorUtf8 is malloc-allocated UTF-8 message; *outJsonUtf8 is null.
 * Free any non-null output pointer with LizardMetadata_Free.
 */
LIZARD_METADATA_BRIDGE_API int LizardMetadata_SearchIl2Cpp(
    const char* metadataPathUtf8,
    const char* gameAssemblyPathUtf8OrEmpty,
    const char* needleUtf8,
    int maxResults,
    char** outJsonUtf8,
    char** outErrorUtf8);

LIZARD_METADATA_BRIDGE_API void LizardMetadata_Free(char* ptr);

#ifdef __cplusplus
}
#endif
