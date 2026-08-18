#include "metadata_bridge_api.h"

#include "../Lizard/il2cpp_resolver.h"
#include "../Lizard/metadata_search_il2cpp_files.h"

#include <cstring>
#include <cstdlib>
#include <string>
#include <string_view>
#include <vector>

namespace {

char* DupMalloc(const std::string& s) {
    if (s.empty()) {
        char* p = (char*)std::malloc(1);
        if (p)
            p[0] = 0;
        return p;
    }
    char* p = (char*)std::malloc(s.size() + 1);
    if (!p)
        return nullptr;
    std::memcpy(p, s.data(), s.size());
    p[s.size()] = 0;
    return p;
}

std::string JsonEscape(std::string_view s) {
    std::string o;
    o.reserve(s.size() + 8);
    for (unsigned char c : s) {
        if (c == '"' || c == '\\') {
            o += '\\';
            o += (char)c;
        } else if (c == '\n') {
            o += "\\n";
        } else if (c == '\r') {
            o += "\\r";
        } else if (c < 32u) {
            o += ' ';
        } else {
            o += (char)c;
        }
    }
    return o;
}

std::string HitsToJson(const std::vector<ExplorerMethodHit>& hits) {
    std::string j = "[";
    for (size_t i = 0; i < hits.size(); ++i) {
        if (i > 0)
            j += ',';
        j += "{\"returnType\":\"";
        j += JsonEscape(hits[i].returnType);
        j += "\",\"qualifiedMethod\":\"";
        j += JsonEscape(hits[i].qualifiedMethod);
        j += "\",\"paramList\":\"";
        j += JsonEscape(hits[i].paramList);
        j += "\",\"rvaText\":\"";
        j += JsonEscape(hits[i].rvaText);
        j += "\",\"isStatic\":";
        j += hits[i].isStatic ? "true" : "false";
        j += ",\"memberKind\":\"";
        j += JsonEscape(hits[i].memberKind);
        j += "\"}";
    }
    j += ']';
    return j;
}

} // namespace

extern "C" int LizardMetadata_SearchIl2Cpp(
    const char* metadataPathUtf8,
    const char* gameAssemblyPathUtf8OrEmpty,
    const char* needleUtf8,
    int maxResults,
    char** outJsonUtf8,
    char** outErrorUtf8
) {
    *outJsonUtf8 = nullptr;
    *outErrorUtf8 = nullptr;

    if (!metadataPathUtf8 || !metadataPathUtf8[0] || !needleUtf8 || maxResults <= 0) {
        *outErrorUtf8 = DupMalloc("Invalid arguments.");
        return 0;
    }

    const std::string gaPath = gameAssemblyPathUtf8OrEmpty ? std::string(gameAssemblyPathUtf8OrEmpty) : std::string();

    std::vector<ExplorerMethodHit> hits;
    std::string err;
    if (!MetadataSearchIl2CppFromPaths(
            std::string(metadataPathUtf8),
            gaPath,
            std::string(needleUtf8),
            maxResults,
            hits,
            &err)) {
        if (err.empty())
            err = "Search failed.";
        *outErrorUtf8 = DupMalloc(err);
        return 0;
    }

    std::string json = HitsToJson(hits);
    *outJsonUtf8 = DupMalloc(json);
    if (!*outJsonUtf8) {
        *outErrorUtf8 = DupMalloc("Out of memory.");
        return 0;
    }
    return 1;
}

extern "C" void LizardMetadata_Free(char* ptr) {
    std::free(ptr);
}
