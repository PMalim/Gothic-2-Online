#pragma once
#include "bridge.h"
#include <array>
struct ApiBinding {
    Operation operation;
    const char* owner;
    const char* name;
    int32_t minimum;
    int32_t maximum;
    std::array<uint16_t, 16> argument_kinds;
    uint16_t result_kinds;
    int32_t projection;
    const char* result_class;
};
struct ApiProjection {
    bool array;
    int32_t count;
    std::array<const char*, 8> fields;
};
struct ApiEventShape {
    const char* event;
    int32_t count;
    std::array<int32_t, 8> arguments;
};
