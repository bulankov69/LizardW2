#pragma once

#include <string>
#include <vector>

struct ExplorerMethodHit;

/// Offline Il2CPP metadata search (same engine as in-game Explorer tab).
/// \param needleRaw Trimmed or raw substring query (ASCII rules match RunMetadataMethodSearch Il2CPP branch).
bool MetadataSearchIl2CppFromPaths(
    const std::string& metadataPath,
    const std::string& gameAssemblyPath,
    const std::string& needleRaw,
    int maxResults,
    std::vector<ExplorerMethodHit>& outLines,
    std::string* errorMessage);
