#pragma once

#include <cstdint>
#include <string>
#include <vector>

enum class HookSignature {
    BoolMethod,
    BoolThisMethod,
    BoolThisScenes,
    BoolThis4,
    BoolThis5,
};

enum class HookTargetKind {
    Any,
    Function,
    Method,
    Field,
};

enum class HookReturnValueType {
    Bool,
    Int32,
    Float,
    Text,
};

enum class FieldValueType {
    Bool,
    Int32,
    Float,
    Double,
};

enum class FieldUpdatePolicy {
    Once,
    Always,
};

struct HookDefinition {
    std::string display_name;
    std::string full_name;
    std::string namespaze;
    std::string class_name;
    std::string method_name;
    HookTargetKind kind = HookTargetKind::Any;
    FieldValueType field_value_type = FieldValueType::Int32;
    FieldUpdatePolicy field_update_policy = FieldUpdatePolicy::Always;
    std::string field_value = "0";
    uintptr_t field_instance_ptr = 0;
    int field_interval_ms = 250;
    int param_count = 0;
    HookSignature signature = HookSignature::BoolThisMethod;
    bool enabled_on_start = true;
    HookReturnValueType return_value_type = HookReturnValueType::Bool;
    std::string return_literal = "false";
    std::string log_line;
};

struct HookSlotRuntime {
    std::string display_name;
    std::string full_name;
    bool enabled = true;
    std::string log_line;
    HookReturnValueType return_value_type = HookReturnValueType::Bool;
    bool return_bool = false;
    int32_t return_int32 = 0;
    float return_float = 0.0f;
    std::string return_text;
};

constexpr int kMaxHookSlots = 32;

extern HookSlotRuntime g_hook_slots[kMaxHookSlots];
extern void* g_hook_originals[kMaxHookSlots];

// Loads UTF-8 hooks from a .txt next to the game executable (GetModuleHandle(NULL)).
// Default file name: LizardHooks.txt in the same folder as the .exe.
// Override full path with env var LIZARD_HOOKS_FILE (wide path).
bool LoadGameHookDefinitions(std::vector<HookDefinition>& out_defs, std::wstring& out_config_path);
bool SaveGameHookDefinitions(const std::vector<HookDefinition>& defs, const std::wstring& config_path);

void SplitIl2CppFullName(const std::string& full_name, std::string& namespaze, std::string& class_name, std::string& method_name);

HookSignature InferSignatureFromParamList(const std::string& params_inside_parens);

void* GetDetourForSignature(HookSignature sig, int slot);
void* GetMonoDetourForTotalArgs(int totalArgs, int slot);

bool CreateHookWithResolvedOffset(const char* hookName, uintptr_t offset, void* detour, void** original);

/// Disable hooks, remove registered targets, clear target set (before rebuilding hooks).
void LizardHooks_RehookPreamble();

/// Records observed __this pointer for a hooked slot (used for field auto-instance lookup).
void LizardObserveInstanceForSlot(int slot, uintptr_t instancePtr);

/// Returns last observed instance pointer for class key "<namespace>.<class>" or "<class>".
bool LizardTryGetObservedInstanceForClass(const char* namespaze, const char* className, uintptr_t& outInstancePtr);
