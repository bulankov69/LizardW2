#include "pch.h"
#include "hook_config.h"

#include "../../CLI/lizard_inprocess_console.h"

#include <MinHook.h>
#include <cctype>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <mutex>
#include <string>
#include <thread>
#include <unordered_map>
#include <unordered_set>
#include <vector>

static GameRuntimeMode g_runtimeMode = GameRuntimeMode::Unknown;

/// MinHook patches IAT / trampolines early; some Mono+Doorstop builds crash if we init with zero hooks.
/// Initialized lazily on first (re)install that touches MinHook.
static bool s_minhookInitialized = false;

// Set by launcher via LIZARD_QUIET_LAUNCH=1 / true / yes (also works from Steam: cmd /c "set VAR=1 & %command%").
static bool g_quietLaunch;

static void ApplyHookReturnDefinitionToSlot(const HookDefinition& def, HookSlotRuntime& slot) {
    slot.return_value_type = def.return_value_type;
    slot.return_bool = false;
    slot.return_int32 = 0;
    slot.return_float = 0.0f;
    slot.return_text.clear();

    switch (def.return_value_type) {
    case HookReturnValueType::Text:
        slot.return_text = def.return_literal;
        break;
    case HookReturnValueType::Float:
        slot.return_float = strtof(def.return_literal.c_str(), nullptr);
        break;
    case HookReturnValueType::Int32:
        slot.return_int32 = (int32_t)strtol(def.return_literal.c_str(), nullptr, 0);
        break;
    case HookReturnValueType::Bool:
    default: {
        std::string t = def.return_literal;
        for (char& ch : t) ch = (char)std::tolower((unsigned char)ch);
        slot.return_bool = (t == "1" || t == "true" || t == "yes");
        break;
    }
    }
}

struct FieldRuntimeOverride {
    HookDefinition def;
    int slot = -1;
};

static std::mutex s_fieldOverridesMutex;
static std::vector<FieldRuntimeOverride> s_fieldOverrides;
static uint32_t s_fieldOverridesGeneration = 0;
static ULONGLONG s_fieldWriterStartedMs = 0;

static void RebuildFieldOverrides(const std::vector<HookDefinition>& defs) {
    std::lock_guard<std::mutex> lock(s_fieldOverridesMutex);
    s_fieldOverrides.clear();
    for (size_t i = 0; i < defs.size() && i < (size_t)kMaxHookSlots; ++i) {
        if (defs[i].kind != HookTargetKind::Field)
            continue;
        FieldRuntimeOverride o;
        o.def = defs[i];
        o.slot = (int)i;
        s_fieldOverrides.push_back(std::move(o));
    }
    ++s_fieldOverridesGeneration;
}

static bool BuildFieldValueBytes(const HookDefinition& def, uint8_t out[16], size_t& outSize) {
    outSize = 0;
    memset(out, 0, 16);
    const char* s = def.field_value.c_str();
    switch (def.field_value_type) {
    case FieldValueType::Bool: {
        std::string t = def.field_value;
        for (char& ch : t) ch = (char)std::tolower((unsigned char)ch);
        out[0] = (t == "1" || t == "true" || t == "yes") ? 1 : 0;
        outSize = 1;
        return true;
    }
    case FieldValueType::Float: {
        float v = strtof(s, nullptr);
        memcpy(out, &v, sizeof(v));
        outSize = sizeof(v);
        return true;
    }
    case FieldValueType::Double: {
        double v = strtod(s, nullptr);
        memcpy(out, &v, sizeof(v));
        outSize = sizeof(v);
        return true;
    }
    default: {
        int32_t v = (int32_t)strtol(s, nullptr, 0);
        memcpy(out, &v, sizeof(v));
        outSize = sizeof(v);
        return true;
    }
    }
}

static bool EqualsIgnoreCase(const char* a, const char* b) {
    if (!a || !b)
        return false;
    while (*a && *b) {
        if (std::tolower((unsigned char)*a) != std::tolower((unsigned char)*b))
            return false;
        ++a;
        ++b;
    }
    return *a == 0 && *b == 0;
}

static bool IsLikelySingletonFieldName(const char* fieldName) {
    if (!fieldName || !fieldName[0])
        return false;
    return EqualsIgnoreCase(fieldName, "instance") ||
        EqualsIgnoreCase(fieldName, "_instance") ||
        EqualsIgnoreCase(fieldName, "s_instance") ||
        EqualsIgnoreCase(fieldName, "singleton") ||
        EqualsIgnoreCase(fieldName, "_singleton") ||
        EqualsIgnoreCase(fieldName, "current") ||
        EqualsIgnoreCase(fieldName, "_current") ||
        EqualsIgnoreCase(fieldName, "main") ||
        EqualsIgnoreCase(fieldName, "_main");
}

static void* FindIl2CppClassSmart(
    void* image,
    const HookDefinition& def,
    void* (*class_from_name)(void*, const char*, const char*),
    size_t (*image_get_class_count)(void*),
    void* (*image_get_class)(void*, size_t),
    const char* (*class_get_name)(void*)
);

static bool GetIl2CppAssemblies(HMODULE ga, const void*** outAssemblies, size_t& outCount) {
    outCount = 0;
    if (!outAssemblies)
        return false;
    *outAssemblies = nullptr;
    if (!ga)
        return false;
    auto domain_get = (void* (*)())GetProcAddress(ga, "il2cpp_domain_get");
    if (!domain_get)
        return false;
    void* domain = domain_get();
    if (!domain)
        return false;

    auto domain_get_assemblies_ret = (const void** (*)(void*, size_t*))GetProcAddress(ga, "il2cpp_domain_get_assemblies");
    if (domain_get_assemblies_ret) {
        const void** assemblies = domain_get_assemblies_ret(domain, &outCount);
        if (assemblies && outCount > 0) {
            *outAssemblies = assemblies;
            return true;
        }
    }

    auto domain_get_assemblies_out = (void (*)(void*, const void***, size_t*))GetProcAddress(ga, "il2cpp_domain_get_assemblies");
    if (!domain_get_assemblies_out)
        return false;
    domain_get_assemblies_out(domain, outAssemblies, &outCount);
    return (*outAssemblies != nullptr && outCount > 0);
}

static bool EnsureIl2CppThreadAttached(HMODULE ga) {
    if (!ga)
        return false;
    auto domain_get = (void* (*)())GetProcAddress(ga, "il2cpp_domain_get");
    auto thread_attach = (void* (*)(void*))GetProcAddress(ga, "il2cpp_thread_attach");
    if (!domain_get || !thread_attach)
        return false;
    void* domain = domain_get();
    if (!domain)
        return false;
    return thread_attach(domain) != nullptr;
}

static bool TryResolveMonoInstancePtrByObjectScan(const HookDefinition& def, uintptr_t& outInstancePtr) {
    outInstancePtr = 0;
    MonoApi api{};
    if (!ResolveMonoApi(api) || !EnsureMonoThreadAttached(api))
        return false;
    HMODULE mono = GetMonoModuleHandle();
    if (!mono)
        return false;
    auto mono_class_get_type = (void* (*)(void*))GetProcAddress(mono, "mono_class_get_type");
    auto mono_type_get_object = (void* (*)(void*, void*))GetProcAddress(mono, "mono_type_get_object");
    auto mono_domain_get = (void* (*)())GetProcAddress(mono, "mono_domain_get");
    auto mono_class_get_method_from_name = (void* (*)(void*, const char*, int))GetProcAddress(mono, "mono_class_get_method_from_name");
    auto mono_runtime_invoke = (void* (*)(void*, void*, void**, void**))GetProcAddress(mono, "mono_runtime_invoke");
    if (!mono_class_get_type || !mono_type_get_object || !mono_domain_get || !mono_class_get_method_from_name || !mono_runtime_invoke)
        return false;

    void* domain = mono_domain_get();
    if (!domain)
        return false;
    MonoAssemblyListCtx ctx;
    api.assembly_foreach(&MonoCollectAssembly, &ctx);
    for (void* assembly : ctx.assemblies) {
        void* image = api.assembly_get_image(assembly);
        if (!image) continue;
        void* klass = api.class_from_name(image, def.namespaze.c_str(), def.class_name.c_str());
        if (!klass) continue;

        void* type = mono_class_get_type(klass);
        if (!type) continue;
        void* typeObj = mono_type_get_object(domain, type);
        if (!typeObj) continue;

        for (void* assembly2 : ctx.assemblies) {
            void* image2 = api.assembly_get_image(assembly2);
            if (!image2) continue;
            void* objectClass = api.class_from_name(image2, "UnityEngine", "Object");
            if (!objectClass) continue;
            void* findMethod = mono_class_get_method_from_name(objectClass, "FindObjectOfType", 1);
            if (!findMethod) continue;
            void* args[1] = { typeObj };
            void* exc = nullptr;
            void* obj = mono_runtime_invoke(findMethod, nullptr, args, &exc);
            if (exc != nullptr)
                continue;
            if (obj != nullptr) {
                outInstancePtr = (uintptr_t)obj;
                return true;
            }
        }
    }
    return false;
}

static bool TryResolveIl2CppInstancePtrByObjectScan(const HookDefinition& def, uintptr_t& outInstancePtr) {
    outInstancePtr = 0;
    HMODULE ga = GetModuleHandleA("GameAssembly.dll");
    if (!ga) return false;
    if (!EnsureIl2CppThreadAttached(ga))
        return false;
    auto assembly_get_image = (void* (*)(const void*))GetProcAddress(ga, "il2cpp_assembly_get_image");
    auto class_from_name = (void* (*)(void*, const char*, const char*))GetProcAddress(ga, "il2cpp_class_from_name");
    auto image_get_class_count = (size_t(*)(void*))GetProcAddress(ga, "il2cpp_image_get_class_count");
    auto image_get_class = (void* (*)(void*, size_t))GetProcAddress(ga, "il2cpp_image_get_class");
    auto class_get_name = (const char* (*)(void*))GetProcAddress(ga, "il2cpp_class_get_name");
    auto class_get_type = (void* (*)(void*))GetProcAddress(ga, "il2cpp_class_get_type");
    auto type_get_object = (void* (*)(void*))GetProcAddress(ga, "il2cpp_type_get_object");
    auto class_get_method_from_name = (void* (*)(void*, const char*, int))GetProcAddress(ga, "il2cpp_class_get_method_from_name");
    auto runtime_invoke = (void* (*)(void*, void*, void**, void**))GetProcAddress(ga, "il2cpp_runtime_invoke");
    if (!assembly_get_image || !class_from_name || !class_get_type ||
        !type_get_object || !class_get_method_from_name || !runtime_invoke ||
        !image_get_class_count || !image_get_class || !class_get_name)
        return false;
    const void** assemblies = nullptr;
    size_t count = 0;
    if (!GetIl2CppAssemblies(ga, &assemblies, count))
        return false;
    for (size_t i = 0; i < count; ++i) {
        void* image = assembly_get_image(assemblies[i]);
        if (!image) continue;
        void* klass = FindIl2CppClassSmart(image, def, class_from_name, image_get_class_count, image_get_class, class_get_name);
        if (!klass) continue;

        void* type = class_get_type(klass);
        if (!type) continue;
        void* typeObj = type_get_object(type);
        if (!typeObj) continue;

        for (size_t j = 0; j < count; ++j) {
            void* image2 = assembly_get_image(assemblies[j]);
            if (!image2) continue;
            void* objectClass = class_from_name(image2, "UnityEngine", "Object");
            if (!objectClass) continue;
            void* findMethod = class_get_method_from_name(objectClass, "FindObjectOfType", 1);
            if (!findMethod) continue;
            void* args[1] = { typeObj };
            void* exc = nullptr;
            void* obj = runtime_invoke(findMethod, nullptr, args, &exc);
            if (exc != nullptr)
                continue;
            if (obj != nullptr) {
                outInstancePtr = (uintptr_t)obj;
                return true;
            }
        }
    }
    return false;
}

static void* FindIl2CppClassSmart(
    void* image,
    const HookDefinition& def,
    void* (*class_from_name)(void*, const char*, const char*),
    size_t (*image_get_class_count)(void*),
    void* (*image_get_class)(void*, size_t),
    const char* (*class_get_name)(void*)
) {
    if (!image || !class_from_name || !image_get_class_count || !image_get_class || !class_get_name)
        return nullptr;
    void* klass = class_from_name(image, def.namespaze.c_str(), def.class_name.c_str());
    if (klass)
        return klass;
    const size_t cc = image_get_class_count(image);
    for (size_t i = 0; i < cc; ++i) {
        void* k = image_get_class(image, i);
        if (!k) continue;
        const char* name = class_get_name(k);
        if (name && strcmp(name, def.class_name.c_str()) == 0)
            return k;
    }
    return nullptr;
}

static bool TryResolveMonoInstancePtrFromStaticSingleton(const HookDefinition& def, uintptr_t& outInstancePtr) {
    outInstancePtr = 0;
    MonoApi api{};
    if (!ResolveMonoApi(api) || !EnsureMonoThreadAttached(api))
        return false;
    HMODULE mono = GetMonoModuleHandle();
    if (!mono)
        return false;
    auto mono_class_get_fields = (void* (*)(void*, void**))GetProcAddress(mono, "mono_class_get_fields");
    auto mono_field_get_name = (const char* (*)(void*))GetProcAddress(mono, "mono_field_get_name");
    auto mono_field_get_flags = (uint32_t(*)(void*))GetProcAddress(mono, "mono_field_get_flags");
    auto mono_field_get_type = (void* (*)(void*))GetProcAddress(mono, "mono_field_get_type");
    auto mono_class_get_type = (void* (*)(void*))GetProcAddress(mono, "mono_class_get_type");
    auto mono_field_static_get_value = (void (*)(void*, void*, void*))GetProcAddress(mono, "mono_field_static_get_value");
    auto mono_domain_get = (void* (*)())GetProcAddress(mono, "mono_domain_get");
    auto mono_class_vtable = (void* (*)(void*, void*))GetProcAddress(mono, "mono_class_vtable");
    auto mono_type_get_class = (void* (*)(void*))GetProcAddress(mono, "mono_type_get_class");
    if (!mono_class_get_fields || !mono_field_get_name || !mono_field_get_flags || !mono_field_static_get_value ||
        !mono_domain_get || !mono_class_vtable || !mono_field_get_type || !mono_class_get_type || !mono_type_get_class)
        return false;

    void* domain = mono_domain_get();
    if (!domain)
        return false;
    MonoAssemblyListCtx ctx;
    api.assembly_foreach(&MonoCollectAssembly, &ctx);
    for (void* assembly : ctx.assemblies) {
        void* image = api.assembly_get_image(assembly);
        if (!image) continue;
        void* klass = api.class_from_name(image, def.namespaze.c_str(), def.class_name.c_str());
        if (!klass) continue;
        void* klassType = mono_class_get_type(klass);
        void* vtable = mono_class_vtable(domain, klass);
        if (!vtable || !klassType) continue;
        void* iter = nullptr;
        for (;;) {
            void* field = mono_class_get_fields(klass, &iter);
            if (!field) break;
            const uint32_t flags = mono_field_get_flags(field);
            if ((flags & 0x0010u) == 0)
                continue;
            const char* name = mono_field_get_name(field);
            bool nameLooksSingleton = IsLikelySingletonFieldName(name);
            bool typeLooksSingleton = false;
            void* fieldType = mono_field_get_type(field);
            if (fieldType != nullptr) {
                void* fieldClass = mono_type_get_class(fieldType);
                if (fieldClass == klass)
                    typeLooksSingleton = true;
            }
            if (!nameLooksSingleton && !typeLooksSingleton)
                continue;
            uintptr_t candidate = 0;
            mono_field_static_get_value(vtable, field, &candidate);
            if (candidate != 0) {
                outInstancePtr = candidate;
                return true;
            }
        }
    }
    return false;
}

static bool TryResolveIl2CppInstancePtrFromStaticSingleton(const HookDefinition& def, uintptr_t& outInstancePtr) {
    outInstancePtr = 0;
    HMODULE ga = GetModuleHandleA("GameAssembly.dll");
    if (!ga) return false;
    if (!EnsureIl2CppThreadAttached(ga))
        return false;
    auto assembly_get_image = (void* (*)(const void*))GetProcAddress(ga, "il2cpp_assembly_get_image");
    auto class_from_name = (void* (*)(void*, const char*, const char*))GetProcAddress(ga, "il2cpp_class_from_name");
    auto image_get_class_count = (size_t(*)(void*))GetProcAddress(ga, "il2cpp_image_get_class_count");
    auto image_get_class = (void* (*)(void*, size_t))GetProcAddress(ga, "il2cpp_image_get_class");
    auto class_get_name = (const char* (*)(void*))GetProcAddress(ga, "il2cpp_class_get_name");
    auto class_get_fields = (void* (*)(void*, void**))GetProcAddress(ga, "il2cpp_class_get_fields");
    auto field_get_name = (const char* (*)(void*))GetProcAddress(ga, "il2cpp_field_get_name");
    auto field_get_flags = (uint32_t(*)(void*))GetProcAddress(ga, "il2cpp_field_get_flags");
    auto field_get_type = (void* (*)(void*))GetProcAddress(ga, "il2cpp_field_get_type");
    auto class_get_type = (void* (*)(void*))GetProcAddress(ga, "il2cpp_class_get_type");
    auto class_from_il2cpp_type = (void* (*)(void*))GetProcAddress(ga, "il2cpp_class_from_il2cpp_type");
    auto field_static_get_value = (void (*)(void*, void*))GetProcAddress(ga, "il2cpp_field_static_get_value");
    if (!assembly_get_image || !class_from_name || !class_get_fields ||
        !field_get_name || !field_get_flags || !field_static_get_value || !field_get_type ||
        !class_get_type || !class_from_il2cpp_type || !image_get_class_count || !image_get_class || !class_get_name)
        return false;
    const void** assemblies = nullptr;
    size_t count = 0;
    if (!GetIl2CppAssemblies(ga, &assemblies, count))
        return false;
    for (size_t i = 0; i < count; ++i) {
        void* image = assembly_get_image(assemblies[i]);
        if (!image) continue;
        void* klass = FindIl2CppClassSmart(image, def, class_from_name, image_get_class_count, image_get_class, class_get_name);
        if (!klass) continue;
        void* klassType = class_get_type(klass);
        if (!klassType) continue;
        void* iter = nullptr;
        for (;;) {
            void* field = class_get_fields(klass, &iter);
            if (!field) break;
            const uint32_t flags = field_get_flags(field);
            if ((flags & 0x0010u) == 0)
                continue;
            const char* name = field_get_name(field);
            bool nameLooksSingleton = IsLikelySingletonFieldName(name);
            bool typeLooksSingleton = false;
            void* fType = field_get_type(field);
            if (fType != nullptr) {
                void* fieldClass = class_from_il2cpp_type(fType);
                if (fieldClass == klass)
                    typeLooksSingleton = true;
            }
            if (!nameLooksSingleton && !typeLooksSingleton)
                continue;
            uintptr_t candidate = 0;
            field_static_get_value(field, &candidate);
            if (candidate != 0) {
                outInstancePtr = candidate;
                return true;
            }
        }
    }
    return false;
}

static bool TryResolveMonoInstancePtrAuto(const HookDefinition& def, uintptr_t& outInstancePtr) {
    if (LizardTryGetObservedInstanceForClass(def.namespaze.c_str(), def.class_name.c_str(), outInstancePtr))
        return true;
    if (TryResolveMonoInstancePtrFromStaticSingleton(def, outInstancePtr))
        return true;
    // Keep startup stable: object-scan is delayed to avoid early-injection crashes.
    if (s_fieldWriterStartedMs != 0 && (GetTickCount64() - s_fieldWriterStartedMs) >= 15000)
        return TryResolveMonoInstancePtrByObjectScan(def, outInstancePtr);
    return false;
}

static bool TryResolveIl2CppInstancePtrAuto(const HookDefinition& def, uintptr_t& outInstancePtr) {
    if (LizardTryGetObservedInstanceForClass(def.namespaze.c_str(), def.class_name.c_str(), outInstancePtr))
        return true;
    if (TryResolveIl2CppInstancePtrFromStaticSingleton(def, outInstancePtr))
        return true;
    // Keep startup stable: object-scan is delayed to avoid early-injection crashes.
    if (s_fieldWriterStartedMs != 0 && (GetTickCount64() - s_fieldWriterStartedMs) >= 15000)
        return TryResolveIl2CppInstancePtrByObjectScan(def, outInstancePtr);
    return false;
}

struct Il2CppAutoResolveDiag {
    bool classFound = false;
    bool fieldFound = false;
    bool fieldIsStatic = false;
    bool unityObjectClassFound = false;
    bool findObjectOfTypeFound = false;
    int staticCandidateCount = 0;
    int staticSelfTypeCandidateCount = 0;
    int staticNonNullCandidateCount = 0;
};

static Il2CppAutoResolveDiag BuildIl2CppAutoResolveDiag(const HookDefinition& def) {
    Il2CppAutoResolveDiag d{};
    HMODULE ga = GetModuleHandleA("GameAssembly.dll");
    if (!ga) return d;
    if (!EnsureIl2CppThreadAttached(ga))
        return d;
    auto assembly_get_image = (void* (*)(const void*))GetProcAddress(ga, "il2cpp_assembly_get_image");
    auto class_from_name = (void* (*)(void*, const char*, const char*))GetProcAddress(ga, "il2cpp_class_from_name");
    auto class_get_field_from_name = (void* (*)(void*, const char*))GetProcAddress(ga, "il2cpp_class_get_field_from_name");
    auto field_get_flags = (uint32_t(*)(void*))GetProcAddress(ga, "il2cpp_field_get_flags");
    auto class_get_fields = (void* (*)(void*, void**))GetProcAddress(ga, "il2cpp_class_get_fields");
    auto field_get_name = (const char* (*)(void*))GetProcAddress(ga, "il2cpp_field_get_name");
    auto field_get_type = (void* (*)(void*))GetProcAddress(ga, "il2cpp_field_get_type");
    auto class_from_il2cpp_type = (void* (*)(void*))GetProcAddress(ga, "il2cpp_class_from_il2cpp_type");
    auto field_static_get_value = (void (*)(void*, void*))GetProcAddress(ga, "il2cpp_field_static_get_value");
    auto class_get_method_from_name = (void* (*)(void*, const char*, int))GetProcAddress(ga, "il2cpp_class_get_method_from_name");
    if (!assembly_get_image || !class_from_name || !class_get_field_from_name ||
        !field_get_flags || !class_get_fields || !field_get_name || !field_get_type || !class_from_il2cpp_type ||
        !field_static_get_value || !class_get_method_from_name)
        return d;
    const void** assemblies = nullptr;
    size_t count = 0;
    if (!GetIl2CppAssemblies(ga, &assemblies, count))
        return d;
    for (size_t i = 0; i < count; ++i) {
        void* image = assembly_get_image(assemblies[i]);
        if (!image) continue;
        void* klass = class_from_name(image, def.namespaze.c_str(), def.class_name.c_str());
        if (!klass) continue;
        d.classFound = true;
        void* targetField = class_get_field_from_name(klass, def.method_name.c_str());
        if (targetField) {
            d.fieldFound = true;
            d.fieldIsStatic = (field_get_flags(targetField) & 0x0010u) != 0;
        }
        void* iter = nullptr;
        for (;;) {
            void* f = class_get_fields(klass, &iter);
            if (!f) break;
            if ((field_get_flags(f) & 0x0010u) == 0) continue;
            ++d.staticCandidateCount;
            bool isSelfType = false;
            void* t = field_get_type(f);
            if (t) {
                void* fClass = class_from_il2cpp_type(t);
                isSelfType = (fClass == klass);
            }
            const char* n = field_get_name(f);
            if (isSelfType || IsLikelySingletonFieldName(n)) {
                ++d.staticSelfTypeCandidateCount;
                uintptr_t candidate = 0;
                field_static_get_value(f, &candidate);
                if (candidate != 0)
                    ++d.staticNonNullCandidateCount;
            }
        }
        break;
    }
    for (size_t j = 0; j < count; ++j) {
        void* image2 = assembly_get_image(assemblies[j]);
        if (!image2) continue;
        void* objectClass = class_from_name(image2, "UnityEngine", "Object");
        if (!objectClass) continue;
        d.unityObjectClassFound = true;
        if (class_get_method_from_name(objectClass, "FindObjectOfType", 1) != nullptr)
            d.findObjectOfTypeFound = true;
        break;
    }
    return d;
}

static bool ApplyMonoFieldOverride(const FieldRuntimeOverride& ov) {
    MonoApi api{};
    if (!ResolveMonoApi(api) || !EnsureMonoThreadAttached(api))
        return false;
    HMODULE mono = GetMonoModuleHandle();
    if (!mono)
        return false;
    auto mono_class_get_field_from_name = (void* (*)(void*, const char*))GetProcAddress(mono, "mono_class_get_field_from_name");
    auto mono_field_set_value = (void (*)(void*, void*, void*))GetProcAddress(mono, "mono_field_set_value");
    auto mono_field_static_set_value = (void (*)(void*, void*, void*))GetProcAddress(mono, "mono_field_static_set_value");
    auto mono_field_get_flags = (uint32_t(*)(void*))GetProcAddress(mono, "mono_field_get_flags");
    auto mono_domain_get = (void* (*)())GetProcAddress(mono, "mono_domain_get");
    auto mono_class_vtable = (void* (*)(void*, void*))GetProcAddress(mono, "mono_class_vtable");
    if (!mono_class_get_field_from_name || !mono_field_set_value || !mono_field_static_set_value || !mono_field_get_flags ||
        !mono_domain_get || !mono_class_vtable)
        return false;

    uint8_t raw[16];
    size_t rawSize = 0;
    if (!BuildFieldValueBytes(ov.def, raw, rawSize))
        return false;

    MonoAssemblyListCtx ctx;
    api.assembly_foreach(&MonoCollectAssembly, &ctx);
    for (void* assembly : ctx.assemblies) {
        void* image = api.assembly_get_image(assembly);
        if (!image) continue;
        void* klass = api.class_from_name(image, ov.def.namespaze.c_str(), ov.def.class_name.c_str());
        if (!klass) continue;
        void* field = mono_class_get_field_from_name(klass, ov.def.method_name.c_str());
        if (!field) continue;
        bool isStatic = (mono_field_get_flags(field) & 0x0010u) != 0;
        if (isStatic) {
            void* domain = mono_domain_get();
            if (!domain) return false;
            void* vt = mono_class_vtable(domain, klass);
            if (!vt) return false;
            mono_field_static_set_value(vt, field, raw);
            return true;
        }
        uintptr_t instancePtr = ov.def.field_instance_ptr;
        if (instancePtr == 0)
            TryResolveMonoInstancePtrAuto(ov.def, instancePtr);
        if (instancePtr == 0)
            return false;
        mono_field_set_value((void*)instancePtr, field, raw);
        return true;
    }
    return false;
}

static bool ApplyIl2CppFieldOverride(const FieldRuntimeOverride& ov) {
    HMODULE ga = GetModuleHandleA("GameAssembly.dll");
    if (!ga) return false;
    if (!EnsureIl2CppThreadAttached(ga))
        return false;
    auto assembly_get_image = (void* (*)(const void*))GetProcAddress(ga, "il2cpp_assembly_get_image");
    auto class_from_name = (void* (*)(void*, const char*, const char*))GetProcAddress(ga, "il2cpp_class_from_name");
    auto image_get_class_count = (size_t(*)(void*))GetProcAddress(ga, "il2cpp_image_get_class_count");
    auto image_get_class = (void* (*)(void*, size_t))GetProcAddress(ga, "il2cpp_image_get_class");
    auto class_get_name = (const char* (*)(void*))GetProcAddress(ga, "il2cpp_class_get_name");
    auto class_get_field_from_name = (void* (*)(void*, const char*))GetProcAddress(ga, "il2cpp_class_get_field_from_name");
    auto field_get_flags = (uint32_t(*)(void*))GetProcAddress(ga, "il2cpp_field_get_flags");
    auto field_static_set_value = (void (*)(void*, void*))GetProcAddress(ga, "il2cpp_field_static_set_value");
    auto field_set_value = (void (*)(void*, void*, void*))GetProcAddress(ga, "il2cpp_field_set_value");
    if (!assembly_get_image || !class_from_name || !class_get_field_from_name ||
        !field_get_flags || !field_static_set_value || !field_set_value || !image_get_class_count || !image_get_class || !class_get_name)
        return false;

    uint8_t raw[16];
    size_t rawSize = 0;
    if (!BuildFieldValueBytes(ov.def, raw, rawSize))
        return false;

    const void** assemblies = nullptr;
    size_t count = 0;
    if (!GetIl2CppAssemblies(ga, &assemblies, count))
        return false;
    for (size_t i = 0; i < count; ++i) {
        void* image = assembly_get_image(assemblies[i]);
        if (!image) continue;
        void* klass = FindIl2CppClassSmart(image, ov.def, class_from_name, image_get_class_count, image_get_class, class_get_name);
        if (!klass) continue;
        void* field = class_get_field_from_name(klass, ov.def.method_name.c_str());
        if (!field) continue;
        bool isStatic = (field_get_flags(field) & 0x0010u) != 0;
        if (isStatic) {
            field_static_set_value(field, raw);
            return true;
        }
        uintptr_t instancePtr = ov.def.field_instance_ptr;
        if (instancePtr == 0)
            TryResolveIl2CppInstancePtrAuto(ov.def, instancePtr);
        if (instancePtr == 0)
            return false;
        field_set_value((void*)instancePtr, field, raw);
        return true;
    }
    return false;
}

static DWORD WINAPI FieldOverrideThreadMain(LPVOID /*param*/) {
    if (s_fieldWriterStartedMs == 0)
        s_fieldWriterStartedMs = GetTickCount64();
    uint32_t seenGeneration = 0;
    std::unordered_set<std::string> onceApplied;
    std::unordered_map<std::string, ULONGLONG> lastAppliedMs;
    std::unordered_set<std::string> successLogged;
    std::unordered_map<std::string, ULONGLONG> lastErrorLoggedMs;
    for (;;) {
        std::vector<FieldRuntimeOverride> snapshot;
        uint32_t gen = 0;
        {
            std::lock_guard<std::mutex> lock(s_fieldOverridesMutex);
            snapshot = s_fieldOverrides;
            gen = s_fieldOverridesGeneration;
        }
        if (gen != seenGeneration) {
            seenGeneration = gen;
            onceApplied.clear();
            lastAppliedMs.clear();
            successLogged.clear();
            lastErrorLoggedMs.clear();
        }

        ULONGLONG now = GetTickCount64();
        for (const FieldRuntimeOverride& ov : snapshot) {
            if (ov.slot >= 0 && ov.slot < kMaxHookSlots && !g_hook_slots[ov.slot].enabled)
                continue;
            if (ov.def.field_update_policy == FieldUpdatePolicy::Once &&
                onceApplied.find(ov.def.full_name) != onceApplied.end())
                continue;
            int interval = ov.def.field_interval_ms;
            if (interval < 10) interval = 10;
            if (interval > 60000) interval = 60000;
            ULONGLONG last = 0;
            auto itLast = lastAppliedMs.find(ov.def.full_name);
            if (itLast != lastAppliedMs.end()) last = itLast->second;
            if (ov.def.field_update_policy == FieldUpdatePolicy::Always && (now - last) < (ULONGLONG)interval)
                continue;

            bool ok = false;
            if (g_runtimeMode == GameRuntimeMode::Mono) ok = ApplyMonoFieldOverride(ov);
            else if (g_runtimeMode == GameRuntimeMode::Il2Cpp) ok = ApplyIl2CppFieldOverride(ov);
            if (ok) {
                lastAppliedMs[ov.def.full_name] = now;
                if (successLogged.find(ov.def.full_name) == successLogged.end()) {
                    uintptr_t effectivePtr = ov.def.field_instance_ptr;
                    if (effectivePtr == 0) {
                        if (g_runtimeMode == GameRuntimeMode::Mono)
                            TryResolveMonoInstancePtrAuto(ov.def, effectivePtr);
                        else if (g_runtimeMode == GameRuntimeMode::Il2Cpp)
                            TryResolveIl2CppInstancePtrAuto(ov.def, effectivePtr);
                    }
                    LizardSessionLogf(g_colorOk, "[Field] applied: %s (type=%s, update=%s, interval=%dms, instance=0x%p)\n",
                        ov.def.full_name.c_str(),
                        ov.def.field_value_type == FieldValueType::Bool ? "bool" :
                        ov.def.field_value_type == FieldValueType::Float ? "float" :
                        ov.def.field_value_type == FieldValueType::Double ? "double" : "int32",
                        ov.def.field_update_policy == FieldUpdatePolicy::Once ? "once" : "always",
                        ov.def.field_interval_ms,
                        (void*)effectivePtr);
                    successLogged.insert(ov.def.full_name);
                }
                if (ov.def.field_update_policy == FieldUpdatePolicy::Once)
                    onceApplied.insert(ov.def.full_name);
            } else {
                ULONGLONG lastErr = 0;
                auto itErr = lastErrorLoggedMs.find(ov.def.full_name);
                if (itErr != lastErrorLoggedMs.end()) lastErr = itErr->second;
                if ((now - lastErr) >= 3000) {
                    const bool explicitInstance = ov.def.field_instance_ptr != 0;
                    uintptr_t resolvedInstance = 0;
                    bool haveResolved = false;
                    if (!explicitInstance) {
                        if (g_runtimeMode == GameRuntimeMode::Mono)
                            haveResolved = TryResolveMonoInstancePtrAuto(ov.def, resolvedInstance);
                        else if (g_runtimeMode == GameRuntimeMode::Il2Cpp)
                            haveResolved = TryResolveIl2CppInstancePtrAuto(ov.def, resolvedInstance);
                    }
                    if (explicitInstance) {
                        LizardSessionLogf(g_colorWarn, "[Field] pending: %s (instance_ptr is set but apply failed; verify class/field/type/value and pointer liveness).\n",
                            ov.def.full_name.c_str());
                    } else if (haveResolved) {
                        LizardSessionLogf(g_colorWarn, "[Field] pending: %s (auto-instance found 0x%p, but apply failed; verify class/field/type/value).\n",
                            ov.def.full_name.c_str(), (void*)resolvedInstance);
                    } else {
                        LizardSessionLogf(g_colorWarn, "[Field] pending: %s (no instance_ptr and auto-instance was not found yet; singleton lookup failed).\n",
                            ov.def.full_name.c_str());
                        if (g_runtimeMode == GameRuntimeMode::Il2Cpp) {
                            Il2CppAutoResolveDiag d = BuildIl2CppAutoResolveDiag(ov.def);
                            LizardSessionLogf(g_colorInfo,
                                "[Field][Diag] %s classFound=%d fieldFound=%d fieldIsStatic=%d unityObjectClass=%d findObjectOfType=%d staticTotal=%d staticSingletonLike=%d staticNonNull=%d\n",
                                ov.def.full_name.c_str(),
                                d.classFound ? 1 : 0,
                                d.fieldFound ? 1 : 0,
                                d.fieldIsStatic ? 1 : 0,
                                d.unityObjectClassFound ? 1 : 0,
                                d.findObjectOfTypeFound ? 1 : 0,
                                d.staticCandidateCount,
                                d.staticSelfTypeCandidateCount,
                                d.staticNonNullCandidateCount);
                        }
                    }
                    lastErrorLoggedMs[ov.def.full_name] = now;
                }
            }
        }

        Sleep(25);
    }
}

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
    CreateThread(nullptr, 0, FieldOverrideThreadMain, nullptr, 0, nullptr);

    std::vector<HookDefinition> defs;
    std::wstring cfgPath;
    for (int i = 0; i < kMaxHookSlots; ++i) g_hook_originals[i] = nullptr;
    auto rehookFromCurrentDefs = [&]() -> int {
        RebuildFieldOverrides(defs);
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
            if (d.kind == HookTargetKind::Field) {
                LizardSessionLogf(g_colorInfo, "[Field] %s configured as kind=field (runtime writer handles it).\n", d.full_name.c_str());
                continue;
            }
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
                if (d.kind == HookTargetKind::Function && !mi.isStatic) {
                    LizardSessionLogf(g_colorWarn, "[MonoHook] %s skipped: config kind=function, but target is instance method.\n", d.full_name.c_str());
                    unresolved++;
                    continue;
                }
                if (d.kind == HookTargetKind::Method && mi.isStatic) {
                    LizardSessionLogf(g_colorWarn, "[MonoHook] %s skipped: config kind=method, but target is static.\n", d.full_name.c_str());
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
            ApplyHookReturnDefinitionToSlot(d, g_hook_slots[(int)i]);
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
