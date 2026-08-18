#pragma once

#include <Windows.h>
#include <cstdint>
#include <cctype>
#include <cstdio>
#include <cstring>
#include <algorithm>
#include <fstream>
#include <string>
#include <vector>

#include "lizard_log.h"

static std::string g_globalMetadataPath = "";
static std::string g_gameAssemblyPath = "";
static std::string g_globalMetadataResolvedWithGaPath = "";
static uintptr_t g_methodPointersRva = 0x0;
// After one failed methodPointers auto-detect, skip repeating the scan (Explorer hits many methods).
static bool g_methodPointersAutoDetectFailed = false;
static bool g_pathsResolved = false;

typedef void* (*il2cpp_domain_get_t)();
typedef void (*il2cpp_domain_get_assemblies_t)(void* domain, const void*** assemblies, size_t* size);
typedef void* (*il2cpp_assembly_get_image_t)(const void* assembly);
typedef void* (*il2cpp_class_from_name_t)(void* image, const char* namespaze, const char* name);
typedef void* (*il2cpp_class_get_methods_t)(void* klass, void** iter);
typedef const char* (*il2cpp_method_get_name_t)(void* method);
typedef uint32_t (*il2cpp_method_get_param_count_t)(void* method);
typedef void* (*il2cpp_method_get_pointer_t)(void* method);

#pragma pack(push, 1)
struct Il2CppGlobalMetadataHeader {
    uint32_t sanity;
    int32_t version;
    uint32_t stringLiteralOffset;
    int32_t stringLiteralCount;
    uint32_t stringLiteralDataOffset;
    int32_t stringLiteralDataCount;
    uint32_t stringOffset;
    int32_t stringCount;
    uint32_t eventsOffset;
    int32_t eventsCount;
    uint32_t propertiesOffset;
    int32_t propertiesCount;
    uint32_t methodsOffset;
    int32_t methodsCount;
    uint32_t parameterDefaultValuesOffset;
    int32_t parameterDefaultValuesCount;
    uint32_t fieldDefaultValuesOffset;
    int32_t fieldDefaultValuesCount;
    uint32_t fieldAndParameterDefaultValueDataOffset;
    int32_t fieldAndParameterDefaultValueDataCount;
    uint32_t fieldMarshaledSizesOffset;
    int32_t fieldMarshaledSizesCount;
    uint32_t parametersOffset;
    int32_t parametersCount;
    uint32_t fieldsOffset;
    int32_t fieldsCount;
    uint32_t genericParametersOffset;
    int32_t genericParametersCount;
    uint32_t genericParameterConstraintsOffset;
    int32_t genericParameterConstraintsCount;
    uint32_t genericContainersOffset;
    int32_t genericContainersCount;
    uint32_t nestedTypesOffset;
    int32_t nestedTypesCount;
    uint32_t interfacesOffset;
    int32_t interfacesCount;
    uint32_t vtableMethodsOffset;
    int32_t vtableMethodsCount;
    uint32_t interfaceOffsetsOffset;
    int32_t interfaceOffsetsCount;
    uint32_t typeDefinitionsOffset;
    int32_t typeDefinitionsCount;
    uint32_t rgctxEntriesOffset;
    int32_t rgctxEntriesCount;
    uint32_t imagesOffset;
    int32_t imagesCount;
    uint32_t assembliesOffset;
    int32_t assembliesCount;
    uint32_t metadataUsageListsOffset;
    int32_t metadataUsageListsCount;
    uint32_t metadataUsagePairsOffset;
    int32_t metadataUsagePairsCount;
    uint32_t fieldRefsOffset;
    int32_t fieldRefsCount;
    uint32_t referencedAssembliesOffset;
    int32_t referencedAssembliesCount;
    uint32_t attributesInfoOffset;
    int32_t attributesInfoCount;
    uint32_t attributeTypesOffset;
    int32_t attributeTypesCount;
    uint32_t attributeDataOffset;
    int32_t attributeDataSize;
    uint32_t attributeDataRangeOffset;
    int32_t attributeDataRangeSize;
    uint32_t unresolvedVirtualCallParameterTypesOffset;
    int32_t unresolvedVirtualCallParameterTypesCount;
    uint32_t unresolvedVirtualCallParameterRangesOffset;
    int32_t unresolvedVirtualCallParameterRangesCount;
    uint32_t windowsRuntimeTypeNamesOffset;
    int32_t windowsRuntimeTypeNamesSize;
    uint32_t windowsRuntimeStringsOffset;
    int32_t windowsRuntimeStringsSize;
    uint32_t exportedTypeDefinitionsOffset;
    int32_t exportedTypeDefinitionsCount;
};

struct Il2CppMethodDefinitionV27Plus {
    int32_t nameIndex;
    int32_t declaringType;
    int32_t returnType;
    int32_t parameterStart;
    int32_t genericContainerIndex;
    uint32_t token;
    uint16_t flags;
    uint16_t iflags;
    uint16_t slot;
    uint16_t parameterCount;
};

struct Il2CppMethodDefinitionV31 {
    int32_t nameIndex;
    int32_t declaringType;
    int32_t returnType;
    int32_t returnParameterToken;
    int32_t parameterStart;
    int32_t genericContainerIndex;
    uint32_t token;
    uint16_t flags;
    uint16_t iflags;
    uint16_t slot;
    uint16_t parameterCount;
};

struct Il2CppMethodDefinitionV24 {
    uint32_t nameIndex;
    int32_t declaringType;
    int32_t returnType;
    int32_t parameterStart;
    int32_t customAttributeIndex;
    int32_t genericContainerIndex;
    int32_t methodIndex;
    int32_t invokerIndex;
    int32_t delegateWrapperIndex;
    int32_t rgctxStartIndex;
    int32_t rgctxCount;
    uint32_t token;
    uint16_t flags;
    uint16_t iflags;
    uint16_t slot;
    uint16_t parameterCount;
};

// Unity metadata "24.2+" keeps numeric version 24 but drops Il2CppMethodDefinition fields with Version(Max = 24 / Max = 24.1).
struct Il2CppMethodDefinitionV242 {
    uint32_t nameIndex;
    int32_t declaringType;
    int32_t returnType;
    int32_t parameterStart;
    int32_t genericContainerIndex;
    uint32_t token;
    uint16_t flags;
    uint16_t iflags;
    uint16_t slot;
    uint16_t parameterCount;
};

static_assert(sizeof(Il2CppMethodDefinitionV242) == 32, "Il2CppMethodDefinitionV242 expected 32-byte Unity 24.2 row");
static_assert(sizeof(Il2CppMethodDefinitionV24) == 56, "Il2CppMethodDefinitionV24 size drift — update 24.2 stride heuristic");

// Unity metadata > 24.5 omits byrefTypeIndex (see Il2CppDumper Il2CppTypeDefinition [Version(Max = 24.5)]).
// Keeping it for version > 24 misaligns methodStart/method_count and breaks name resolution on modern games.
struct Il2CppTypeDefinitionV27Plus {
    int32_t nameIndex;
    int32_t namespaceIndex;
    int32_t byvalTypeIndex;
    int32_t declaringTypeIndex;
    int32_t parentIndex;
    int32_t elementTypeIndex;
    int32_t genericContainerIndex;
    uint32_t flags;
    int32_t fieldStart;
    int32_t methodStart;
    int32_t eventStart;
    int32_t propertyStart;
    int32_t nestedTypesStart;
    int32_t interfacesStart;
    int32_t vtableStart;
    int32_t interfaceOffsetsStart;
    uint16_t method_count;
    uint16_t property_count;
    uint16_t field_count;
    uint16_t event_count;
    uint16_t nested_type_count;
    uint16_t vtable_count;
    uint16_t interfaces_count;
    uint16_t interface_offsets_count;
    uint32_t bitfield;
    uint32_t token;
};

struct Il2CppTypeDefinitionV24 {
    uint32_t nameIndex;
    uint32_t namespaceIndex;
    int32_t customAttributeIndex;
    int32_t byvalTypeIndex;
    int32_t byrefTypeIndex;
    int32_t declaringTypeIndex;
    int32_t parentIndex;
    int32_t elementTypeIndex;
    int32_t rgctxStartIndex;
    int32_t rgctxCount;
    int32_t genericContainerIndex;
    uint32_t flags;
    int32_t fieldStart;
    int32_t methodStart;
    int32_t eventStart;
    int32_t propertyStart;
    int32_t nestedTypesStart;
    int32_t interfacesStart;
    int32_t vtableStart;
    int32_t interfaceOffsetsStart;
    uint16_t method_count;
    uint16_t property_count;
    uint16_t field_count;
    uint16_t event_count;
    uint16_t nested_type_count;
    uint16_t vtable_count;
    uint16_t interfaces_count;
    uint16_t interface_offsets_count;
    uint32_t bitfield;
    uint32_t token;
};

// Same "24.2+" trimming on Il2CppTypeDefinition (drops customAttributeIndex and rgctx pair vs Il2CppTypeDefinitionV24).
struct Il2CppTypeDefinitionV242 {
    uint32_t nameIndex;
    uint32_t namespaceIndex;
    int32_t byvalTypeIndex;
    int32_t byrefTypeIndex;
    int32_t declaringTypeIndex;
    int32_t parentIndex;
    int32_t elementTypeIndex;
    int32_t genericContainerIndex;
    uint32_t flags;
    int32_t fieldStart;
    int32_t methodStart;
    int32_t eventStart;
    int32_t propertyStart;
    int32_t nestedTypesStart;
    int32_t interfacesStart;
    int32_t vtableStart;
    int32_t interfaceOffsetsStart;
    uint16_t method_count;
    uint16_t property_count;
    uint16_t field_count;
    uint16_t event_count;
    uint16_t nested_type_count;
    uint16_t vtable_count;
    uint16_t interfaces_count;
    uint16_t interface_offsets_count;
    uint32_t bitfield;
    uint32_t token;
};

struct Il2CppImageDefinitionV24 {
    uint32_t nameIndex;
    int32_t assemblyIndex;
    int32_t typeStart;
    uint32_t typeCount;
    int32_t exportedTypeStart;
    uint32_t exportedTypeCount;
    int32_t entryPointIndex;
    uint32_t token;
    int32_t customAttributeStart;
    uint32_t customAttributeCount;
};

// Il2CppDumper: customAttributeIndex only for metadata version <= 24.
struct Il2CppParameterDefinitionV24 {
    uint32_t nameIndex;
    uint32_t token;
    int32_t customAttributeIndex;
    int32_t typeIndex;
};

struct Il2CppParameterDefinitionV25Plus {
    uint32_t nameIndex;
    uint32_t token;
    int32_t typeIndex;
};
#pragma pack(pop)

static_assert(sizeof(Il2CppMethodDefinitionV242) == 32, "Il2CppMethodDefinitionV242 size mismatch");
static_assert(sizeof(Il2CppTypeDefinitionV242) == 92, "Il2CppTypeDefinitionV242 size mismatch");

// Il2CppDumper-style metadata layout (Unity 24.2+, headers without RGCTX before images) is not fully described by the
// packed Il2CppGlobalMetadataHeader above. RAII scope supplies header+version for record strides (see Il2CppDumper Metadata.cs).
//
// Must be a single thread_local across the whole DLL: `static thread_local` in this header would duplicate storage per .cpp
// and MetaLayoutUnity242Plus() would read a different instance than Il2CppMetadataLayoutScope writes — wrong method/type strides.
extern thread_local const Il2CppGlobalMetadataHeader* s_il2cppMetaLayoutHdr;
extern thread_local int32_t s_il2cppMetaLayoutVer;

struct Il2CppMetadataLayoutScope {
    const Il2CppGlobalMetadataHeader* prevHdr = nullptr;
    int32_t prevVer = 0;
    Il2CppMetadataLayoutScope(const Il2CppGlobalMetadataHeader& h, int32_t v)
        : prevHdr(s_il2cppMetaLayoutHdr), prevVer(s_il2cppMetaLayoutVer) {
        s_il2cppMetaLayoutHdr = &h;
        s_il2cppMetaLayoutVer = v;
    }
    ~Il2CppMetadataLayoutScope() {
        s_il2cppMetaLayoutHdr = prevHdr;
        s_il2cppMetaLayoutVer = prevVer;
    }
};

static uint64_t GetImageBase(const std::vector<uint8_t>& pe) {
    if (pe.size() < sizeof(IMAGE_DOS_HEADER)) return 0;
    const IMAGE_DOS_HEADER* dos = (const IMAGE_DOS_HEADER*)pe.data();
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return 0;
    uint32_t peOff = (uint32_t)dos->e_lfanew;
    if ((uint64_t)peOff + 4u + sizeof(IMAGE_FILE_HEADER) > pe.size()) return 0;
    if (*(const DWORD*)(pe.data() + peOff) != IMAGE_NT_SIGNATURE) return 0;

    const IMAGE_FILE_HEADER* fh = (const IMAGE_FILE_HEADER*)(pe.data() + peOff + 4);
    const uint8_t* opt = (const uint8_t*)(fh + 1);
    if ((size_t)(opt - pe.data()) + fh->SizeOfOptionalHeader > pe.size()) return 0;
    WORD magic = *(const WORD*)opt;
    if (magic == IMAGE_NT_OPTIONAL_HDR32_MAGIC)
        return ((const IMAGE_OPTIONAL_HEADER32*)opt)->ImageBase;
    if (magic == IMAGE_NT_OPTIONAL_HDR64_MAGIC)
        return ((const IMAGE_OPTIONAL_HEADER64*)opt)->ImageBase;
    return 0;
}

static const char* MetadataString(const std::vector<uint8_t>& metadata, const Il2CppGlobalMetadataHeader& header, int32_t index) {
    if (index < 0) return "";
    uint64_t pos = (uint64_t)header.stringOffset + (uint64_t)index;
    if (pos >= metadata.size()) return "";
    return (const char*)(metadata.data() + pos);
}

static uint32_t RvaToFileOffset(const std::vector<uint8_t>& pe, uint32_t rva) {
    if (pe.size() < sizeof(IMAGE_DOS_HEADER)) return 0;
    const IMAGE_DOS_HEADER* dos = (const IMAGE_DOS_HEADER*)pe.data();
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return 0;
    uint32_t peOff = (uint32_t)dos->e_lfanew;
    if ((uint64_t)peOff + 4u + sizeof(IMAGE_FILE_HEADER) > pe.size()) return 0;
    if (*(const DWORD*)(pe.data() + peOff) != IMAGE_NT_SIGNATURE) return 0;

    const IMAGE_FILE_HEADER* fh = (const IMAGE_FILE_HEADER*)(pe.data() + peOff + 4);
    const uint8_t* opt = (const uint8_t*)(fh + 1);
    uint16_t numSections = fh->NumberOfSections;
    uint16_t sizeOpt = fh->SizeOfOptionalHeader;
    if ((size_t)(opt - pe.data()) + sizeOpt > pe.size()) return 0;

    const IMAGE_SECTION_HEADER* sections = (const IMAGE_SECTION_HEADER*)(opt + sizeOpt);
    if ((size_t)((const uint8_t*)sections - pe.data()) + (size_t)numSections * sizeof(IMAGE_SECTION_HEADER) > pe.size())
        return 0;

    for (uint16_t i = 0; i < numSections; ++i) {
        uint32_t va = sections[i].VirtualAddress;
        uint32_t vs = sections[i].Misc.VirtualSize;
        uint32_t raw = sections[i].PointerToRawData;
        uint32_t rawSize = sections[i].SizeOfRawData;
        uint32_t maxSize = (vs > rawSize) ? vs : rawSize;
        if (rva >= va && rva < va + maxSize) return raw + (rva - va);
    }

    return 0;
}

static bool UseV24MetadataLayout(int32_t version) {
    return version <= 24;
}

static bool UseV31MethodLayout(int32_t version) {
    return version >= 31;
}

// Unity keeps metadata numeric version 24 for both pre-24.2 and 24.2+ blobs. Il2CppDumper uses stringLiteralOffset==264 as the main marker.
// Some builds differ in the header literal layout but still ship the trimmed 32-byte Il2CppMethodDefinition row; if we pick the legacy 56-byte
// struct, declaringType / parameterCount read from the wrong offsets (garbage class names like "rgetType.", thousands of fake params).
static inline bool Il2CppMetadataIsUnity242Plus(const Il2CppGlobalMetadataHeader& header, int32_t version) {
    if (version != 24) return false;
    if (header.stringLiteralOffset == 264u) return true;
    const uint32_t mc = (uint32_t)header.methodsCount;
    if (mc == 0) return false;
    constexpr uint32_t stride242 = (uint32_t)sizeof(Il2CppMethodDefinitionV242);
    constexpr uint32_t strideOld = (uint32_t)sizeof(Il2CppMethodDefinitionV24);
    const bool fits242 = (mc % stride242) == 0;
    const bool fitsOld = (mc % strideOld) == 0;
    if (fits242 && !fitsOld) return true;
    // methodsCount divisible by both strides is rare (LCM 224 bytes). Preferring 242 avoids picking legacy 56-byte
    // rows on a 32-byte table — that misreads declaringType and yields zero Explorer matches.
    if (fits242 && fitsOld) return true;
    return false;
}

// RGCTX definition pair exists in the global header only for metadata Version <= 24.1 (Il2CppDumper Version attribute Max=24.1).
static inline bool Il2CppMetadataHeaderHasRgctxPairBeforeImages(const Il2CppGlobalMetadataHeader& header, int32_t version) {
    if (version >= 25) return false;
    if (version <= 23) return true;
    return !Il2CppMetadataIsUnity242Plus(header, version);
}

static inline bool MetaLayoutUnity242Plus() {
    return s_il2cppMetaLayoutHdr && Il2CppMetadataIsUnity242Plus(*s_il2cppMetaLayoutHdr, s_il2cppMetaLayoutVer);
}

static inline bool MetadataReadImagesRegion(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    uint32_t& outImagesOffset,
    int32_t& outImagesSizeBytes
) {
    size_t pairOff = Il2CppMetadataHeaderHasRgctxPairBeforeImages(header, version) ? 176u : 168u;
    if (metadata.size() < pairOff + 8) return false;
    const uint8_t* p = metadata.data() + pairOff;
    outImagesOffset = *(const uint32_t*)p;
    outImagesSizeBytes = *(const int32_t*)(p + 4);
    return true;
}

static size_t TypeDefSizeForVersion(int32_t version) {
    if (!UseV24MetadataLayout(version)) return sizeof(Il2CppTypeDefinitionV27Plus);
    if (MetaLayoutUnity242Plus()) return sizeof(Il2CppTypeDefinitionV242);
    return sizeof(Il2CppTypeDefinitionV24);
}

static size_t MethodDefSizeForVersion(int32_t version) {
    if (UseV31MethodLayout(version)) return sizeof(Il2CppMethodDefinitionV31);
    if (!UseV24MetadataLayout(version)) return sizeof(Il2CppMethodDefinitionV27Plus);
    if (MetaLayoutUnity242Plus()) return sizeof(Il2CppMethodDefinitionV242);
    return sizeof(Il2CppMethodDefinitionV24);
}

static size_t ParameterDefSizeForVersion(int32_t version) {
    if (!UseV24MetadataLayout(version)) return sizeof(Il2CppParameterDefinitionV25Plus);
    // Unity 24.2+ drops ParameterDefinition.customAttributeIndex — layout matches Il2CppParameterDefinitionV25Plus (12 bytes).
    if (MetaLayoutUnity242Plus()) return sizeof(Il2CppParameterDefinitionV25Plus);
    return sizeof(Il2CppParameterDefinitionV24);
}

static const uint8_t* GetTypeDefAt(const std::vector<uint8_t>& metadata, const Il2CppGlobalMetadataHeader& header, int32_t version, int32_t index) {
    size_t typeSize = TypeDefSizeForVersion(version);
    uint64_t pos = (uint64_t)header.typeDefinitionsOffset + (uint64_t)index * (uint64_t)typeSize;
    if (pos + typeSize > metadata.size()) return nullptr;
    return metadata.data() + pos;
}

static uint32_t TypeDefNameIndex(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return (uint32_t)((const Il2CppTypeDefinitionV27Plus*)p)->nameIndex;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->nameIndex;
    return ((const Il2CppTypeDefinitionV24*)p)->nameIndex;
}

static uint32_t TypeDefNamespaceIndex(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return (uint32_t)((const Il2CppTypeDefinitionV27Plus*)p)->namespaceIndex;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->namespaceIndex;
    return ((const Il2CppTypeDefinitionV24*)p)->namespaceIndex;
}

static int32_t TypeDefDeclaringTypeIndex(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppTypeDefinitionV27Plus*)p)->declaringTypeIndex;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->declaringTypeIndex;
    return ((const Il2CppTypeDefinitionV24*)p)->declaringTypeIndex;
}

static int32_t TypeDefMethodStart(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppTypeDefinitionV27Plus*)p)->methodStart;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->methodStart;
    return ((const Il2CppTypeDefinitionV24*)p)->methodStart;
}

static uint16_t TypeDefMethodCount(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppTypeDefinitionV27Plus*)p)->method_count;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->method_count;
    return ((const Il2CppTypeDefinitionV24*)p)->method_count;
}

static int32_t TypeDefFieldStart(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppTypeDefinitionV27Plus*)p)->fieldStart;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->fieldStart;
    return ((const Il2CppTypeDefinitionV24*)p)->fieldStart;
}

static uint16_t TypeDefFieldCount(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppTypeDefinitionV27Plus*)p)->field_count;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->field_count;
    return ((const Il2CppTypeDefinitionV24*)p)->field_count;
}

static const uint8_t* GetMethodDefAt(const std::vector<uint8_t>& metadata, const Il2CppGlobalMetadataHeader& header, int32_t version, int32_t index) {
    size_t methodSize = MethodDefSizeForVersion(version);
    uint64_t pos = (uint64_t)header.methodsOffset + (uint64_t)index * (uint64_t)methodSize;
    if (pos + methodSize > metadata.size()) return nullptr;
    return metadata.data() + pos;
}

static uint32_t MethodDefNameIndex(const uint8_t* p, int32_t version) {
    if (UseV31MethodLayout(version)) return (uint32_t)((const Il2CppMethodDefinitionV31*)p)->nameIndex;
    if (!UseV24MetadataLayout(version)) return (uint32_t)((const Il2CppMethodDefinitionV27Plus*)p)->nameIndex;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppMethodDefinitionV242*)p)->nameIndex;
    return ((const Il2CppMethodDefinitionV24*)p)->nameIndex;
}

static uint16_t MethodDefParamCount(const uint8_t* p, int32_t version) {
    if (UseV31MethodLayout(version)) return ((const Il2CppMethodDefinitionV31*)p)->parameterCount;
    if (!UseV24MetadataLayout(version)) return ((const Il2CppMethodDefinitionV27Plus*)p)->parameterCount;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppMethodDefinitionV242*)p)->parameterCount;
    return ((const Il2CppMethodDefinitionV24*)p)->parameterCount;
}

static int32_t MethodDefParameterStart(const uint8_t* p, int32_t version) {
    if (UseV31MethodLayout(version)) return ((const Il2CppMethodDefinitionV31*)p)->parameterStart;
    if (!UseV24MetadataLayout(version)) return ((const Il2CppMethodDefinitionV27Plus*)p)->parameterStart;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppMethodDefinitionV242*)p)->parameterStart;
    return ((const Il2CppMethodDefinitionV24*)p)->parameterStart;
}

static uint16_t MethodDefFlags(const uint8_t* p, int32_t version) {
    if (UseV31MethodLayout(version)) return ((const Il2CppMethodDefinitionV31*)p)->flags;
    if (!UseV24MetadataLayout(version)) return ((const Il2CppMethodDefinitionV27Plus*)p)->flags;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppMethodDefinitionV242*)p)->flags;
    return ((const Il2CppMethodDefinitionV24*)p)->flags;
}

static const uint8_t* GetParameterDefAt(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    int32_t parameterIndex
) {
    if (parameterIndex < 0) return nullptr;
    size_t ps = ParameterDefSizeForVersion(version);
    if (header.parametersCount <= 0 || (uint64_t)header.parametersOffset + (uint64_t)header.parametersCount > metadata.size())
        return nullptr;
    int32_t paramSlots = header.parametersCount / (int32_t)ps;
    if (parameterIndex >= paramSlots) return nullptr;
    uint64_t pos = (uint64_t)header.parametersOffset + (uint64_t)parameterIndex * ps;
    if (pos + ps > metadata.size()) return nullptr;
    return metadata.data() + pos;
}

struct Il2CppFieldDefinitionV24 {
    int32_t nameIndex;
    int32_t typeIndex;
    uint32_t token;
};

static const uint8_t* GetFieldDefAt(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t fieldIndex
) {
    if (fieldIndex < 0) return nullptr;
    const size_t fs = sizeof(Il2CppFieldDefinitionV24);
    if (header.fieldsCount <= 0 || (uint64_t)header.fieldsOffset + (uint64_t)header.fieldsCount > metadata.size())
        return nullptr;
    int32_t fieldSlots = header.fieldsCount / (int32_t)fs;
    if (fieldIndex >= fieldSlots) return nullptr;
    uint64_t pos = (uint64_t)header.fieldsOffset + (uint64_t)fieldIndex * fs;
    if (pos + fs > metadata.size()) return nullptr;
    return metadata.data() + pos;
}

static uint32_t FieldDefNameIndex(const uint8_t* p) {
    return ((const Il2CppFieldDefinitionV24*)p)->nameIndex;
}

static int32_t FieldDefTypeIndex(const uint8_t* p) {
    return ((const Il2CppFieldDefinitionV24*)p)->typeIndex;
}

static uint32_t ParameterDefNameIndex(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppParameterDefinitionV25Plus*)p)->nameIndex;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppParameterDefinitionV25Plus*)p)->nameIndex;
    return ((const Il2CppParameterDefinitionV24*)p)->nameIndex;
}

static std::string SanitizeHookParamIdentifier(const char* raw, int fallbackIndex) {
    char buf[32];
    if (!raw || !raw[0]) {
        snprintf(buf, sizeof(buf), "p%d", fallbackIndex);
        return std::string(buf);
    }
    std::string out;
    out.reserve(strlen(raw));
    for (const unsigned char* s = (const unsigned char*)raw; *s; ++s) {
        unsigned char c = *s;
        if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_')
            out.push_back((char)c);
        else
            out.push_back('_');
    }
    while (!out.empty() && out[0] == '_') out.erase(out.begin());
    if (out.empty() || (out[0] >= '0' && out[0] <= '9')) {
        snprintf(buf, sizeof(buf), "p%d", fallbackIndex);
        return std::string(buf);
    }
    return out;
}

// Il2CPP hook-style list: optional __this, DWORD* per metadata param, trailing DWORD* method (MethodInfo*).
static std::string BuildHookStyleParamListFromMethodDef(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    const uint8_t* m
) {
    const uint16_t METHOD_ATTRIBUTE_STATIC = 0x0010;
    bool isStatic = (MethodDefFlags(m, version) & METHOD_ATTRIBUTE_STATIC) != 0;
    uint16_t pc = MethodDefParamCount(m, version);
    int32_t pstart = MethodDefParameterStart(m, version);

    std::string s = "(";
    bool first = true;
    auto appendPart = [&](const std::string& part) {
        if (!first) s += ", ";
        s += part;
        first = false;
    };

    if (!isStatic)
        appendPart("DWORD* __this");

    bool paramsOk = (pstart >= 0);
    if (paramsOk) {
        for (uint16_t i = 0; i < pc; ++i) {
            const uint8_t* pd = GetParameterDefAt(metadata, header, version, pstart + (int32_t)i);
            if (!pd) {
                paramsOk = false;
                break;
            }
            uint32_t ni = ParameterDefNameIndex(pd, version);
            const char* pname = MetadataString(metadata, header, (int32_t)ni);
            std::string id = SanitizeHookParamIdentifier(pname, (int)i);
            if (id == "method")
                id = "methodArg";
            appendPart("DWORD* " + id);
        }
    }
    if (!paramsOk) {
        s = "(";
        first = true;
        if (!isStatic) {
            appendPart("DWORD* __this");
        }
        for (uint16_t i = 0; i < pc; ++i) {
            char buf[16];
            snprintf(buf, sizeof(buf), "p%u", (unsigned)i);
            appendPart(std::string("DWORD* ") + buf);
        }
    }

    appendPart("DWORD* method");
    s += ")";
    return s;
}

static int32_t TypeDefByvalTypeIndex(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppTypeDefinitionV27Plus*)p)->byvalTypeIndex;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppTypeDefinitionV242*)p)->byvalTypeIndex;
    return ((const Il2CppTypeDefinitionV24*)p)->byvalTypeIndex;
}

static int32_t MethodDefReturnTypeIndex(const uint8_t* m, int32_t version) {
    if (UseV31MethodLayout(version)) return ((const Il2CppMethodDefinitionV31*)m)->returnType;
    if (!UseV24MetadataLayout(version)) return ((const Il2CppMethodDefinitionV27Plus*)m)->returnType;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppMethodDefinitionV242*)m)->returnType;
    return ((const Il2CppMethodDefinitionV24*)m)->returnType;
}

static int32_t ParameterDefTypeIndex(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return ((const Il2CppParameterDefinitionV25Plus*)p)->typeIndex;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppParameterDefinitionV25Plus*)p)->typeIndex;
    return ((const Il2CppParameterDefinitionV24*)p)->typeIndex;
}

// Il2Cpp corlib type codes (subset).
enum Il2CppMetadataTypeKind : uint8_t {
    IL2CPP_TYPE_END = 0x00,
    IL2CPP_TYPE_VOID = 0x01,
    IL2CPP_TYPE_BOOLEAN = 0x02,
    IL2CPP_TYPE_CHAR = 0x03,
    IL2CPP_TYPE_I1 = 0x04,
    IL2CPP_TYPE_U1 = 0x05,
    IL2CPP_TYPE_I2 = 0x06,
    IL2CPP_TYPE_U2 = 0x07,
    IL2CPP_TYPE_I4 = 0x08,
    IL2CPP_TYPE_U4 = 0x09,
    IL2CPP_TYPE_I8 = 0x0a,
    IL2CPP_TYPE_U8 = 0x0b,
    IL2CPP_TYPE_R4 = 0x0c,
    IL2CPP_TYPE_R8 = 0x0d,
    IL2CPP_TYPE_STRING = 0x0e,
    IL2CPP_TYPE_PTR = 0x0f,
    IL2CPP_TYPE_BYREF = 0x10,
    IL2CPP_TYPE_VALUETYPE = 0x11,
    IL2CPP_TYPE_CLASS = 0x12,
    IL2CPP_TYPE_VAR = 0x13,
    IL2CPP_TYPE_ARRAY = 0x14,
    IL2CPP_TYPE_GENERICINST = 0x15,
    IL2CPP_TYPE_TYPEDBYREF = 0x16,
    IL2CPP_TYPE_I = 0x18,
    IL2CPP_TYPE_U = 0x19,
    IL2CPP_TYPE_FNPTR = 0x1b,
    IL2CPP_TYPE_OBJECT = 0x1c,
    IL2CPP_TYPE_SZARRAY = 0x1d,
    IL2CPP_TYPE_MVAR = 0x1e,
    IL2CPP_TYPE_INTERNAL = 0x21,
};

// Dot-separated type name including nested types (Il2CppDumper / C# style). Requires valid typeDefCount for bounds checks.
static std::string QualifiedTypeDefinitionName(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    int32_t typeDefIndex,
    int32_t typeDefCount
) {
    if (typeDefIndex < 0 || typeDefCount <= 0 || typeDefIndex >= typeDefCount) return "?";

    std::vector<std::string> innermostToOuter;
    const char* outerNamespace = nullptr;
    int32_t cur = typeDefIndex;

    for (int guard = 0; guard < 128; ++guard) {
        const uint8_t* td = GetTypeDefAt(metadata, header, version, cur);
        if (!td) return "?";
        const char* cn = MetadataString(metadata, header, (int32_t)TypeDefNameIndex(td, version));
        if (!cn) cn = "";
        innermostToOuter.push_back(cn);

        int32_t decl = TypeDefDeclaringTypeIndex(td, version);
        if (decl < 0 || decl >= typeDefCount) {
            outerNamespace = MetadataString(metadata, header, (int32_t)TypeDefNamespaceIndex(td, version));
            break;
        }
        cur = decl;
    }

    if (innermostToOuter.empty()) return "?";

    std::string tail;
    for (auto it = innermostToOuter.rbegin(); it != innermostToOuter.rend(); ++it) {
        if (!tail.empty()) tail += ".";
        tail += *it;
    }
    if (outerNamespace && outerNamespace[0]) return std::string(outerNamespace) + "." + tail;
    return tail;
}

static void ReadIl2CppMetadataTypeRaw(
    const std::vector<uint8_t>& metadata,
    uint32_t tableOff,
    int32_t typeIndex,
    uint32_t& outDatapoint,
    uint32_t& outBits,
    uint8_t& outKind
) {
    outDatapoint = 0;
    outBits = 0;
    outKind = IL2CPP_TYPE_END;
    if (typeIndex < 0) return;
    uint64_t pos = (uint64_t)tableOff + (uint64_t)typeIndex * 8u;
    if (pos + 8 > metadata.size()) return;
    const uint8_t* p = metadata.data() + pos;
    outDatapoint = *(const uint32_t*)p;
    outBits = *(const uint32_t*)(p + 4);
    outKind = (uint8_t)(outBits & 0xFFu);
}

static int ScoreIl2CppTypesTableCandidate(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    uint32_t tableOff,
    int32_t numTypes,
    int32_t typeDefCount
) {
    if (numTypes <= 0 || typeDefCount <= 0) return 0;
    if ((uint64_t)tableOff + (uint64_t)numTypes * 8u > metadata.size()) return 0;
    int score = 0;
    const int step = typeDefCount > 128 ? (typeDefCount / 64) : 1;
    for (int32_t k = 0; k < typeDefCount; k += step) {
        const uint8_t* td = GetTypeDefAt(metadata, header, version, k);
        if (!td) continue;
        int32_t bi = TypeDefByvalTypeIndex(td, version);
        if (bi < 0 || bi >= numTypes) continue;
        uint32_t dp = 0, bits = 0;
        uint8_t kind = 0;
        ReadIl2CppMetadataTypeRaw(metadata, tableOff, bi, dp, bits, kind);
        if (kind == IL2CPP_TYPE_END) continue;
        if (kind > IL2CPP_TYPE_MVAR && kind != IL2CPP_TYPE_INTERNAL) continue;
        score += 1;
        if ((kind == IL2CPP_TYPE_CLASS || kind == IL2CPP_TYPE_VALUETYPE) && (int32_t)dp == k)
            score += 3;
    }
    return score;
}

static int32_t ComputeMaxMetadataTypeIndex(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version
) {
    Il2CppMetadataLayoutScope metaScope(header, version);
    int32_t maxIdx = 0;
    int32_t typeDefCount = header.typeDefinitionsCount / (int32_t)TypeDefSizeForVersion(version);
    for (int32_t i = 0; i < typeDefCount; ++i) {
        const uint8_t* td = GetTypeDefAt(metadata, header, version, i);
        if (!td) continue;
        int32_t b = TypeDefByvalTypeIndex(td, version);
        if (b > maxIdx) maxIdx = b;
    }
    int32_t methodCount = header.methodsCount / (int32_t)MethodDefSizeForVersion(version);
    for (int32_t mi = 0; mi < methodCount; ++mi) {
        const uint8_t* m = GetMethodDefAt(metadata, header, version, mi);
        if (!m) continue;
        int32_t rt = MethodDefReturnTypeIndex(m, version);
        if (rt > maxIdx) maxIdx = rt;
    }
    size_t psz = ParameterDefSizeForVersion(version);
    if (header.parametersCount > 0 && psz > 0) {
        int32_t nparam = header.parametersCount / (int32_t)psz;
        for (int32_t pi = 0; pi < nparam; ++pi) {
            const uint8_t* pd = GetParameterDefAt(metadata, header, version, pi);
            if (!pd) continue;
            int32_t ti = ParameterDefTypeIndex(pd, version);
            if (ti > maxIdx) maxIdx = ti;
        }
    }
    const size_t fsz = sizeof(Il2CppFieldDefinitionV24);
    if (header.fieldsCount > 0 && fsz > 0) {
        const int32_t nfield = header.fieldsCount / (int32_t)fsz;
        for (int32_t fi = 0; fi < nfield; ++fi) {
            const uint8_t* fd = GetFieldDefAt(metadata, header, fi);
            if (!fd) continue;
            const int32_t ti = FieldDefTypeIndex(fd);
            if (ti > maxIdx) maxIdx = ti;
        }
    }
    return maxIdx;
}

struct MetadataIl2CppTypesLookup {
    uint64_t cacheKey = 0;
    uint32_t tableOffset = 0;
    int32_t numTypes = 0;
};

static MetadataIl2CppTypesLookup g_metadataTypesLookup;

static uint64_t MetadataQuickKey(const std::vector<uint8_t>& metadata, int32_t version) {
    uint64_t k = (uint64_t)metadata.size() ^ ((uint64_t)(uint32_t)version << 32);
    for (size_t i = 0; i < metadata.size() && i < 32; ++i)
        k = k * 1315423911u + metadata[i];
    return k;
}

static void ResolveMetadataIl2CppTypesTable(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    uint32_t& outTableOff,
    int32_t& outNumTypes
) {
    Il2CppMetadataLayoutScope metaScope(header, version);
    outTableOff = 0;
    outNumTypes = 0;
    uint64_t key = MetadataQuickKey(metadata, version);
    if (g_metadataTypesLookup.cacheKey == key && g_metadataTypesLookup.numTypes > 0) {
        outTableOff = g_metadataTypesLookup.tableOffset;
        outNumTypes = g_metadataTypesLookup.numTypes;
        return;
    }

    int32_t typeDefCount = header.typeDefinitionsCount / (int32_t)TypeDefSizeForVersion(version);
    int32_t maxIdx = ComputeMaxMetadataTypeIndex(metadata, header, version);
    if (maxIdx < 0 || typeDefCount <= 0) {
        g_metadataTypesLookup = { key, 0, 0 };
        return;
    }
    int32_t numTypes = maxIdx + 1;
    if (numTypes > 2000000) {
        g_metadataTypesLookup = { key, 0, 0 };
        return;
    }

    std::vector<uint32_t> candidates;
    candidates.reserve(128);
    const uint8_t* hb = (const uint8_t*)&header;
    for (size_t i = 0; i + 4 <= sizeof(header); i += 4) {
        uint32_t v = *(const uint32_t*)(hb + i);
        if (v < sizeof(header) || (uint64_t)v + (uint64_t)numTypes * 8u > metadata.size()) continue;
        candidates.push_back(v);
    }
    std::sort(candidates.begin(), candidates.end());
    candidates.erase(std::unique(candidates.begin(), candidates.end()), candidates.end());

    int bestScore = 0;
    uint32_t bestOff = 0;
    for (uint32_t O : candidates) {
        if ((O % 4u) != 0) continue;
        int sc = ScoreIl2CppTypesTableCandidate(metadata, header, version, O, numTypes, typeDefCount);
        if (sc > bestScore) {
            bestScore = sc;
            bestOff = O;
        }
    }

    // ScoreIl2CppTypesTableCandidate samples typeDefs with a stride, so score scale is
    // bounded mostly by sample count (usually ~64), not by total typeDefCount.
    // If we tie the threshold to full typeDefCount, large games reject valid tables
    // and explorer return types degrade to "?".
    const int sampleStep = typeDefCount > 128 ? (typeDefCount / 64) : 1;
    const int sampleCount = sampleStep > 0 ? ((typeDefCount + sampleStep - 1) / sampleStep) : typeDefCount;
    const int minWant = (std::max)(5, sampleCount / 4);
    if (bestScore >= minWant && bestOff != 0) {
        outTableOff = bestOff;
        outNumTypes = numTypes;
    }

    g_metadataTypesLookup.cacheKey = key;
    g_metadataTypesLookup.tableOffset = outTableOff;
    g_metadataTypesLookup.numTypes = outNumTypes;
}

static std::string Il2CppMetadataTypeIndexToString(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    uint32_t tableOff,
    int32_t numTypes,
    int32_t typeDefCount,
    int32_t typeIndex,
    int depth
) {
    if (depth > 10 || typeIndex < 0 || (numTypes > 0 && typeIndex >= numTypes))
        return "?";
    if (tableOff == 0 || numTypes <= 0) return "?";

    Il2CppMetadataLayoutScope metaScope(header, version);

    uint32_t dp = 0, bits = 0;
    uint8_t kind = 0;
    ReadIl2CppMetadataTypeRaw(metadata, tableOff, typeIndex, dp, bits, kind);

    switch (kind) {
    case IL2CPP_TYPE_VOID: return "void";
    case IL2CPP_TYPE_BOOLEAN: return "bool";
    case IL2CPP_TYPE_CHAR: return "char";
    case IL2CPP_TYPE_I1: return "sbyte";
    case IL2CPP_TYPE_U1: return "byte";
    case IL2CPP_TYPE_I2: return "short";
    case IL2CPP_TYPE_U2: return "ushort";
    case IL2CPP_TYPE_I4: return "int";
    case IL2CPP_TYPE_U4: return "uint";
    case IL2CPP_TYPE_I8: return "long";
    case IL2CPP_TYPE_U8: return "ulong";
    case IL2CPP_TYPE_R4: return "float";
    case IL2CPP_TYPE_R8: return "double";
    case IL2CPP_TYPE_STRING: return "string";
    case IL2CPP_TYPE_I: return "nint";
    case IL2CPP_TYPE_U: return "nuint";
    case IL2CPP_TYPE_OBJECT: return "object";
    case IL2CPP_TYPE_TYPEDBYREF: return "typedref";
    case IL2CPP_TYPE_CLASS:
    case IL2CPP_TYPE_VALUETYPE:
        if ((int32_t)dp >= 0 && (int32_t)dp < typeDefCount)
            return QualifiedTypeDefinitionName(metadata, header, version, (int32_t)dp, typeDefCount);
        return "object";
    case IL2CPP_TYPE_PTR:
        return Il2CppMetadataTypeIndexToString(metadata, header, version, tableOff, numTypes, typeDefCount, (int32_t)dp, depth + 1) + "*";
    case IL2CPP_TYPE_BYREF:
        return Il2CppMetadataTypeIndexToString(metadata, header, version, tableOff, numTypes, typeDefCount, (int32_t)dp, depth + 1) + "&";
    case IL2CPP_TYPE_SZARRAY:
        return Il2CppMetadataTypeIndexToString(metadata, header, version, tableOff, numTypes, typeDefCount, (int32_t)dp, depth + 1) + "[]";
    case IL2CPP_TYPE_VAR:
    case IL2CPP_TYPE_MVAR:
        return "T";
    case IL2CPP_TYPE_ARRAY:
        return "Array";
    case IL2CPP_TYPE_GENERICINST:
        return "object";
    case IL2CPP_TYPE_FNPTR:
        return "fnptr";
    default:
        return "?";
    }
}

static int32_t MethodDefDeclaringType(const uint8_t* p, int32_t version) {
    if (UseV31MethodLayout(version)) return ((const Il2CppMethodDefinitionV31*)p)->declaringType;
    if (!UseV24MetadataLayout(version)) return ((const Il2CppMethodDefinitionV27Plus*)p)->declaringType;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppMethodDefinitionV242*)p)->declaringType;
    return ((const Il2CppMethodDefinitionV24*)p)->declaringType;
}

static int32_t MethodDefMethodIndex(const uint8_t* p, int32_t version) {
    if (!UseV24MetadataLayout(version)) return -1;
    if (MetaLayoutUnity242Plus()) return -1;
    return ((const Il2CppMethodDefinitionV24*)p)->methodIndex;
}

static uint32_t MethodDefToken(const uint8_t* p, int32_t version) {
    if (UseV31MethodLayout(version)) return ((const Il2CppMethodDefinitionV31*)p)->token;
    if (!UseV24MetadataLayout(version)) return ((const Il2CppMethodDefinitionV27Plus*)p)->token;
    if (MetaLayoutUnity242Plus()) return ((const Il2CppMethodDefinitionV242*)p)->token;
    return ((const Il2CppMethodDefinitionV24*)p)->token;
}

struct PeSectionRange {
    uint32_t va;
    uint32_t size;
    uint32_t raw;
    uint32_t rawSize;
    uint32_t characteristics;
};

// IL2CPP PE32 uses 32-bit pointers in code-gen tables; PE32+ uses 64-bit.
static inline int Il2CppPointerSizeBytes(uint16_t machine) {
    if (machine == IMAGE_FILE_MACHINE_I386) return 4;
    return 8;
}

static inline uint64_t ReadPePointer(const std::vector<uint8_t>& pe, uint64_t rawOff, int ptrBytes) {
    if (rawOff + (uint64_t)ptrBytes > (uint64_t)pe.size()) return 0;
    if (ptrBytes == 4) return *(const uint32_t*)(pe.data() + rawOff);
    return *(const uint64_t*)(pe.data() + rawOff);
}

// Il2CppCodeGenModule: moduleName (ptr), methodPointerCount (u32), padding to ptr alignment, methodPointers (ptr).
static inline size_t Il2CppCodeGenModuleMethodPtrTableRawOffset(int ptrBytes) {
    return (size_t)(ptrBytes == 4 ? 8u : 16u);
}

static inline size_t Il2CppCodeGenModuleRecordMinSize(int ptrBytes) {
    return Il2CppCodeGenModuleMethodPtrTableRawOffset(ptrBytes) + (size_t)ptrBytes;
}

static bool GetPeSections(
    const std::vector<uint8_t>& pe,
    std::vector<PeSectionRange>& outSections,
    uint64_t& outImageBase,
    uint32_t& outImageSize,
    uint16_t& outMachine
) {
    outSections.clear();
    outImageBase = 0;
    outImageSize = 0;
    outMachine = 0;

    if (pe.size() < sizeof(IMAGE_DOS_HEADER)) return false;
    const IMAGE_DOS_HEADER* dos = (const IMAGE_DOS_HEADER*)pe.data();
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return false;

    uint32_t peOff = (uint32_t)dos->e_lfanew;
    if ((uint64_t)peOff + 4u + sizeof(IMAGE_FILE_HEADER) > pe.size()) return false;
    if (*(const DWORD*)(pe.data() + peOff) != IMAGE_NT_SIGNATURE) return false;

    const IMAGE_FILE_HEADER* fh = (const IMAGE_FILE_HEADER*)(pe.data() + peOff + 4);
    outMachine = fh->Machine;
    uint16_t numSections = fh->NumberOfSections;
    uint16_t sizeOpt = fh->SizeOfOptionalHeader;

    const uint8_t* opt = (const uint8_t*)(fh + 1);
    if ((size_t)(opt - pe.data()) + (size_t)sizeOpt > pe.size()) return false;
    if (sizeOpt < sizeof(IMAGE_OPTIONAL_HEADER32)) return false;

    WORD magic = *(const WORD*)opt;
    if (magic == IMAGE_NT_OPTIONAL_HDR32_MAGIC) {
        const IMAGE_OPTIONAL_HEADER32* oh = (const IMAGE_OPTIONAL_HEADER32*)opt;
        outImageBase = oh->ImageBase;
        outImageSize = oh->SizeOfImage;
    } else if (magic == IMAGE_NT_OPTIONAL_HDR64_MAGIC) {
        const IMAGE_OPTIONAL_HEADER64* oh = (const IMAGE_OPTIONAL_HEADER64*)opt;
        outImageBase = oh->ImageBase;
        outImageSize = oh->SizeOfImage;
    } else {
        return false;
    }

    const IMAGE_SECTION_HEADER* sections = (const IMAGE_SECTION_HEADER*)(opt + sizeOpt);
    if ((size_t)((const uint8_t*)sections - pe.data()) + (size_t)numSections * sizeof(IMAGE_SECTION_HEADER) > pe.size()) return false;

    outSections.reserve(numSections);
    for (uint16_t i = 0; i < numSections; ++i) {
        PeSectionRange s{};
        s.va = sections[i].VirtualAddress;
        s.size = sections[i].Misc.VirtualSize ? sections[i].Misc.VirtualSize : sections[i].SizeOfRawData;
        s.raw = sections[i].PointerToRawData;
        s.rawSize = sections[i].SizeOfRawData;
        s.characteristics = sections[i].Characteristics;
        outSections.push_back(s);
    }

    return true;
}

// Lightweight PE machine read (no section enumeration) — used for Il2CPP pointer width without loading sections twice.
static bool ReadPeMachineFromPeBytes(const std::vector<uint8_t>& pe, uint16_t& outMachine) {
    outMachine = 0;
    if (pe.size() < sizeof(IMAGE_DOS_HEADER)) return false;
    const IMAGE_DOS_HEADER* dos = (const IMAGE_DOS_HEADER*)pe.data();
    if (dos->e_magic != IMAGE_DOS_SIGNATURE) return false;
    uint32_t peOff = (uint32_t)dos->e_lfanew;
    if ((uint64_t)peOff + 4u + sizeof(IMAGE_FILE_HEADER) > pe.size()) return false;
    if (*(const DWORD*)(pe.data() + peOff) != IMAGE_NT_SIGNATURE) return false;
    const IMAGE_FILE_HEADER* fh = (const IMAGE_FILE_HEADER*)(pe.data() + peOff + 4);
    outMachine = fh->Machine;
    return fh->Machine != 0;
}

static std::string GetImageNameForTypeIndex(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    int32_t typeIndex
) {
    uint32_t imagesOffset = 0;
    int32_t imagesSizeBytes = 0;
    if (!MetadataReadImagesRegion(metadata, header, version, imagesOffset, imagesSizeBytes)) return {};
    if (imagesOffset <= 0 || imagesSizeBytes <= 0) return {};
    int32_t imageCount = imagesSizeBytes / (int32_t)sizeof(Il2CppImageDefinitionV24);
    if (imageCount <= 0) return {};
    if ((uint64_t)imagesOffset + (uint64_t)imagesSizeBytes > metadata.size()) return {};

    const Il2CppImageDefinitionV24* images = (const Il2CppImageDefinitionV24*)(metadata.data() + imagesOffset);
    for (int32_t i = 0; i < imageCount; ++i) {
        int32_t start = images[i].typeStart;
        uint32_t count = images[i].typeCount;
        if (start < 0) continue;
        if (typeIndex >= start && (uint32_t)(typeIndex - start) < count) {
            return std::string(MetadataString(metadata, header, (int32_t)images[i].nameIndex));
        }
    }
    return {};
}

static bool IsExecutableRva(uint32_t rva, const std::vector<PeSectionRange>& sections) {
    for (const auto& s : sections) {
        if ((s.characteristics & IMAGE_SCN_MEM_EXECUTE) == 0) continue;
        if (rva >= s.va && rva < s.va + s.size) return true;
    }
    return false;
}

static bool IsPointerInSectionVa(uint64_t va, const std::vector<PeSectionRange>& sections, uint64_t imageBase) {
    if (va <= imageBase) return false;
    uint32_t rva = (uint32_t)(va - imageBase);
    for (const auto& s : sections) {
        if (rva >= s.va && rva < s.va + s.size) return true;
    }
    return false;
}

static bool ReadAsciiZAtVa(
    const std::vector<uint8_t>& pe,
    uint64_t imageBase,
    uint64_t va,
    std::string& out
) {
    out.clear();
    if (va <= imageBase) return false;
    uint32_t rva = (uint32_t)(va - imageBase);
    uint32_t raw = RvaToFileOffset(pe, rva);
    if (raw == 0 || raw >= pe.size()) return false;
    for (uint32_t i = raw; i < pe.size() && out.size() < 260; ++i) {
        char c = (char)pe[i];
        if (c == '\0') return !out.empty();
        if ((unsigned char)c < 0x20 || (unsigned char)c > 0x7E) return false;
        out.push_back(c);
    }
    return false;
}

static std::string NormalizeModuleName(const std::string& name) {
    std::string out;
    out.reserve(name.size());
    for (char c : name) {
        if (c == '\\' || c == '/') continue;
        out.push_back((char)tolower((unsigned char)c));
    }
    if (out.size() >= 4 && out.substr(out.size() - 4) == ".dll") {
        out.resize(out.size() - 4);
    }
    return out;
}

static bool LooksLikeSystemType(const char* namespaze, const char* className) {
    if (!namespaze) namespaze = "";
    if (!className) className = "";
    if (strncmp(namespaze, "System", 6) == 0) return true;
    if (strncmp(namespaze, "Unity", 5) == 0) return true;
    if (strncmp(className, "System.", 7) == 0) return true;
    return false;
}

static bool FindCodeGenModulesArray(
    const std::vector<uint8_t>& pe,
    uint64_t imageBase,
    const std::vector<PeSectionRange>& sections,
    uint32_t expectedImageCount,
    int ptrBytes,
    uint64_t& outModulesArrayVa,
    uint64_t& outModulesCount
) {
    outModulesArrayVa = 0;
    outModulesCount = 0;
    if (ptrBytes != 4 && ptrBytes != 8) ptrBytes = 8;

    const size_t moduleMin = Il2CppCodeGenModuleRecordMinSize(ptrBytes);

    for (const auto& s : sections) {
        bool isData = (s.characteristics & IMAGE_SCN_CNT_INITIALIZED_DATA) != 0;
        if (!isData || (s.characteristics & IMAGE_SCN_MEM_EXECUTE)) continue;
        if (s.raw == 0 || s.rawSize < (uint32_t)(ptrBytes * 4)) continue;

        uint32_t begin = s.raw;
        uint32_t end = s.raw + s.rawSize;
        const uint32_t pairSpan = (uint32_t)(ptrBytes * 2);
        for (uint32_t off = begin; off + pairSpan <= end; off += (uint32_t)ptrBytes) {
            uint64_t maybeCount = ReadPePointer(pe, off, ptrBytes);
            if (maybeCount == 0 || maybeCount > 4096) continue;

            uint64_t maybeArrayVa = ReadPePointer(pe, (size_t)off + (size_t)ptrBytes, ptrBytes);
            if (!IsPointerInSectionVa(maybeArrayVa, sections, imageBase)) continue;

            uint32_t arrRva = (uint32_t)(maybeArrayVa - imageBase);
            uint32_t arrRaw = RvaToFileOffset(pe, arrRva);
            if (arrRaw == 0 || arrRaw + (uint32_t)ptrBytes > pe.size()) continue;

            uint64_t module0Va = ReadPePointer(pe, arrRaw, ptrBytes);
            if (!IsPointerInSectionVa(module0Va, sections, imageBase)) continue;

            uint32_t module0Rva = (uint32_t)(module0Va - imageBase);
            uint32_t module0Raw = RvaToFileOffset(pe, module0Rva);
            if (module0Raw == 0 || (size_t)module0Raw + moduleMin > pe.size()) continue;

            uint64_t moduleNameVa = ReadPePointer(pe, module0Raw, ptrBytes);
            uint32_t methodPtrOff = (uint32_t)Il2CppCodeGenModuleMethodPtrTableRawOffset(ptrBytes);
            if ((size_t)module0Raw + methodPtrOff + (size_t)ptrBytes > pe.size()) continue;
            uint32_t methodCount = *(const uint32_t*)(pe.data() + module0Raw + (size_t)ptrBytes);
            uint64_t methodPtrsVa = ReadPePointer(pe, (size_t)module0Raw + methodPtrOff, ptrBytes);
            if (methodCount == 0 || methodCount > 2000000) continue;
            if (!IsPointerInSectionVa(methodPtrsVa, sections, imageBase)) continue;

            std::string moduleName;
            if (!ReadAsciiZAtVa(pe, imageBase, moduleNameVa, moduleName)) continue;
            if (moduleName.find(".dll") == std::string::npos) continue;

            int score = 0;
            if (expectedImageCount > 0) {
                uint64_t diff = maybeCount > expectedImageCount ? (maybeCount - expectedImageCount) : (expectedImageCount - maybeCount);
                if (diff == 0) score += 5;
                else if (diff <= 2) score += 3;
                else if (diff <= 8) score += 1;
            }

            uint64_t sample = maybeCount < 4 ? maybeCount : 4;
            int validModules = 0;
            for (uint64_t i = 0; i < sample; ++i) {
                uint64_t modVa = ReadPePointer(pe, (size_t)arrRaw + i * (size_t)ptrBytes, ptrBytes);
                if (!IsPointerInSectionVa(modVa, sections, imageBase)) continue;
                uint32_t modRaw = RvaToFileOffset(pe, (uint32_t)(modVa - imageBase));
                if (modRaw == 0 || (size_t)modRaw + moduleMin > pe.size()) continue;
                uint64_t modNameVa = ReadPePointer(pe, modRaw, ptrBytes);
                std::string mn;
                if (!ReadAsciiZAtVa(pe, imageBase, modNameVa, mn)) continue;
                if (mn.find(".dll") == std::string::npos) continue;
                validModules++;
            }
            score += validModules;
            if (score < 2) continue;

            outModulesArrayVa = maybeArrayVa;
            outModulesCount = maybeCount;
            return true;
        }
    }

    return false;
}

static void FindPointerReferencesInDataSections(
    const std::vector<uint8_t>& pe,
    uint64_t value,
    int ptrBytes,
    const std::vector<PeSectionRange>& sections,
    uint64_t imageBase,
    std::vector<uint64_t>& outRefsVa
) {
    outRefsVa.clear();
    if (ptrBytes != 4 && ptrBytes != 8) ptrBytes = 8;
    const size_t step = (size_t)ptrBytes;
    for (const auto& s : sections) {
        bool isData = (s.characteristics & IMAGE_SCN_CNT_INITIALIZED_DATA) != 0;
        if (!isData || (s.characteristics & IMAGE_SCN_MEM_EXECUTE)) continue;
        if (s.raw == 0 || s.rawSize < (uint32_t)ptrBytes) continue;
        uint32_t begin = s.raw;
        uint32_t end = s.raw + s.rawSize;
        for (uint32_t off = begin; off + step <= end; off += (uint32_t)step) {
            uint64_t v = ReadPePointer(pe, off, ptrBytes);
            if (v == value) {
                uint64_t va = imageBase + s.va + (off - s.raw);
                outRefsVa.push_back(va);
            }
        }
    }
}

static bool FindCodeRegistrationByMscorlib(
    const std::vector<uint8_t>& pe,
    const std::vector<PeSectionRange>& sections,
    uint64_t imageBase,
    uint32_t imageCount,
    int32_t metadataVersion,
    int ptrBytes,
    uint64_t& outCodeRegVa
) {
    outCodeRegVa = 0;
    if (ptrBytes != 4 && ptrBytes != 8) ptrBytes = 8;

    const char marker[] = "mscorlib.dll";
    const size_t markerLen = sizeof(marker);

    for (const auto& sec : sections) {
        bool isExec = (sec.characteristics & IMAGE_SCN_MEM_EXECUTE) != 0;
        bool isData = (sec.characteristics & IMAGE_SCN_CNT_INITIALIZED_DATA) != 0;
        if (!isExec && !isData) continue;
        if (sec.raw == 0 || sec.rawSize < markerLen) continue;

        uint32_t begin = sec.raw;
        uint32_t end = sec.raw + sec.rawSize;
        for (uint32_t off = begin; off + markerLen <= end; ++off) {
            if (memcmp(pe.data() + off, marker, markerLen) != 0) continue;
            uint64_t dllVa = imageBase + sec.va + (off - sec.raw);

            std::vector<uint64_t> refs1;
            FindPointerReferencesInDataSections(pe, dllVa, ptrBytes, sections, imageBase, refs1);
            for (uint64_t r1 : refs1) {
                std::vector<uint64_t> refs2;
                FindPointerReferencesInDataSections(pe, r1, ptrBytes, sections, imageBase, refs2);
                for (uint64_t r2 : refs2) {
                    for (uint32_t i = 0; i < imageCount; ++i) {
                        uint64_t want = r2 - (uint64_t)i * (uint64_t)ptrBytes;
                        std::vector<uint64_t> refs3;
                        FindPointerReferencesInDataSections(pe, want, ptrBytes, sections, imageBase, refs3);
                        for (uint64_t r3 : refs3) {
                            uint64_t countFieldVa = r3 - (uint64_t)ptrBytes;
                            if (!IsPointerInSectionVa(countFieldVa, sections, imageBase)) continue;
                            uint32_t countRaw = RvaToFileOffset(pe, (uint32_t)(countFieldVa - imageBase));
                            if (countRaw == 0 || countRaw + (uint32_t)ptrBytes > pe.size()) continue;
                            uint64_t countValue = ReadPePointer(pe, countRaw, ptrBytes);
                            if (countValue != (uint64_t)imageCount) continue;

                            uint64_t baseShift = (metadataVersion >= 29) ? 14ull : 13ull;
                            uint64_t codeRegVa = r3 - baseShift * (uint64_t)ptrBytes;
                            if (!IsPointerInSectionVa(codeRegVa, sections, imageBase)) continue;
                            outCodeRegVa = codeRegVa;
                            return true;
                        }
                    }
                }
            }
        }
    }

    return false;
}

static bool GetCodeGenModulesFromCodeRegistration(
    const std::vector<uint8_t>& pe,
    const std::vector<PeSectionRange>& sections,
    uint64_t imageBase,
    uint32_t imageCount,
    int32_t metadataVersion,
    int ptrBytes,
    uint64_t& outModulesArrayVa,
    uint64_t& outModulesCount
) {
    outModulesArrayVa = 0;
    outModulesCount = 0;
    if (ptrBytes != 4 && ptrBytes != 8) ptrBytes = 8;

    uint64_t codeRegVa = 0;
    if (!FindCodeRegistrationByMscorlib(pe, sections, imageBase, imageCount, metadataVersion, ptrBytes, codeRegVa)) {
        return false;
    }

    uint64_t countOff = (metadataVersion >= 29) ? 13ull * (uint64_t)ptrBytes : 12ull * (uint64_t)ptrBytes;
    uint64_t ptrOff = countOff + (uint64_t)ptrBytes;
    uint64_t countVa = codeRegVa + countOff;
    uint64_t ptrVa = codeRegVa + ptrOff;
    if (!IsPointerInSectionVa(countVa, sections, imageBase) || !IsPointerInSectionVa(ptrVa, sections, imageBase)) {
        return false;
    }
    uint32_t countRaw = RvaToFileOffset(pe, (uint32_t)(countVa - imageBase));
    uint32_t ptrRaw = RvaToFileOffset(pe, (uint32_t)(ptrVa - imageBase));
    if (countRaw == 0 || ptrRaw == 0 ||
        countRaw + (uint32_t)ptrBytes > pe.size() || ptrRaw + (uint32_t)ptrBytes > pe.size())
        return false;

    uint64_t count = ReadPePointer(pe, countRaw, ptrBytes);
    uint64_t arrVa = ReadPePointer(pe, ptrRaw, ptrBytes);
    if (count == 0 || count > 4096) return false;
    if (!IsPointerInSectionVa(arrVa, sections, imageBase)) return false;

    outModulesCount = count;
    outModulesArrayVa = arrVa;
    return true;
}

static uintptr_t ResolveMethodOffsetFromCodeGenModule(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    int32_t methodDefinitionIndex,
    const std::vector<uint8_t>& gameAssemblyBytes,
    const char* namespaze,
    const char* className,
    const char* methodName,
    bool verboseLog = true
) {
    const uint8_t* m = GetMethodDefAt(metadata, header, version, methodDefinitionIndex);
    if (!m) return 0;

    uint32_t token = MethodDefToken(m, version);
    uint32_t methodPointerIndex = token & 0x00FFFFFFu;
    if (methodPointerIndex == 0) return 0;
    methodPointerIndex -= 1;

    int32_t declaringType = MethodDefDeclaringType(m, version);
    if (declaringType < 0) return 0;
    std::string imageName = GetImageNameForTypeIndex(metadata, header, version, declaringType);
    if (imageName.empty()) return 0;
    std::string imageNameNormalized = NormalizeModuleName(imageName);

    std::vector<std::string> moduleCandidates;
    moduleCandidates.push_back(imageNameNormalized);

    // If metadata mapping says "mscorlib" for a non-System gameplay type, try gameplay modules first.
    if (imageNameNormalized == "mscorlib" && !LooksLikeSystemType(namespaze, className)) {
        moduleCandidates.insert(moduleCandidates.begin(), "assembly-csharp");
        moduleCandidates.insert(moduleCandidates.begin() + 1, "assembly-csharp-firstpass");
    }

    std::vector<PeSectionRange> sections;
    uint64_t imageBase = 0;
    uint32_t imageSize = 0;
    uint16_t machine = 0;
    if (!GetPeSections(gameAssemblyBytes, sections, imageBase, imageSize, machine)) return 0;
    const int ptrBytes = Il2CppPointerSizeBytes(machine);

    auto IsReadableRva = [](uint32_t rva, const std::vector<PeSectionRange>& secs) -> bool {
        for (const auto& s : secs) {
            if (rva >= s.va && rva < s.va + s.size) return true;
        }
        return false;
    };

    auto ScoreMethodPointersTable = [&](uint64_t tableVa, uint64_t count) -> int {
        if (tableVa <= imageBase || count == 0 || count > 2000000) return -1;
        uint32_t tableRva = (uint32_t)(tableVa - imageBase);
        uint32_t tableRaw = RvaToFileOffset(gameAssemblyBytes, tableRva);
        if (tableRaw == 0) return -1;
        uint64_t needBytes = count * (uint64_t)ptrBytes;
        if ((uint64_t)tableRaw + needBytes > gameAssemblyBytes.size()) return -1;

        uint64_t sample = count < 16 ? count : 16;
        int valid = 0;
        for (uint64_t i = 0; i < sample; ++i) {
            uint64_t va = ReadPePointer(gameAssemblyBytes, (size_t)tableRaw + i * (size_t)ptrBytes, ptrBytes);
            if (va > imageBase && IsExecutableRva((uint32_t)(va - imageBase), sections)) {
                valid++;
            }
        }
        return valid;
    };

    uint32_t imgOffForCount = 0;
    int32_t imgBytesForCount = 0;
    uint32_t expectedImageCount = 0;
    if (MetadataReadImagesRegion(metadata, header, version, imgOffForCount, imgBytesForCount) && imgBytesForCount > 0)
        expectedImageCount = (uint32_t)(imgBytesForCount / (int32_t)sizeof(Il2CppImageDefinitionV24));
    uint64_t modulesArrayVa = 0;
    uint64_t modulesCount = 0;
    bool gotFromCodeReg = GetCodeGenModulesFromCodeRegistration(
        gameAssemblyBytes,
        sections,
        imageBase,
        expectedImageCount,
        version,
        ptrBytes,
        modulesArrayVa,
        modulesCount
    );
    if (!gotFromCodeReg) {
        if (!FindCodeGenModulesArray(gameAssemblyBytes, imageBase, sections, expectedImageCount, ptrBytes, modulesArrayVa, modulesCount)) {
            return 0;
        }
    }

    uint32_t modulesArrayRaw = RvaToFileOffset(gameAssemblyBytes, (uint32_t)(modulesArrayVa - imageBase));
    if (modulesArrayRaw == 0) return 0;
    if ((uint64_t)modulesArrayRaw + modulesCount * (uint64_t)ptrBytes > gameAssemblyBytes.size()) return 0;

    const uint8_t* bytes = gameAssemblyBytes.data();
    const size_t genModuleMin = Il2CppCodeGenModuleRecordMinSize(ptrBytes);
    struct ModuleCand {
        uint32_t rva;
        std::string modNorm;
        std::string modRaw;
    };
    std::vector<ModuleCand> candidateMods;
    std::string usedModuleCandidate;

    for (const std::string& wantedModule : moduleCandidates) {
        candidateMods.clear();
        for (uint64_t i = 0; i < modulesCount; ++i) {
            uint64_t modVa = ReadPePointer(gameAssemblyBytes, (size_t)modulesArrayRaw + i * (size_t)ptrBytes, ptrBytes);
            if (!IsPointerInSectionVa(modVa, sections, imageBase)) continue;
            uint32_t modRawOff = RvaToFileOffset(gameAssemblyBytes, (uint32_t)(modVa - imageBase));
            if (modRawOff == 0 || (size_t)modRawOff + genModuleMin > gameAssemblyBytes.size()) continue;

            uint64_t moduleNameVa = ReadPePointer(gameAssemblyBytes, modRawOff, ptrBytes);
            uint32_t methodCount = *(const uint32_t*)(bytes + modRawOff + (size_t)ptrBytes);
            uint64_t methodPtrsVa = ReadPePointer(gameAssemblyBytes, (size_t)modRawOff + Il2CppCodeGenModuleMethodPtrTableRawOffset(ptrBytes), ptrBytes);
            if (methodCount == 0 || methodCount > 2000000) continue;
            if (methodPointerIndex >= methodCount) continue;
            if (methodPtrsVa <= imageBase) continue;
            uint32_t methodPtrsRva = (uint32_t)(methodPtrsVa - imageBase);
            if (!IsReadableRva(methodPtrsRva, sections)) continue;

            std::string moduleName;
            if (!ReadAsciiZAtVa(gameAssemblyBytes, imageBase, moduleNameVa, moduleName)) continue;
            std::string moduleNameNormalized = NormalizeModuleName(moduleName);
            if (moduleNameNormalized != wantedModule) continue;

            int score = ScoreMethodPointersTable(methodPtrsVa, methodCount);
            if (score < 0) continue;

            uint32_t methodPtrsRaw = RvaToFileOffset(gameAssemblyBytes, methodPtrsRva);
            if (methodPtrsRaw == 0) continue;
            uint64_t entryRaw = (uint64_t)methodPtrsRaw + (uint64_t)methodPointerIndex * (uint64_t)ptrBytes;
            if (entryRaw + (uint64_t)ptrBytes > gameAssemblyBytes.size()) continue;
            uint64_t methodVa = ReadPePointer(gameAssemblyBytes, (size_t)entryRaw, ptrBytes);
            if (methodVa <= imageBase) continue;
            uint32_t methodRva = (uint32_t)(methodVa - imageBase);
            if (!IsExecutableRva(methodRva, sections)) continue;

            candidateMods.push_back(ModuleCand{ methodRva, moduleNameNormalized, moduleName });
        }

        if (candidateMods.empty()) continue;

        usedModuleCandidate = wantedModule;
        uint32_t best = 0;

        if (candidateMods.size() == 1) {
            best = candidateMods[0].rva;
        } else {
            // Multiple PE codegen modules matched the same normalized name — do NOT pick min RVA (wrong method).
            // Prefer the module whose name matches the declaring image from global-metadata (e.g. Assembly-CSharp.dll).
            std::string imageNorm = NormalizeModuleName(imageName);
            bool picked = false;
            for (const auto& c : candidateMods) {
                if (c.modNorm == imageNorm) {
                    best = c.rva;
                    picked = true;
                    break;
                }
            }
            if (!picked && imageNorm == "mscorlib" && !LooksLikeSystemType(namespaze, className)) {
                for (const auto& c : candidateMods) {
                    if (c.modNorm == wantedModule) {
                        best = c.rva;
                        picked = true;
                        break;
                    }
                }
            }
            if (!picked) {
                if (verboseLog) {
                    LizardResolverLogf("[Resolver:file] Ambiguous codegen module for %s.%s::%s (wanted=%s): %llu matches, cannot pick RVA.\n",
                        namespaze ? namespaze : "",
                        className ? className : "",
                        methodName ? methodName : "",
                        wantedModule.c_str(),
                        (unsigned long long)candidateMods.size());
                }
                continue;
            }
        }

        if (verboseLog) {
            LizardResolverLogf("[Resolver:file] module candidates for %s (wanted=%s, source=%s): %llu, chosen RVA=0x%X\n",
                imageName.c_str(),
                usedModuleCandidate.c_str(),
                gotFromCodeReg ? "CodeRegistration" : "Heuristic",
                (unsigned long long)candidateMods.size(),
                best);
        }
        return (uintptr_t)best;
    }

    return 0;
}

static int32_t GetMethodPointersTableIndex(
    const std::vector<uint8_t>& metadata,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    int32_t methodDefinitionIndex
) {
    const uint8_t* m = GetMethodDefAt(metadata, header, version, methodDefinitionIndex);
    if (!m) return methodDefinitionIndex;

    // Il2CppDumper logic for >= 24.2:
    // methodPointerIndex = (methodDef.token & 0x00FFFFFF) - 1
    if (version >= 24) {
        uint32_t token = MethodDefToken(m, version);
        uint32_t tokenIndex = token & 0x00FFFFFFu;
        if (tokenIndex > 0) return (int32_t)(tokenIndex - 1);
    }

    // Older layouts rely on explicit methodIndex.
    int32_t methodIndex = MethodDefMethodIndex(m, version);
    if (methodIndex >= 0) return methodIndex;

    // Final fallback.
    return methodDefinitionIndex;
}

static bool ReadAllBytes(const std::string& path, std::vector<uint8_t>& out) {
    out.clear();
    if (path.empty()) return false;

    // Prefer wide-char open (ACP): CRT fopen/ifstream often mishandles non-ASCII paths on Russian Windows.
    auto openAndReadWide = [&](const wchar_t* wp) -> bool {
        HANDLE fh = CreateFileW(
            wp,
            GENERIC_READ,
            FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,
            nullptr,
            OPEN_EXISTING,
            FILE_ATTRIBUTE_NORMAL,
            nullptr
        );
        if (fh == INVALID_HANDLE_VALUE) return false;
        LARGE_INTEGER lisz{};
        if (!GetFileSizeEx(fh, &lisz) || lisz.QuadPart <= 0) {
            CloseHandle(fh);
            return false;
        }
        size_t sz = (size_t)lisz.QuadPart;
        out.resize(sz);
        uint8_t* dst = out.data();
        size_t remaining = sz;
        while (remaining > 0) {
            DWORD chunk = remaining > 0x40000000u ? 0x40000000u : (DWORD)remaining;
            DWORD rd = 0;
            if (!ReadFile(fh, dst, chunk, &rd, nullptr) || rd == 0) {
                CloseHandle(fh);
                out.clear();
                return false;
            }
            dst += rd;
            remaining -= rd;
        }
        CloseHandle(fh);
        return true;
    };

    int nw = MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED, path.c_str(), -1, nullptr, 0);
    if (nw > 0) {
        std::wstring w((size_t)nw, L'\0');
        MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED, path.c_str(), -1, w.data(), nw);
        if (openAndReadWide(w.c_str())) return true;
    }

    std::ifstream file(path, std::ios::binary | std::ios::ate);
    if (!file.is_open()) {
        FILE* f = nullptr;
        if (fopen_s(&f, path.c_str(), "rb") != 0 || !f) return false;
        if (fseek(f, 0, SEEK_END) != 0) {
            fclose(f);
            return false;
        }
        long sz = ftell(f);
        if (sz <= 0) {
            fclose(f);
            return false;
        }
        if (fseek(f, 0, SEEK_SET) != 0) {
            fclose(f);
            return false;
        }
        out.resize((size_t)sz);
        size_t rd = fread(out.data(), 1, (size_t)sz, f);
        fclose(f);
        return rd == (size_t)sz;
    }
    std::streamsize size = file.tellg();
    if (size <= 0) return false;
    file.seekg(0, std::ios::beg);
    out.resize((size_t)size);
    return file.read((char*)out.data(), size).good();
}

static std::string GetModuleFilePath(HMODULE module) {
    if (!module) return {};
    char path[MAX_PATH] = { 0 };
    if (GetModuleFileNameA(module, path, MAX_PATH) == 0) return {};
    return std::string(path);
}

static std::string GetFileDirectory(const std::string& path) {
    size_t pos = path.find_last_of("\\/");
    return (pos == std::string::npos) ? std::string() : path.substr(0, pos);
}

static std::string GetFileNameWithoutExtension(const std::string& path) {
    size_t pos = path.find_last_of("\\/");
    std::string name = (pos == std::string::npos) ? path : path.substr(pos + 1);
    size_t ext = name.find_last_of('.');
    return (ext == std::string::npos) ? name : name.substr(0, ext);
}

static std::string JoinPath(const std::string& a, const std::string& b) {
    if (a.empty()) return b;
    char last = a.back();
    if (last == '\\' || last == '/') return a + b;
    return a + "\\" + b;
}

static bool PathsEqualIgnoreCase(const std::string& a, const std::string& b) {
    return _stricmp(a.c_str(), b.c_str()) == 0;
}

static bool FileExists(const std::string& path) {
    int nw = MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED, path.c_str(), -1, nullptr, 0);
    if (nw > 0) {
        std::wstring w((size_t)nw, L'\0');
        MultiByteToWideChar(CP_ACP, MB_PRECOMPOSED, path.c_str(), -1, w.data(), nw);
        DWORD attr = GetFileAttributesW(w.c_str());
        if (attr != INVALID_FILE_ATTRIBUTES && !(attr & FILE_ATTRIBUTE_DIRECTORY)) return true;
    }
    DWORD attrA = GetFileAttributesA(path.c_str());
    return attrA != INVALID_FILE_ATTRIBUTES && !(attrA & FILE_ATTRIBUTE_DIRECTORY);
}

// When ProductName_Data != exe basename (e.g. Hornysolation_Data + Hyperborea.exe), scan sibling *_Data folders.
static bool TryMetadataInDataSubfolders(const std::string& rootDir, std::string& outPath) {
    if (rootDir.empty()) return false;
    std::string searchPat = JoinPath(rootDir, "*");
    WIN32_FIND_DATAA fd{};
    HANDLE h = FindFirstFileA(searchPat.c_str(), &fd);
    if (h == INVALID_HANDLE_VALUE) return false;
    bool found = false;
    do {
        if ((fd.dwFileAttributes & FILE_ATTRIBUTE_DIRECTORY) == 0) continue;
        if (strcmp(fd.cFileName, ".") == 0 || strcmp(fd.cFileName, "..") == 0) continue;
        size_t L = strlen(fd.cFileName);
        if (L < 5) continue;
        if (_stricmp(fd.cFileName + (L - 5), "_Data") != 0) continue;
        std::string inner = std::string(fd.cFileName) + "\\il2cpp_data\\Metadata\\global-metadata.dat";
        std::string cand = JoinPath(rootDir, inner);
        if (FileExists(cand)) {
            outPath = std::move(cand);
            found = true;
            break;
        }
    } while (FindNextFileA(h, &fd));
    FindClose(h);
    return found;
}

static bool ResolvePathsRelativeToGameAssembly() {
    HMODULE gameAssembly = GetModuleHandleA("GameAssembly.dll");
    if (!gameAssembly) {
        static bool s_loggedGa = false;
        if (!s_loggedGa) {
            LizardResolverLogf("[Resolver] GameAssembly module not found.\n");
            s_loggedGa = true;
        }
        g_pathsResolved = false;
        return false;
    }

    std::string assemblyPath = GetModuleFilePath(gameAssembly);
    if (assemblyPath.empty()) {
        static bool s_loggedAp = false;
        if (!s_loggedAp) {
            LizardResolverLogf("[Resolver] Failed to resolve GameAssembly path.\n");
            s_loggedAp = true;
        }
        g_pathsResolved = false;
        return false;
    }

    if (!g_gameAssemblyPath.empty() && !PathsEqualIgnoreCase(g_gameAssemblyPath, assemblyPath)) {
        g_methodPointersRva = 0;
        g_methodPointersAutoDetectFailed = false;
    }
    g_gameAssemblyPath = assemblyPath;
    std::string assemblyDir = GetFileDirectory(assemblyPath);
    std::string exePath = GetModuleFilePath(GetModuleHandleA(NULL));
    std::string exeName = GetFileNameWithoutExtension(exePath);
    std::string exeDir = GetFileDirectory(exePath);

    if (!g_globalMetadataResolvedWithGaPath.empty() && !PathsEqualIgnoreCase(g_globalMetadataResolvedWithGaPath, assemblyPath))
        g_globalMetadataPath.clear();

    if (!g_globalMetadataPath.empty() && FileExists(g_globalMetadataPath) &&
        PathsEqualIgnoreCase(g_globalMetadataResolvedWithGaPath, assemblyPath)) {
        g_pathsResolved = true;
        return true;
    }

    std::vector<std::string> candidates;
    if (!exeName.empty()) {
        candidates.push_back(JoinPath(assemblyDir, exeName + "_Data\\il2cpp_data\\Metadata\\global-metadata.dat"));
        candidates.push_back(JoinPath(exeDir, exeName + "_Data\\il2cpp_data\\Metadata\\global-metadata.dat"));
        candidates.push_back(JoinPath(assemblyDir, exeName + "_Data\\il2cpp_data\\global-metadata.dat"));
        candidates.push_back(JoinPath(exeDir, exeName + "_Data\\il2cpp_data\\global-metadata.dat"));
    }
    candidates.push_back(JoinPath(assemblyDir, "il2cpp_data\\Metadata\\global-metadata.dat"));
    candidates.push_back(JoinPath(assemblyDir, "..\\il2cpp_data\\Metadata\\global-metadata.dat"));
    candidates.push_back(JoinPath(assemblyDir, "il2cpp_data\\global-metadata.dat"));
    candidates.push_back(JoinPath(assemblyDir, "..\\il2cpp_data\\global-metadata.dat"));
    candidates.push_back(JoinPath(exeDir, "il2cpp_data\\Metadata\\global-metadata.dat"));
    candidates.push_back(JoinPath(exeDir, "..\\il2cpp_data\\Metadata\\global-metadata.dat"));

    for (const auto& candidate : candidates) {
        if (FileExists(candidate)) {
            g_globalMetadataPath = candidate;
            g_globalMetadataResolvedWithGaPath = assemblyPath;
            g_pathsResolved = true;
            return true;
        }
    }

    std::string discovered;
    if (TryMetadataInDataSubfolders(assemblyDir, discovered) || TryMetadataInDataSubfolders(exeDir, discovered)) {
        g_globalMetadataPath = std::move(discovered);
        g_globalMetadataResolvedWithGaPath = assemblyPath;
        g_pathsResolved = true;
        return true;
    }

    static bool s_loggedMeta = false;
    if (!s_loggedMeta) {
        LizardResolverLogf("[Resolver] Failed to resolve global-metadata.dat relative to GameAssembly.\n");
        s_loggedMeta = true;
    }
    g_globalMetadataPath.clear();
    g_globalMetadataResolvedWithGaPath.clear();
    g_pathsResolved = false;
    return false;
}

static bool IsExecutableVa(uint64_t va, uint64_t imageBase, const std::vector<PeSectionRange>& sections) {
    if (va <= imageBase) return false;
    uint64_t rva64 = va - imageBase;
    if (rva64 > 0xFFFFFFFFull) return false;
    uint32_t rva = (uint32_t)rva64;

    for (const auto& s : sections) {
        if ((s.characteristics & IMAGE_SCN_MEM_EXECUTE) == 0) continue;
        if (rva >= s.va && rva < (uint32_t)(s.va + s.size)) return true;
    }
    return false;
}

static int32_t FindMethodDefinitionIndexInMetadata(
    const std::vector<uint8_t>& metadata,
    const char* namespaze,
    const char* className,
    const char* methodName,
    int paramCount
) {
    // We only need early header fields (up to typeDefinitions/methods offsets).
    if (metadata.size() < 0x80) return -1;
    const Il2CppGlobalMetadataHeader* header = (const Il2CppGlobalMetadataHeader*)metadata.data();
    if (header->sanity != 0xFAB11BAF) return -1;

    auto FindStringIndicesInMetadata = [&](const char* needle) -> std::vector<int32_t> {
        std::vector<int32_t> indices;
        if (!needle || !needle[0]) return indices;
        uint64_t start = header->stringOffset;
        uint64_t size = (uint64_t)header->stringCount; // this field is byte-size in Unity metadata
        if (start >= metadata.size()) return indices;
        if (start + size > metadata.size()) size = metadata.size() - start;
        const uint8_t* s = metadata.data() + start;
        size_t needleLen = strlen(needle);
        if (needleLen == 0 || needleLen + 1 > size) return indices;

        for (uint64_t i = 0; i + needleLen < size; ++i) {
            if (memcmp(s + i, needle, needleLen) == 0 && s[i + needleLen] == 0) {
                indices.push_back((int32_t)i);
            }
        }
        return indices;
    };

    int32_t version = header->version;
    Il2CppMetadataLayoutScope metaScope(*header, version);
    int32_t typeCount = header->typeDefinitionsCount / (int32_t)TypeDefSizeForVersion(version);
    int32_t methodCount = header->methodsCount / (int32_t)MethodDefSizeForVersion(version);
    if (typeCount <= 0 || methodCount <= 0) return -1;
    if ((uint64_t)header->typeDefinitionsOffset + (uint64_t)header->typeDefinitionsCount > metadata.size()) return -1;
    if ((uint64_t)header->methodsOffset + (uint64_t)header->methodsCount > metadata.size()) return -1;

    auto TypeMatches = [](const char* expectedNs, const char* expectedClass, const char* currentNs, const char* currentClass) -> bool {
        // Standard split style: namespace + class.
        if (strcmp(currentClass, expectedClass) == 0 && strcmp(currentNs, expectedNs) == 0) return true;

        // Some builds store full type name in class and empty namespace.
        if (currentNs[0] == '\0' && expectedNs[0] != '\0') {
            std::string merged = std::string(expectedNs) + "." + expectedClass;
            if (strcmp(currentClass, merged.c_str()) == 0) return true;
        }

        // Inverse case: expected class already comes as "Namespace.Class".
        if (expectedNs[0] == '\0') {
            const char* dot = strrchr(expectedClass, '.');
            if (dot && strcmp(currentClass, dot + 1) == 0) {
                std::string nsPart(expectedClass, (size_t)(dot - expectedClass));
                if (strcmp(currentNs, nsPart.c_str()) == 0) return true;
            }
        }

        return false;
    };

    auto EndsWith = [](const std::string& text, const std::string& suffix) -> bool {
        if (suffix.size() > text.size()) return false;
        return text.compare(text.size() - suffix.size(), suffix.size(), suffix) == 0;
    };

    // Stage 1: equality / merged-name cases only (safe for sibling types with same method name).
    auto TypeHeuristicMatchStrict = [&](const char* currentNs, const char* currentClass) -> bool {
        if (TypeMatches(namespaze, className, currentNs, currentClass)) return true;

        std::string currentFull = currentNs[0] ? (std::string(currentNs) + "." + currentClass) : std::string(currentClass);
        std::string expectedFull = namespaze[0] ? (std::string(namespaze) + "." + className) : std::string(className);

        if (currentFull == expectedFull) return true;
        if (std::string(currentClass) == expectedFull) return true;
        if (std::string(className) == currentFull) return true;

        return false;
    };

    // Stage 2: some Unity builds split Namespace/Class differently; EndsWith can match those (use after strict fails).
    auto TypeHeuristicMatchLoose = [&](const char* currentNs, const char* currentClass) -> bool {
        if (TypeHeuristicMatchStrict(currentNs, currentClass)) return true;

        std::string currentFull = currentNs[0] ? (std::string(currentNs) + "." + currentClass) : std::string(currentClass);
        std::string expectedFull = namespaze[0] ? (std::string(namespaze) + "." + className) : std::string(className);

        if (EndsWith(currentFull, "." + std::string(className))) return true;
        if (EndsWith(expectedFull, "." + std::string(currentClass))) return true;

        return false;
    };

    auto ExpectedFullTypeString = [&]() -> std::string {
        if (!className || !className[0]) return {};
        if (!namespaze || !namespaze[0]) return std::string(className);
        return std::string(namespaze) + "." + std::string(className);
    };

    auto FindMethodOnExactFullTypeName = [&](int requiredParamCount) -> int32_t {
        std::string expectedFull = ExpectedFullTypeString();
        if (expectedFull.empty()) return -1;
        for (int32_t i = 0; i < typeCount; ++i) {
            const uint8_t* t = GetTypeDefAt(metadata, *header, version, i);
            if (!t) continue;
            const char* currentClass = MetadataString(metadata, *header, (int32_t)TypeDefNameIndex(t, version));
            const char* currentNs = MetadataString(metadata, *header, (int32_t)TypeDefNamespaceIndex(t, version));
            if (!currentClass) currentClass = "";
            if (!currentNs) currentNs = "";
            std::string currentFull = currentNs[0] ? (std::string(currentNs) + "." + currentClass) : std::string(currentClass);
            if (currentFull != expectedFull) continue;

            int32_t start = TypeDefMethodStart(t, version);
            int32_t count = (int32_t)TypeDefMethodCount(t, version);
            if (start < 0 || count < 0 || start + count > methodCount) continue;

            for (int32_t j = 0; j < count; ++j) {
                const uint8_t* m = GetMethodDefAt(metadata, *header, version, start + j);
                if (!m) continue;
                const char* currentMethod = MetadataString(metadata, *header, (int32_t)MethodDefNameIndex(m, version));
                if (strcmp(currentMethod, methodName) != 0) continue;
                if (requiredParamCount >= 0 && MethodDefParamCount(m, version) != (uint16_t)requiredParamCount) continue;
                return start + j;
            }
        }
        return -1;
    };

    enum class HeuristicMode { None, Strict, Loose };

    auto FindWithParamRule = [&](int requiredParamCount, HeuristicMode mode) -> int32_t {
        for (int32_t i = 0; i < typeCount; ++i) {
            const uint8_t* t = GetTypeDefAt(metadata, *header, version, i);
            if (!t) continue;
            const char* currentClass = MetadataString(metadata, *header, (int32_t)TypeDefNameIndex(t, version));
            const char* currentNs = MetadataString(metadata, *header, (int32_t)TypeDefNamespaceIndex(t, version));
            if (currentClass == nullptr) currentClass = "";
            if (currentNs == nullptr) currentNs = "";

            if (mode == HeuristicMode::None) {
                if (!TypeMatches(namespaze, className, currentNs, currentClass)) continue;
            } else if (mode == HeuristicMode::Strict) {
                if (!TypeHeuristicMatchStrict(currentNs, currentClass)) continue;
            } else {
                if (!TypeHeuristicMatchLoose(currentNs, currentClass)) continue;
            }

            int32_t start = TypeDefMethodStart(t, version);
            int32_t count = (int32_t)TypeDefMethodCount(t, version);
            if (start < 0 || count < 0 || start + count > methodCount) continue;

            for (int32_t j = 0; j < count; ++j) {
                const uint8_t* m = GetMethodDefAt(metadata, *header, version, start + j);
                if (!m) continue;
                const char* currentMethod = MetadataString(metadata, *header, (int32_t)MethodDefNameIndex(m, version));
                if (!currentMethod) continue;
                if (strcmp(currentMethod, methodName) != 0) continue;
                if (requiredParamCount >= 0 && MethodDefParamCount(m, version) != (uint16_t)requiredParamCount) continue;
                return start + j;
            }
        }
        return -1;
    };

    int32_t idx = FindWithParamRule(paramCount, HeuristicMode::None);
    if (idx >= 0) return idx;

    idx = FindMethodOnExactFullTypeName(paramCount);
    if (idx >= 0) return idx;

    idx = FindWithParamRule(paramCount, HeuristicMode::Strict);
    if (idx >= 0) return idx;

    idx = FindWithParamRule(paramCount, HeuristicMode::Loose);
    if (idx >= 0) return idx;

    if (paramCount >= 0) {
        // Some game builds expose different implicit parameters in metadata.
        idx = FindWithParamRule(-1, HeuristicMode::None);
        if (idx >= 0) return idx;
        idx = FindMethodOnExactFullTypeName(-1);
        if (idx >= 0) return idx;
        idx = FindWithParamRule(-1, HeuristicMode::Strict);
        if (idx >= 0) return idx;
        idx = FindWithParamRule(-1, HeuristicMode::Loose);
        if (idx >= 0) return idx;
    }

    // Final fallback (Il2CppDumper-like approach): search by method name globally,
    // then rank candidates by declaring type similarity.
    auto ScoreDeclaringType = [&](const char* currentNs, const char* currentClass) -> int {
        int score = 0;
        if (strcmp(currentClass, className) == 0) score += 4;
        if (strcmp(currentNs, namespaze) == 0) score += 3;

        std::string currentFull = currentNs[0] ? (std::string(currentNs) + "." + currentClass) : std::string(currentClass);
        std::string expectedFull = namespaze[0] ? (std::string(namespaze) + "." + className) : std::string(className);
        if (currentFull == expectedFull) score += 6;
        if (!namespaze[0] && currentFull.find(className) != std::string::npos) score += 1;
        if (namespaze[0] && currentFull.find(namespaze) != std::string::npos) score += 1;
        return score;
    };

    std::vector<int32_t> rawNameIndices = FindStringIndicesInMetadata(methodName);
    auto NameMatches = [&](const uint8_t* m) -> bool {
        uint32_t ni = MethodDefNameIndex(m, version);
        const char* currentMethod = MetadataString(metadata, *header, (int32_t)ni);
        if (strcmp(currentMethod, methodName) == 0) return true;
        for (int32_t rawIndex : rawNameIndices) {
            if ((int32_t)ni == rawIndex) return true;
        }
        return false;
    };

    int bestScore = -1;
    int bestIndex = -1;
    int sameBest = 0;
    for (int32_t mi = 0; mi < methodCount; ++mi) {
        const uint8_t* m = GetMethodDefAt(metadata, *header, version, mi);
        if (!m) continue;
        if (!NameMatches(m)) continue;
        if (paramCount >= 0 && MethodDefParamCount(m, version) != (uint16_t)paramCount) continue;

        int32_t declType = MethodDefDeclaringType(m, version);
        const uint8_t* t = GetTypeDefAt(metadata, *header, version, declType);
        if (!t) continue;
        const char* currentClass = MetadataString(metadata, *header, (int32_t)TypeDefNameIndex(t, version));
        const char* currentNs = MetadataString(metadata, *header, (int32_t)TypeDefNamespaceIndex(t, version));

        int score = ScoreDeclaringType(currentNs, currentClass);
        if (score > bestScore) {
            bestScore = score;
            bestIndex = mi;
            sameBest = 1;
        }
        else if (score == bestScore) {
            sameBest++;
        }
    }

    if (bestIndex >= 0 && sameBest == 1) {
        return bestIndex;
    }

    // Tie or ambiguous score: disambiguate by exact declaring type full name (Namespace.Class).
    if (bestIndex >= 0 && sameBest > 1) {
        std::string expFull = ExpectedFullTypeString();
        if (!expFull.empty()) {
            int32_t exactIdx = -1;
            int exactCount = 0;
            for (int32_t mi = 0; mi < methodCount; ++mi) {
                const uint8_t* m = GetMethodDefAt(metadata, *header, version, mi);
                if (!m) continue;
                if (!NameMatches(m)) continue;
                if (paramCount >= 0 && MethodDefParamCount(m, version) != (uint16_t)paramCount) continue;

                int32_t declType = MethodDefDeclaringType(m, version);
                const uint8_t* t = GetTypeDefAt(metadata, *header, version, declType);
                if (!t) continue;
                const char* cn = MetadataString(metadata, *header, (int32_t)TypeDefNameIndex(t, version));
                const char* ns = MetadataString(metadata, *header, (int32_t)TypeDefNamespaceIndex(t, version));
                std::string curFull = ns[0] ? (std::string(ns) + "." + cn) : std::string(cn);
                if (curFull == expFull) {
                    exactIdx = mi;
                    exactCount++;
                }
            }
            if (exactCount == 1) return exactIdx;
        }
    }

    return -1;
}

struct MethodAnchor {
    const char* namespaze;
    const char* className;
    const char* methodName;
    int paramCount;
};

static bool AutoDetectMethodPointersRva(
    const std::vector<uint8_t>& metadataBytes,
    const std::vector<uint8_t>& gameAssemblyBytes,
    uintptr_t& outRva,
    bool logOutcome = true
) {
    if (metadataBytes.size() < 0x80) return false;
    const Il2CppGlobalMetadataHeader* header = (const Il2CppGlobalMetadataHeader*)metadataBytes.data();
    int32_t version = header->version;
    Il2CppMetadataLayoutScope metaScope(*header, version);

    static const MethodAnchor anchors[] = {
        {"", "GameController", "GetStoryModeEnabled", 0},
        {"", "CustomStoryFunctions", "StoryModeEnabled", 0},
        {"Controllers", "StoryStateUtilities", "CheckOneOfScenariosUnlocked", 1},
        {"", "FStoryModel", "CheckSetOfScenariosUnlocked", 1},
        {"", "Player", "isSceneOpened", 2},
        {"YMatchThree.Core", "LevelGameplay", "IsLevelComplete", 0},
        {"", "GameController", "checkCoins", 3},
    };

    std::vector<int32_t> methodIndices;
    methodIndices.reserve(sizeof(anchors) / sizeof(anchors[0]));
    for (const auto& a : anchors) {
        int32_t defIdx = FindMethodDefinitionIndexInMetadata(metadataBytes, a.namespaze, a.className, a.methodName, a.paramCount);
        if (defIdx >= 0) {
            int32_t tableIdx = GetMethodPointersTableIndex(metadataBytes, *header, version, defIdx);
            if (tableIdx >= 0) methodIndices.push_back(tableIdx);
        }
    }

    if (methodIndices.size() < 3) {
        // Some games don't contain our known anchors; runtime API fallback can still resolve methods.
        if (logOutcome) {
            LizardResolverLogf("[Resolver:file] Auto-detect skipped: not enough metadata anchors. Runtime fallback will be used.\n");
        }
        return false;
    }

    std::vector<PeSectionRange> sections;
    uint64_t imageBase = 0;
    uint32_t imageSize = 0;
    uint16_t machine = 0;
    if (!GetPeSections(gameAssemblyBytes, sections, imageBase, imageSize, machine)) {
        if (logOutcome) {
            LizardResolverLogf("[Resolver:file] Auto-detect failed: invalid PE.\n");
        }
        return false;
    }
    const int ptrBytes = Il2CppPointerSizeBytes(machine);

    for (const auto& sec : sections) {
        bool isExecutable = (sec.characteristics & IMAGE_SCN_MEM_EXECUTE) != 0;
        bool isInitializedData = (sec.characteristics & IMAGE_SCN_CNT_INITIALIZED_DATA) != 0;
        if (isExecutable || !isInitializedData) continue;
        if (sec.raw == 0 || sec.rawSize < 0x100) continue;
        if ((uint64_t)sec.raw + (uint64_t)sec.rawSize > gameAssemblyBytes.size()) continue;

        uint32_t rawBegin = sec.raw;
        uint32_t rawEnd = sec.raw + sec.rawSize;

        for (uint32_t candidateRaw = rawBegin; candidateRaw + (uint32_t)ptrBytes <= rawEnd; candidateRaw += (uint32_t)ptrBytes) {
            size_t matched = 0;
            bool failed = false;

            for (int32_t idx : methodIndices) {
                uint64_t ptrRaw = (uint64_t)candidateRaw + (uint64_t)idx * (uint64_t)ptrBytes;
                if (ptrRaw + (uint64_t)ptrBytes > rawEnd) {
                    failed = true;
                    break;
                }

                uint64_t methodVa = ReadPePointer(gameAssemblyBytes, (size_t)ptrRaw, ptrBytes);
                if (!IsExecutableVa(methodVa, imageBase, sections)) {
                    failed = true;
                    break;
                }
                ++matched;
            }

            if (!failed && matched >= 3) {
                uint32_t candidateRva = sec.va + (candidateRaw - rawBegin);
                // Minimal sanity: table should be inside image and have non-null first pointer.
                uint32_t candidateOffset = RvaToFileOffset(gameAssemblyBytes, candidateRva);
                if (candidateOffset == 0 || candidateOffset + (uint32_t)ptrBytes > gameAssemblyBytes.size()) continue;
                uint64_t firstVa = ReadPePointer(gameAssemblyBytes, candidateOffset, ptrBytes);
                if (!IsExecutableVa(firstVa, imageBase, sections)) continue;

                outRva = (uintptr_t)candidateRva;
                if (logOutcome)
                    LizardResolverLogf("[Resolver:file] Auto-detected methodPointers RVA: 0x%p\n", (void*)outRva);
                return true;
            }
        }
    }

    if (logOutcome)
        LizardResolverLogf("[Resolver:file] Auto-detect methodPointers RVA failed.\n");
    return false;
}

static bool ResolveIl2CppApi(
    HMODULE gameAssembly,
    il2cpp_domain_get_t& domainGet,
    il2cpp_domain_get_assemblies_t& domainGetAssemblies,
    il2cpp_assembly_get_image_t& assemblyGetImage,
    il2cpp_class_from_name_t& classFromName,
    il2cpp_class_get_methods_t& classGetMethods,
    il2cpp_method_get_name_t& methodGetName,
    il2cpp_method_get_param_count_t& methodGetParamCount,
    il2cpp_method_get_pointer_t& methodGetPointer
) {
    if (!gameAssembly) return false;

    domainGet = (il2cpp_domain_get_t)GetProcAddress(gameAssembly, "il2cpp_domain_get");
    domainGetAssemblies = (il2cpp_domain_get_assemblies_t)GetProcAddress(gameAssembly, "il2cpp_domain_get_assemblies");
    assemblyGetImage = (il2cpp_assembly_get_image_t)GetProcAddress(gameAssembly, "il2cpp_assembly_get_image");
    classFromName = (il2cpp_class_from_name_t)GetProcAddress(gameAssembly, "il2cpp_class_from_name");
    classGetMethods = (il2cpp_class_get_methods_t)GetProcAddress(gameAssembly, "il2cpp_class_get_methods");
    methodGetName = (il2cpp_method_get_name_t)GetProcAddress(gameAssembly, "il2cpp_method_get_name");
    methodGetParamCount = (il2cpp_method_get_param_count_t)GetProcAddress(gameAssembly, "il2cpp_method_get_param_count");
    methodGetPointer = (il2cpp_method_get_pointer_t)GetProcAddress(gameAssembly, "il2cpp_method_get_pointer");

    return domainGet && domainGetAssemblies && assemblyGetImage && classFromName &&
        classGetMethods && methodGetName && methodGetParamCount && methodGetPointer;
}

static uintptr_t ResolveMethodOffsetFromRuntimeApi(
    HMODULE gameAssembly,
    const char* namespaze,
    const char* className,
    const char* methodName,
    int paramCount
) {
    il2cpp_domain_get_t domainGet = nullptr;
    il2cpp_domain_get_assemblies_t domainGetAssemblies = nullptr;
    il2cpp_assembly_get_image_t assemblyGetImage = nullptr;
    il2cpp_class_from_name_t classFromName = nullptr;
    il2cpp_class_get_methods_t classGetMethods = nullptr;
    il2cpp_method_get_name_t methodGetName = nullptr;
    il2cpp_method_get_param_count_t methodGetParamCount = nullptr;
    il2cpp_method_get_pointer_t methodGetPointer = nullptr;

    if (!ResolveIl2CppApi(
        gameAssembly,
        domainGet,
        domainGetAssemblies,
        assemblyGetImage,
        classFromName,
        classGetMethods,
        methodGetName,
        methodGetParamCount,
        methodGetPointer
    )) {
        return 0;
    }

    void* domain = domainGet();
    if (!domain) return 0;

    const void** assemblies = nullptr;
    size_t assemblyCount = 0;
    domainGetAssemblies(domain, &assemblies, &assemblyCount);

    for (size_t i = 0; i < assemblyCount; ++i) {
        void* image = assemblyGetImage(assemblies[i]);
        if (!image) continue;
        void* klass = classFromName(image, namespaze, className);
        if (!klass) continue;

        void* iter = nullptr;
        while (void* method = classGetMethods(klass, &iter)) {
            const char* currentName = methodGetName(method);
            if (!currentName || strcmp(currentName, methodName) != 0) continue;
            uint32_t currentParamCount = methodGetParamCount(method);
            if (paramCount >= 0 && currentParamCount != (uint32_t)paramCount) continue;
            void* methodPtr = methodGetPointer(method);
            if (!methodPtr) continue;
            return (uintptr_t)methodPtr - (uintptr_t)gameAssembly;
        }
    }
    return 0;
}

static uintptr_t ResolveMethodDefIndexToRvaFromLoaded(
    const std::vector<uint8_t>& metadataBytes,
    const Il2CppGlobalMetadataHeader& header,
    int32_t version,
    int32_t methodDefIndex,
    int32_t methodPointersSlotIndex,
    const std::vector<uint8_t>& gameAssemblyBytes,
    const char* namespaze,
    const char* className,
    const char* methodName,
    bool verboseLog
) {
    Il2CppMetadataLayoutScope metaScope(header, version);
    if (version >= 24) {
        uintptr_t moduleResolved = ResolveMethodOffsetFromCodeGenModule(
            metadataBytes,
            header,
            version,
            methodDefIndex,
            gameAssemblyBytes,
            namespaze,
            className,
            methodName,
            verboseLog
        );
        if (moduleResolved != 0) {
            if (verboseLog) {
                LizardResolverLogf("[Resolver:file] module path used: %s.%s::%s -> 0x%p\n",
                    namespaze ? namespaze : "",
                    className ? className : "",
                    methodName ? methodName : "",
                    (void*)moduleResolved);
            }
            return moduleResolved;
        }
        if (verboseLog) {
            LizardResolverLogf("[Resolver:file] module path failed for: %s.%s::%s, fallback to global table\n",
                namespaze ? namespaze : "",
                className ? className : "",
                methodName ? methodName : "");
        }
    }

    if (methodPointersSlotIndex < 0) {
        if (verboseLog) {
            LizardResolverLogf("[Resolver:file] Invalid method pointer index for: %s.%s::%s\n",
                namespaze ? namespaze : "",
                className ? className : "",
                methodName ? methodName : "");
        }
        return 0;
    }

    if (g_methodPointersRva == 0) {
        if (g_methodPointersAutoDetectFailed) {
            return 0;
        }
        uintptr_t autoRva = 0;
        if (AutoDetectMethodPointersRva(metadataBytes, gameAssemblyBytes, autoRva, verboseLog)) {
            g_methodPointersRva = autoRva;
        } else {
            g_methodPointersAutoDetectFailed = true;
            if (verboseLog) {
                LizardResolverLogf("[Resolver:file] g_methodPointersRva is not set and auto-detect failed.\n");
            }
            return 0;
        }
    }

    uint32_t tableOffset = RvaToFileOffset(gameAssemblyBytes, (uint32_t)g_methodPointersRva);
    if (tableOffset == 0) {
        if (verboseLog)
            LizardResolverLogf("[Resolver:file] Invalid methodPointers RVA: 0x%p\n", (void*)g_methodPointersRva);
        return 0;
    }

    uint16_t gaMachine = 0;
    int gaPtrBytes = 8;
    if (ReadPeMachineFromPeBytes(gameAssemblyBytes, gaMachine))
        gaPtrBytes = Il2CppPointerSizeBytes(gaMachine);

    uint64_t ptrOffset = (uint64_t)tableOffset + (uint64_t)methodPointersSlotIndex * (uint64_t)gaPtrBytes;
    if (ptrOffset + (uint64_t)gaPtrBytes > gameAssemblyBytes.size()) {
        if (verboseLog)
            LizardResolverLogf("[Resolver:file] methodPointers index out of range: %d\n", methodPointersSlotIndex);
        return 0;
    }

    uint64_t methodVa = ReadPePointer(gameAssemblyBytes, (size_t)ptrOffset, gaPtrBytes);
    uint64_t imageBase = GetImageBase(gameAssemblyBytes);
    if (imageBase == 0 || methodVa <= imageBase) {
        if (verboseLog)
            LizardResolverLogf("[Resolver:file] Invalid method VA or image base.\n");
        return 0;
    }

    return (uintptr_t)(methodVa - imageBase);
}

static uintptr_t ResolveMethodOffsetFromFiles(
    const char* namespaze,
    const char* className,
    const char* methodName,
    int paramCount
) {
    std::vector<uint8_t> metadataBytes;
    if (!ReadAllBytes(g_globalMetadataPath, metadataBytes)) {
        LizardResolverLogf("[Resolver:file] Failed to read metadata: %s\n", g_globalMetadataPath.c_str());
        return 0;
    }

    if (metadataBytes.size() < 0x80) return 0;
    const Il2CppGlobalMetadataHeader* header = (const Il2CppGlobalMetadataHeader*)metadataBytes.data();
    int32_t version = header->version;
    Il2CppMetadataLayoutScope metaScope(*header, version);

    int32_t methodDefIndex = FindMethodDefinitionIndexInMetadata(metadataBytes, namespaze, className, methodName, paramCount);
    if (methodDefIndex < 0) {
        LizardResolverLogf("[Resolver:file] Method not found in metadata: %s.%s::%s (wrong game build / typo — search real names in Explorer tab or Il2CppDumper)\n",
            namespaze, className, methodName);
        return 0;
    }
    int32_t methodPointersSlotIndex = GetMethodPointersTableIndex(metadataBytes, *header, version, methodDefIndex);
    if (methodPointersSlotIndex < 0) {
        LizardResolverLogf("[Resolver:file] Invalid method pointer index for: %s.%s::%s\n", namespaze, className, methodName);
        return 0;
    }

    std::vector<uint8_t> gameAssemblyBytes;
    if (!ReadAllBytes(g_gameAssemblyPath, gameAssemblyBytes)) {
        LizardResolverLogf("[Resolver:file] Failed to read GameAssembly: %s\n", g_gameAssemblyPath.c_str());
        return 0;
    }

    return ResolveMethodDefIndexToRvaFromLoaded(
        metadataBytes,
        *header,
        version,
        methodDefIndex,
        methodPointersSlotIndex,
        gameAssemblyBytes,
        namespaze,
        className,
        methodName,
        true
    );
}

static uintptr_t FindMethodOffsetByClassAndMethod(
    const char* namespaze,
    const char* className,
    const char* methodName,
    int paramCount // -1 means any overload
) {
    // First priority: file-based resolver (RVA path).
    if (ResolvePathsRelativeToGameAssembly()) {
        uintptr_t fileResolved = ResolveMethodOffsetFromFiles(namespaze, className, methodName, paramCount);
        if (fileResolved != 0) return fileResolved;
    }

    HMODULE gameAssembly = GetModuleHandleA("GameAssembly.dll");
    uintptr_t runtimeResolved = ResolveMethodOffsetFromRuntimeApi(gameAssembly, namespaze, className, methodName, paramCount);
    if (runtimeResolved != 0) return runtimeResolved;
    LizardResolverLogf("[Resolver] Runtime API did not find: %s.%s::%s\n", namespaze, className, methodName);
    return 0;
}

inline bool ReadGlobalMetadataToVector(std::vector<uint8_t>& out) {
    return ReadAllBytes(g_globalMetadataPath, out);
}

inline bool AsciiSubstringCi(const char* hay, const char* needle) {
    if (!needle || !needle[0]) return false;
    if (!hay) hay = "";
    std::string h(hay);
    std::string n(needle);
    for (char& c : h) c = (char)tolower((unsigned char)c);
    for (char& c : n) c = (char)tolower((unsigned char)c);
    return h.find(n) != std::string::npos;
}

// Fold only A–Z so UTF-8 identifiers stay valid (unlike byte-wise tolower on the whole string).
inline std::string FoldAsciiCaseCopy(std::string s) {
    for (char& c : s) {
        unsigned char u = (unsigned char)c;
        if (u >= 'A' && u <= 'Z') c = (char)(u + 32);
    }
    return s;
}

inline std::string NormalizeExplorerNeedle(std::string n) {
    while (!n.empty() && (unsigned char)n.front() <= 32) n.erase(n.begin());
    while (!n.empty() && (unsigned char)n.back() <= 32) n.erase(n.end() - 1);
    for (size_t i = 0; i + 1 < n.size();) {
        if (n[i] == '$' && n[i + 1] == '$') {
            n.replace(i, 2, "::");
            continue;
        }
        ++i;
    }
    return n;
}

inline bool Utf8SubstringMatchFoldAscii(const std::string& hay, const std::string& needle) {
    if (needle.empty()) return false;
    if (hay.find(needle) != std::string::npos) return true;
    return FoldAsciiCaseCopy(hay).find(FoldAsciiCaseCopy(needle)) != std::string::npos;
}

// Match needle against qualified method line (Ns.Type::Method), Il2CppDumper script style Type$$Method, class/method substrings.
// Empty needle (after trim / $$→::) means "browse": match every method (caller caps maxResults).
inline bool MetadataExplorerNeedleMatches(const std::string& fullType, const char* methodName, const char* needleRaw) {
    if (!methodName || !methodName[0]) return false;
    if (!needleRaw) return false;
    std::string needle = NormalizeExplorerNeedle(std::string(needleRaw));
    if (needle.empty()) return true;

    std::string qualified = fullType + "::" + methodName;
    std::string fullDots = fullType;
    for (char& c : fullDots)
        if (c == '/') c = '.';
    std::string qualifiedDots = fullDots + "::" + methodName;

    if (Utf8SubstringMatchFoldAscii(qualified, needle)) return true;
    if (Utf8SubstringMatchFoldAscii(fullType, needle)) return true;
    if (Utf8SubstringMatchFoldAscii(std::string(methodName), needle)) return true;

    if (fullDots != fullType) {
        if (Utf8SubstringMatchFoldAscii(qualifiedDots, needle)) return true;
        if (Utf8SubstringMatchFoldAscii(fullDots, needle)) return true;
    }
    return false;
}

struct ExplorerSearchCand {
    int rank;
    int32_t mi;
    uint32_t qualLen;
};

// Higher rank = show first. Prefer exact method / qualified hits and shorter qualified names (more specific).
static inline int MetadataExplorerMatchRank(
    const std::string& qualified,
    const std::string& fullType,
    const char* methodName,
    const std::string& needleNorm
) {
    if (!methodName || needleNorm.empty()) return 0;
    std::string fn = FoldAsciiCaseCopy(needleNorm);
    std::string fq = FoldAsciiCaseCopy(qualified);
    std::string ft = FoldAsciiCaseCopy(fullType);
    std::string fm = FoldAsciiCaseCopy(std::string(methodName));

    if (fq == fn) return 1'000'000;
    if (fm == fn) return 980'000;
    size_t posm = fm.find(fn);
    if (posm != std::string::npos) {
        size_t cap = fm.size() < 500u ? fm.size() : 500u;
        int tail = (int)cap;
        return 920'000 - (int)posm - tail / 8;
    }
    size_t posq = fq.find(fn);
    if (posq != std::string::npos) {
        int ahead = (int)(posq < 5000u ? posq : 5000u);
        size_t fqcap = fq.size() < 3000u ? fq.size() : 3000u;
        int longName = (int)fqcap / 16;
        return 760'000 - ahead - longName;
    }
    size_t post = ft.find(fn);
    if (post != std::string::npos) {
        int a = (int)(post < 3000u ? post : 3000u);
        size_t ftcap = ft.size() < 2000u ? ft.size() : 2000u;
        return 520'000 - a - (int)ftcap / 12;
    }
    return 100;
}

inline bool SearchMetadataMethodsForSubstring(
    const std::vector<uint8_t>& metadata,
    const char* needle,
    int maxResults,
    std::vector<std::string>& out
) {
    out.clear();
    if (!needle || !needle[0] || maxResults <= 0) return false;
    if (metadata.size() < 0x80) return false;
    const Il2CppGlobalMetadataHeader* header = (const Il2CppGlobalMetadataHeader*)metadata.data();
    if (header->sanity != 0xFAB11BAF) return false;
    int32_t version = header->version;
    Il2CppMetadataLayoutScope metaScope(*header, version);
    int32_t typeCount = header->typeDefinitionsCount / (int32_t)TypeDefSizeForVersion(version);
    int32_t methodCount = header->methodsCount / (int32_t)MethodDefSizeForVersion(version);
    if (typeCount <= 0 || methodCount <= 0) return false;
    if ((uint64_t)header->typeDefinitionsOffset + (uint64_t)header->typeDefinitionsCount > metadata.size()) return false;
    if ((uint64_t)header->methodsOffset + (uint64_t)header->methodsCount > metadata.size()) return false;
    for (int32_t mi = 0; mi < methodCount && (int)out.size() < maxResults; ++mi) {
        const uint8_t* m = GetMethodDefAt(metadata, *header, version, mi);
        if (!m) continue;
        const char* mn = MetadataString(metadata, *header, (int32_t)MethodDefNameIndex(m, version));
        if (!mn || !mn[0]) continue;
        int32_t decl = MethodDefDeclaringType(m, version);
        if (decl < 0 || decl >= typeCount) continue;
        std::string full = QualifiedTypeDefinitionName(metadata, *header, version, decl, typeCount);
        if (full.empty() || full == "?") continue;
        if (!MetadataExplorerNeedleMatches(full, mn, needle)) continue;
        char line[1024];
        snprintf(line, sizeof(line), "%s::%s", full.c_str(), mn);
        out.push_back(line);
    }
    return true;
}

struct ExplorerMethodHit {
    std::string returnType;
    std::string qualifiedMethod;
    std::string paramList;
    std::string rvaText;
    bool isStatic = false;
    std::string memberKind;
};

// Explorer: managed return type, qualified name, hook-style params; RVA last in rvaText (colored in UI).
inline bool SearchMetadataMethodsForExplorer(
    const std::vector<uint8_t>& metadata,
    const std::vector<uint8_t>& gameAssemblyBytes,
    const char* needle,
    int maxResults,
    std::vector<ExplorerMethodHit>& out
) {
    out.clear();
    if (!needle || maxResults <= 0) return false;
    if (metadata.size() < 0x80) return false;
    const Il2CppGlobalMetadataHeader* header = (const Il2CppGlobalMetadataHeader*)metadata.data();
    if (header->sanity != 0xFAB11BAF) return false;
    int32_t version = header->version;
    Il2CppMetadataLayoutScope metaScope(*header, version);
    int32_t typeCount = header->typeDefinitionsCount / (int32_t)TypeDefSizeForVersion(version);
    int32_t methodCount = header->methodsCount / (int32_t)MethodDefSizeForVersion(version);
    if (typeCount <= 0 || methodCount <= 0) return false;
    if ((uint64_t)header->typeDefinitionsOffset + (uint64_t)header->typeDefinitionsCount > metadata.size()) return false;
    if ((uint64_t)header->methodsOffset + (uint64_t)header->methodsCount > metadata.size()) return false;

    const bool haveGa = !gameAssemblyBytes.empty();

    uint32_t typeTable = 0;
    int32_t numIl2cppTypes = 0;
    ResolveMetadataIl2CppTypesTable(metadata, *header, version, typeTable, numIl2cppTypes);

    std::string needleNorm = NormalizeExplorerNeedle(std::string(needle));
    const bool browseAll = needleNorm.empty();

    auto appendHitForMethodIndex = [&](int32_t mi) -> bool {
        const uint8_t* m = GetMethodDefAt(metadata, *header, version, mi);
        if (!m) return false;
        const char* mn = MetadataString(metadata, *header, (int32_t)MethodDefNameIndex(m, version));
        if (!mn || !mn[0]) return false;
        int32_t decl = MethodDefDeclaringType(m, version);
        if (decl < 0 || decl >= typeCount) return false;
        const uint8_t* t = GetTypeDefAt(metadata, *header, version, decl);
        if (!t) return false;
        const char* cn = MetadataString(metadata, *header, (int32_t)TypeDefNameIndex(t, version));
        const char* ns = MetadataString(metadata, *header, (int32_t)TypeDefNamespaceIndex(t, version));
        if (!cn) cn = "";
        if (!ns) ns = "";
        std::string full = QualifiedTypeDefinitionName(metadata, *header, version, decl, typeCount);
        if (full.empty() || full == "?") return false;

        std::string params = BuildHookStyleParamListFromMethodDef(metadata, *header, version, m);

        uintptr_t rva = 0;
        if (haveGa) {
            int32_t slot = GetMethodPointersTableIndex(metadata, *header, version, mi);
            if (slot >= 0) {
                rva = ResolveMethodDefIndexToRvaFromLoaded(
                    metadata,
                    *header,
                    version,
                    mi,
                    slot,
                    gameAssemblyBytes,
                    ns,
                    cn,
                    mn,
                    false
                );
            }
            if (rva == 0) {
#ifndef LIZARD_METADATA_BRIDGE_BUILD
                int paramCount = (int)MethodDefParamCount(m, version);
                rva = ResolveMethodOffsetFromRuntimeApi(
                    GetModuleHandleA("GameAssembly.dll"),
                    ns,
                    cn,
                    mn,
                    paramCount
                );
#endif
            }
        }

        ExplorerMethodHit hit;
        hit.returnType = Il2CppMetadataTypeIndexToString(
            metadata,
            *header,
            version,
            typeTable,
            numIl2cppTypes,
            typeCount,
            MethodDefReturnTypeIndex(m, version),
            0
        );
        hit.qualifiedMethod = full + "::" + mn;
        hit.paramList = std::move(params);
        hit.isStatic = (MethodDefFlags(m, version) & 0x0010) != 0;
        hit.memberKind = "function";
        if (haveGa) {
            char rvaBuf[48];
            if (rva != 0)
                snprintf(rvaBuf, sizeof(rvaBuf), "RVA=0x%llX", (unsigned long long)rva);
            else
                snprintf(rvaBuf, sizeof(rvaBuf), "RVA=?");
            hit.rvaText = rvaBuf;
        }

        out.push_back(std::move(hit));
        return true;
    };

    auto appendHitForFieldIndex = [&](int32_t fi, int32_t ownerTypeHint = -1) -> bool {
        const uint8_t* f = GetFieldDefAt(metadata, *header, fi);
        if (!f) return false;
        const char* fn = MetadataString(metadata, *header, (int32_t)FieldDefNameIndex(f));
        if (!fn || !fn[0]) return false;
        int32_t ownerType = ownerTypeHint;
        if (ownerType < 0 || ownerType >= typeCount) {
            for (int32_t ti = 0; ti < typeCount; ++ti) {
                const uint8_t* t = GetTypeDefAt(metadata, *header, version, ti);
                if (!t) continue;
                int32_t fieldStart = TypeDefFieldStart(t, version);
                uint16_t fieldCount = TypeDefFieldCount(t, version);
                if (fieldStart < 0 || fieldCount == 0) continue;
                if (fi >= fieldStart && fi < fieldStart + (int32_t)fieldCount) {
                    ownerType = ti;
                    break;
                }
            }
        }
        if (ownerType < 0 || ownerType >= typeCount) return false;
        std::string full = QualifiedTypeDefinitionName(metadata, *header, version, ownerType, typeCount);
        if (full.empty() || full == "?") return false;

        ExplorerMethodHit hit;
        hit.returnType = Il2CppMetadataTypeIndexToString(
            metadata,
            *header,
            version,
            typeTable,
            numIl2cppTypes,
            typeCount,
            FieldDefTypeIndex(f),
            0
        );
        hit.qualifiedMethod = full + "::" + fn;
        hit.paramList.clear();
        hit.rvaText = "FIELD";
        hit.isStatic = false;
        hit.memberKind = "field";
        out.push_back(std::move(hit));
        return true;
    };

    if (browseAll) {
        for (int32_t mi = 0; mi < methodCount && (int)out.size() < maxResults; ++mi)
            appendHitForMethodIndex(mi);
        for (int32_t ti = 0; ti < typeCount && (int)out.size() < maxResults; ++ti) {
            const uint8_t* t = GetTypeDefAt(metadata, *header, version, ti);
            if (!t) continue;
            int32_t fieldStart = TypeDefFieldStart(t, version);
            uint16_t fieldCount = TypeDefFieldCount(t, version);
            if (fieldStart < 0 || fieldCount == 0) continue;
            for (uint16_t i = 0; i < fieldCount && (int)out.size() < maxResults; ++i) {
                appendHitForFieldIndex(fieldStart + (int32_t)i, ti);
            }
        }
        return true;
    }

    std::vector<ExplorerSearchCand> cand;
    cand.reserve((size_t)methodCount);

    for (int32_t mi = 0; mi < methodCount; ++mi) {
        const uint8_t* m = GetMethodDefAt(metadata, *header, version, mi);
        if (!m) continue;
        const char* mn = MetadataString(metadata, *header, (int32_t)MethodDefNameIndex(m, version));
        if (!mn || !mn[0]) continue;
        int32_t decl = MethodDefDeclaringType(m, version);
        if (decl < 0 || decl >= typeCount) continue;
        const uint8_t* t = GetTypeDefAt(metadata, *header, version, decl);
        if (!t) continue;
        std::string full = QualifiedTypeDefinitionName(metadata, *header, version, decl, typeCount);
        if (full.empty() || full == "?") continue;
        if (!MetadataExplorerNeedleMatches(full, mn, needle)) continue;
        std::string qualified = full + "::" + mn;
        int rank = MetadataExplorerMatchRank(qualified, full, mn, needleNorm);
        cand.push_back({ rank, mi, (uint32_t)qualified.size() });
    }
    for (int32_t ti = 0; ti < typeCount; ++ti) {
        const uint8_t* t = GetTypeDefAt(metadata, *header, version, ti);
        if (!t) continue;
        int32_t fieldStart = TypeDefFieldStart(t, version);
        uint16_t fieldCount = TypeDefFieldCount(t, version);
        if (fieldStart < 0 || fieldCount == 0) continue;
        std::string full = QualifiedTypeDefinitionName(metadata, *header, version, ti, typeCount);
        if (full.empty() || full == "?") continue;
        for (uint16_t i = 0; i < fieldCount; ++i) {
            const int32_t fi = fieldStart + (int32_t)i;
            const uint8_t* f = GetFieldDefAt(metadata, *header, fi);
            if (!f) continue;
            const char* fn = MetadataString(metadata, *header, (int32_t)FieldDefNameIndex(f));
            if (!fn || !fn[0]) continue;
            if (!MetadataExplorerNeedleMatches(full, fn, needle)) continue;
            std::string qualified = full + "::" + fn;
            int rank = MetadataExplorerMatchRank(qualified, full, fn, needleNorm);
            cand.push_back({ rank, -fi - 1, (uint32_t)qualified.size() });
        }
    }

    std::sort(cand.begin(), cand.end(), [](const ExplorerSearchCand& a, const ExplorerSearchCand& b) {
        if (a.rank != b.rank) return a.rank > b.rank;
        if (a.qualLen != b.qualLen) return a.qualLen < b.qualLen;
        return a.mi < b.mi;
    });

    const int take = (maxResults < (int)cand.size()) ? maxResults : (int)cand.size();
    for (int ci = 0; ci < take; ++ci) {
        int32_t mi = cand[(size_t)ci].mi;
        if (mi >= 0) appendHitForMethodIndex(mi);
        else appendHitForFieldIndex(-mi - 1);
    }
    return true;
}

// When Explorer finds nothing, log facts to session log so "0 hits" is distinguishable from wrong metadata path vs typo vs layout.
inline void ExplorerLogZeroHitDiagnostics(const std::vector<uint8_t>& metadata, const char* needleTrimmed) {
    if (metadata.size() < 0x80 || !needleTrimmed || !needleTrimmed[0]) return;
    const Il2CppGlobalMetadataHeader* h = (const Il2CppGlobalMetadataHeader*)metadata.data();
    if (h->sanity != 0xFAB11BAF) return;
    int32_t ver = h->version;
    Il2CppMetadataLayoutScope metaScope(*h, ver);
    int32_t methodRows = h->methodsCount / (int32_t)MethodDefSizeForVersion(ver);
    int32_t typeRows = h->typeDefinitionsCount / (int32_t)TypeDefSizeForVersion(ver);
    bool layout242 = Il2CppMetadataIsUnity242Plus(*h, ver);
    size_t nl = strlen(needleTrimmed);
    bool heapLit = false;
    uint64_t so = h->stringOffset;
    uint64_t heapBytes = (uint64_t)(uint32_t)h->stringCount;
    if (so < metadata.size() && heapBytes > 0 && nl > 0) {
        size_t span = (size_t)heapBytes;
        if (so + span > metadata.size()) span = metadata.size() - (size_t)so;
        if (nl <= span) {
            const uint8_t* p = metadata.data() + so;
            for (size_t i = 0; i + nl <= span; ++i) {
                if (memcmp(p + i, needleTrimmed, nl) == 0) {
                    heapLit = true;
                    break;
                }
            }
        }
    }
    size_t needleShow = strnlen(needleTrimmed, 80);
    LizardResolverLogf(
        "[Explorer] 0 hits: meta_ver=%d unity242_layout=%d method_rows=%d type_rows=%d methodsRange@%u+%u "
        "typesRange@%u+%u strLitOff=%u needle=\"%.*s\" needle_literal_in_string_heap=%d file=%s\n",
        ver,
        layout242 ? 1 : 0,
        methodRows,
        typeRows,
        (unsigned)h->methodsOffset,
        (unsigned)(uint32_t)h->methodsCount,
        (unsigned)h->typeDefinitionsOffset,
        (unsigned)(uint32_t)h->typeDefinitionsCount,
        h->stringLiteralOffset,
        (int)needleShow,
        needleTrimmed,
        heapLit ? 1 : 0,
        g_globalMetadataPath.c_str());

    const int sampleN = methodRows < 4 ? methodRows : 4;
    for (int mi = 0; mi < sampleN; ++mi) {
        const uint8_t* m = GetMethodDefAt(metadata, *h, ver, mi);
        if (!m) {
            LizardResolverLogf("[Explorer] sample mi=%d GetMethodDefAt=null\n", mi);
            continue;
        }
        uint32_t nameIdx = MethodDefNameIndex(m, ver);
        int32_t declTy = MethodDefDeclaringType(m, ver);
        const char* mn = MetadataString(metadata, *h, (int32_t)nameIdx);
        if (!mn) mn = "";
        std::string full = QualifiedTypeDefinitionName(metadata, *h, ver, declTy, typeRows);
        int needleHit =
            MetadataExplorerNeedleMatches(full, mn, needleTrimmed) ? 1 : 0;
        size_t mnShow = strnlen(mn, 48);
        size_t fullShow = strnlen(full.c_str(), 96);
        LizardResolverLogf(
            "[Explorer] sample mi=%d nameIdx=%u decl=%d needleMatch=%d mn=\"%.*s\" full=\"%.*s\"\n",
            mi,
            (unsigned)nameIdx,
            (int)declTy,
            needleHit,
            (int)mnShow,
            mn,
            (int)fullShow,
            full.c_str());
    }
}
