#pragma once
#include "bridge.h"
#include <array>
enum class BindingTextMode : uint8_t { Session, ParseUtf8, DumpUtf8 };
struct ApiBinding {
    Operation operation;
    const char* owner;
    const char* name;
    int32_t minimum;
    int32_t maximum;
    std::array<uint16_t, 16> argument_kinds;
    uint16_t result_kinds;
    // Index into api_projections, or -1. A projected result is read field by field inside
    // the module and returned as one Kind::Array of primitives (one bridge round trip).
    int32_t projection;
    // Expected Squirrel class of an instance result ("" = any). Checked with sq_instanceof.
    const char* result_class;
    BindingTextMode text_mode = BindingTextMode::Session;
};
struct ApiProjection {
    bool array;          // result is an array of records
    int32_t count;       // number of fields
    std::array<const char*, 8> fields;
};
// Per-event argument projections: arguments[i] is an index into api_projections or -1.
struct ApiEventShape {
    const char* event;
    int32_t count;
    std::array<int32_t, 8> arguments;
};
