#ifdef LIZARD_METADATA_BRIDGE_BUILD
#define WIN32_LEAN_AND_MEAN
#include <Windows.h>
#include <algorithm>
#include <cstdio>
#include <string>
#include <vector>
#include "il2cpp_resolver.h"
#else
#include "pch.h"
#endif

#include "metadata_search_il2cpp_files.h"

bool MetadataSearchIl2CppFromPaths(
    const std::string& metadataPath,
    const std::string& gameAssemblyPath,
    const std::string& needleRaw,
    int maxResults,
    std::vector<ExplorerMethodHit>& outLines,
    std::string* errorMessage
) {
    outLines.clear();

    auto fail = [&](const char* msg) -> bool {
        if (errorMessage) *errorMessage = msg;
        return false;
    };

    size_t qs = needleRaw.find_first_not_of(" \t\r\n");
    std::string q;
    if (qs == std::string::npos) {
        q.clear(); // browse: first maxResults methods in metadata order
    } else {
        size_t qe = needleRaw.find_last_not_of(" \t\r\n");
        q = needleRaw.substr(qs, qe - qs + 1);
    }

    if (maxResults <= 0)
        return fail("maxResults must be positive.");

    if (metadataPath.empty())
        return fail("global-metadata path is empty.");

    std::vector<uint8_t> metadata;
    if (!ReadAllBytes(metadataPath, metadata)) {
        if (errorMessage) {
            *errorMessage = "Failed to open or read file: ";
            *errorMessage += metadataPath;
        }
        return false;
    }

    if (metadata.size() < 0x80)
        return fail("global-metadata.dat is empty or too small.");

    std::vector<uint8_t> gameAssembly;
    if (!gameAssemblyPath.empty())
        ReadAllBytes(gameAssemblyPath, gameAssembly);

    if (!SearchMetadataMethodsForExplorer(metadata, gameAssembly, q.c_str(), maxResults, outLines)) {
        return fail("Metadata parse failed (bad sanity/version or size mismatch). File may be encrypted or from an unsupported Unity layout.");
    }

    if (outLines.empty())
        ExplorerLogZeroHitDiagnostics(metadata, q.c_str());

    if (errorMessage)
        errorMessage->clear();
    return true;
}
