#include "pch.h"
#include "metadata_explorer.h"
#include "metadata_search_il2cpp_files.h"

thread_local const Il2CppGlobalMetadataHeader* s_il2cppMetaLayoutHdr = nullptr;
thread_local int32_t s_il2cppMetaLayoutVer = 0;

typedef uint32_t(*mono_image_get_table_rows_t)(void* image, int table_id);
typedef void* (*mono_class_get_t)(void* image, uint32_t type_token);
typedef const char* (*mono_class_get_name_t)(void* klass);
typedef const char* (*mono_class_get_namespace_t)(void* klass);
typedef void* (*mono_signature_get_params_t)(void* signature, void** iter);
typedef void* (*mono_signature_get_return_type_t)(void* signature);
typedef char* (*mono_type_get_name_t)(void* type);
typedef void (*mono_free_t)(void* ptr);
typedef void* (*mono_class_get_fields_t)(void* klass, void** iter);
typedef const char* (*mono_field_get_name_t)(void* field);
typedef void* (*mono_field_get_type_t)(void* field);
typedef uint32_t (*mono_field_get_flags_t)(void* field);

static bool SearchMonoMethodsForExplorerRuntime(
    const std::string& needle,
    int maxResults,
    std::vector<ExplorerMethodHit>& outLines,
    std::string* errorMessage
) {
    outLines.clear();
    if (maxResults <= 0) {
        if (errorMessage) *errorMessage = "maxResults is invalid.";
        return false;
    }

    MonoApi api{};
    if (!ResolveMonoApi(api)) {
        if (errorMessage) *errorMessage = "Mono API exports are unavailable.";
        return false;
    }
    if (!EnsureMonoThreadAttached(api)) {
        if (errorMessage) *errorMessage = "mono_thread_attach failed.";
        return false;
    }

    HMODULE mono = GetMonoModuleHandle();
    if (!mono) {
        if (errorMessage) *errorMessage = "mono module is not loaded.";
        return false;
    }

    mono_image_get_table_rows_t mono_image_get_table_rows =
        (mono_image_get_table_rows_t)GetProcAddress(mono, "mono_image_get_table_rows");
    mono_class_get_t mono_class_get =
        (mono_class_get_t)GetProcAddress(mono, "mono_class_get");
    mono_class_get_name_t mono_class_get_name =
        (mono_class_get_name_t)GetProcAddress(mono, "mono_class_get_name");
    mono_class_get_namespace_t mono_class_get_namespace =
        (mono_class_get_namespace_t)GetProcAddress(mono, "mono_class_get_namespace");
    mono_signature_get_params_t mono_signature_get_params =
        (mono_signature_get_params_t)GetProcAddress(mono, "mono_signature_get_params");
    mono_signature_get_return_type_t mono_signature_get_return_type =
        (mono_signature_get_return_type_t)GetProcAddress(mono, "mono_signature_get_return_type");
    mono_type_get_name_t mono_type_get_name =
        (mono_type_get_name_t)GetProcAddress(mono, "mono_type_get_name");
    mono_free_t mono_free =
        (mono_free_t)GetProcAddress(mono, "mono_free");
    mono_class_get_fields_t mono_class_get_fields =
        (mono_class_get_fields_t)GetProcAddress(mono, "mono_class_get_fields");
    mono_field_get_name_t mono_field_get_name =
        (mono_field_get_name_t)GetProcAddress(mono, "mono_field_get_name");
    mono_field_get_type_t mono_field_get_type =
        (mono_field_get_type_t)GetProcAddress(mono, "mono_field_get_type");
    mono_field_get_flags_t mono_field_get_flags =
        (mono_field_get_flags_t)GetProcAddress(mono, "mono_field_get_flags");

    if (!mono_image_get_table_rows || !mono_class_get || !mono_class_get_name || !mono_class_get_namespace ||
        !mono_signature_get_params || !mono_signature_get_return_type || !mono_type_get_name ||
        !mono_class_get_fields || !mono_field_get_name || !mono_field_get_type || !mono_field_get_flags) {
        if (errorMessage) *errorMessage = "Required Mono Explorer exports are unavailable.";
        return false;
    }

    MonoAssemblyListCtx ctx;
    api.assembly_foreach(&MonoCollectAssembly, &ctx);
    if (ctx.assemblies.empty()) {
        if (errorMessage) *errorMessage = "No loaded mono assemblies found.";
        return false;
    }

    const int MONO_TABLE_TYPEDEF = 2;
    for (void* assembly : ctx.assemblies) {
        if ((int)outLines.size() >= maxResults) break;
        void* image = api.assembly_get_image(assembly);
        if (!image) continue;

        uint32_t typeRows = mono_image_get_table_rows(image, MONO_TABLE_TYPEDEF);
        for (uint32_t i = 1; i <= typeRows && (int)outLines.size() < maxResults; ++i) {
            uint32_t typeToken = 0x02000000u | i;
            void* klass = mono_class_get(image, typeToken);
            if (!klass) continue;

            const char* cn = mono_class_get_name(klass);
            const char* ns = mono_class_get_namespace(klass);
            if (!cn) cn = "";
            if (!ns) ns = "";
            std::string classFull = ns[0] ? (std::string(ns) + "." + std::string(cn)) : std::string(cn);

            void* iter = nullptr;
            while ((int)outLines.size() < maxResults) {
                void* method = api.class_get_methods(klass, &iter);
                if (!method) break;
                const char* mn = api.method_get_name(method);
                if (!mn || !MetadataExplorerNeedleMatches(classFull, mn, needle.c_str())) continue;

                void* sig = api.method_signature(method);
                if (!sig) continue;

                std::string retType = "void";
                if (void* rt = mono_signature_get_return_type(sig)) {
                    char* rname = mono_type_get_name(rt);
                    if (rname && rname[0]) retType = rname;
                    if (rname && mono_free) mono_free(rname);
                }

                std::string params = "(";
                void* piter = nullptr;
                int pidx = 0;
                while (void* pt = mono_signature_get_params(sig, &piter)) {
                    if (pidx > 0) params += ", ";
                    char* pname = mono_type_get_name(pt);
                    if (pname && pname[0]) params += pname;
                    else params += "System.Object";
                    if (pname && mono_free) mono_free(pname);
                    params += " arg" + std::to_string(pidx);
                    ++pidx;
                }
                params += ")";

                ExplorerMethodHit hit;
                hit.returnType = std::move(retType);
                hit.qualifiedMethod = classFull + "::" + mn;
                hit.paramList = std::move(params);
                uint32_t iflags = 0;
                uint32_t flags = api.method_get_flags(method, &iflags);
                hit.isStatic = (flags & 0x0010u) != 0;
                hit.memberKind = "function";
                void* compiled = api.compile_method(method);
                if (compiled) {
                    char buf[64];
                    snprintf(buf, sizeof(buf), "ADDR=0x%p", compiled);
                    hit.rvaText = buf;
                } else {
                    hit.rvaText = "ADDR=?";
                }
                outLines.push_back(std::move(hit));
            }

            void* fiter = nullptr;
            while ((int)outLines.size() < maxResults) {
                void* field = mono_class_get_fields(klass, &fiter);
                if (!field) break;
                const char* fn = mono_field_get_name(field);
                if (!fn || !MetadataExplorerNeedleMatches(classFull, fn, needle.c_str())) continue;
                std::string fieldType = "System.Object";
                if (void* ft = mono_field_get_type(field)) {
                    char* fname = mono_type_get_name(ft);
                    if (fname && fname[0]) fieldType = fname;
                    if (fname && mono_free) mono_free(fname);
                }
                ExplorerMethodHit hit;
                hit.returnType = std::move(fieldType);
                hit.qualifiedMethod = classFull + "::" + fn;
                hit.paramList.clear();
                hit.rvaText = "FIELD";
                hit.isStatic = (mono_field_get_flags(field) & 0x0010u) != 0;
                hit.memberKind = "field";
                outLines.push_back(std::move(hit));
            }
        }
    }

    if (errorMessage) errorMessage->clear();
    return true;
}

bool RunMetadataMethodSearch(
    const std::string& needle,
    int maxResults,
    std::vector<ExplorerMethodHit>& outLines,
    std::string* errorMessage
) {
    outLines.clear();
    size_t qs = needle.find_first_not_of(" \t\r\n");
    std::string q;
    if (qs == std::string::npos) {
        q.clear(); // browse
    } else {
        size_t qe = needle.find_last_not_of(" \t\r\n");
        q = needle.substr(qs, qe - qs + 1);
    }

    GameRuntimeMode mode = DetectGameRuntimeMode();
    if (mode == GameRuntimeMode::Mono) {
        return SearchMonoMethodsForExplorerRuntime(q, maxResults, outLines, errorMessage);
    }
    if (mode != GameRuntimeMode::Il2Cpp) {
        if (errorMessage) {
            *errorMessage = "Runtime is not detected yet. Wait for game initialization and try again.";
        }
        outLines.clear();
        return false;
    }

    auto fail = [&](const char* msg) -> bool {
        if (errorMessage) *errorMessage = msg;
        return false;
    };

    ResolvePathsRelativeToGameAssembly();

    if (g_globalMetadataPath.empty()) {
        return fail("global-metadata path is empty (GameAssembly.dll not loaded yet, or no *_Data folder with il2cpp_data/Metadata). Try search again after the game finishes loading.");
    }

    return MetadataSearchIl2CppFromPaths(g_globalMetadataPath, g_gameAssemblyPath, q, maxResults, outLines, errorMessage);
}
