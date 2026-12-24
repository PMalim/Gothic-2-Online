#include "text.h"
#include <array>
#include <stdexcept>

namespace {
// Windows-1250 bytes 0x80..0xFF -> Unicode, generated from Windows' own code page 1250.
// Undefined bytes (0x81, 0x83, 0x88, 0x90, 0x98) map to the same C1 control code point, like Windows.
constexpr std::array<char32_t, 128> cp1250_high = {
    0x20AC, 0x0081, 0x201A, 0x0083, 0x201E, 0x2026, 0x2020, 0x2021,
    0x0088, 0x2030, 0x0160, 0x2039, 0x015A, 0x0164, 0x017D, 0x0179,
    0x0090, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2013, 0x2014,
    0x0098, 0x2122, 0x0161, 0x203A, 0x015B, 0x0165, 0x017E, 0x017A,
    0x00A0, 0x02C7, 0x02D8, 0x0141, 0x00A4, 0x0104, 0x00A6, 0x00A7,
    0x00A8, 0x00A9, 0x015E, 0x00AB, 0x00AC, 0x00AD, 0x00AE, 0x017B,
    0x00B0, 0x00B1, 0x02DB, 0x0142, 0x00B4, 0x00B5, 0x00B6, 0x00B7,
    0x00B8, 0x0105, 0x015F, 0x00BB, 0x013D, 0x02DD, 0x013E, 0x017C,
    0x0154, 0x00C1, 0x00C2, 0x0102, 0x00C4, 0x0139, 0x0106, 0x00C7,
    0x010C, 0x00C9, 0x0118, 0x00CB, 0x011A, 0x00CD, 0x00CE, 0x010E,
    0x0110, 0x0143, 0x0147, 0x00D3, 0x00D4, 0x0150, 0x00D6, 0x00D7,
    0x0158, 0x016E, 0x00DA, 0x0170, 0x00DC, 0x00DD, 0x0162, 0x00DF,
    0x0155, 0x00E1, 0x00E2, 0x0103, 0x00E4, 0x013A, 0x0107, 0x00E7,
    0x010D, 0x00E9, 0x0119, 0x00EB, 0x011B, 0x00ED, 0x00EE, 0x010F,
    0x0111, 0x0144, 0x0148, 0x00F3, 0x00F4, 0x0151, 0x00F6, 0x00F7,
    0x0159, 0x016F, 0x00FA, 0x0171, 0x00FC, 0x00FD, 0x0163, 0x02D9,
};

[[noreturn]] void invalid() { throw std::runtime_error("Invalid text encoding."); }
[[noreturn]] void unrepresentable() { throw std::runtime_error("Text cannot be represented in the configured G2O code page."); }

// Strict UTF-8 decoding: no overlong forms, no surrogates, nothing above U+10FFFF.
char32_t next_code_point(std::string_view input, size_t& i) {
    const auto byte = [&](size_t k) { return static_cast<unsigned char>(input[k]); };
    unsigned char lead = byte(i);
    if (lead < 0x80) { ++i; return lead; }
    size_t length; char32_t value; char32_t minimum;
    if ((lead & 0xE0) == 0xC0) { length = 2; value = lead & 0x1F; minimum = 0x80; }
    else if ((lead & 0xF0) == 0xE0) { length = 3; value = lead & 0x0F; minimum = 0x800; }
    else if ((lead & 0xF8) == 0xF0) { length = 4; value = lead & 0x07; minimum = 0x10000; }
    else invalid();
    if (i + length > input.size()) invalid();
    for (size_t k = 1; k < length; ++k) {
        unsigned char continuation = byte(i + k);
        if ((continuation & 0xC0) != 0x80) invalid();
        value = (value << 6) | (continuation & 0x3F);
    }
    if (value < minimum || value > 0x10FFFF || (value >= 0xD800 && value <= 0xDFFF)) invalid();
    i += length;
    return value;
}

void append_utf8(std::string& output, char32_t value) {
    if (value < 0x80) output.push_back(static_cast<char>(value));
    else if (value < 0x800) {
        output.push_back(static_cast<char>(0xC0 | (value >> 6)));
        output.push_back(static_cast<char>(0x80 | (value & 0x3F)));
    } else if (value < 0x10000) {
        output.push_back(static_cast<char>(0xE0 | (value >> 12)));
        output.push_back(static_cast<char>(0x80 | ((value >> 6) & 0x3F)));
        output.push_back(static_cast<char>(0x80 | (value & 0x3F)));
    } else {
        output.push_back(static_cast<char>(0xF0 | (value >> 18)));
        output.push_back(static_cast<char>(0x80 | ((value >> 12) & 0x3F)));
        output.push_back(static_cast<char>(0x80 | ((value >> 6) & 0x3F)));
        output.push_back(static_cast<char>(0x80 | (value & 0x3F)));
    }
}

void validate_utf8(std::string_view input) {
    for (size_t i = 0; i < input.size();) next_code_point(input, i);
}
}

namespace text {
bool is_ascii(std::string_view input) noexcept {
    for (unsigned char c : input) if (c >= 0x80) return false;
    return true;
}

std::string to_utf8(std::string_view input, unsigned code_page) {
    if (is_ascii(input)) return std::string(input);
    if (code_page == utf8) { validate_utf8(input); return std::string(input); }
    if (code_page != cp1250) throw std::runtime_error("Supported code pages: 1250 and 65001.");
    std::string output;
    output.reserve(input.size() * 2);
    for (unsigned char c : input) append_utf8(output, c < 0x80 ? c : cp1250_high[c - 0x80]);
    return output;
}

std::string from_utf8(std::string_view input, unsigned code_page) {
    if (is_ascii(input)) return std::string(input);
    if (code_page == utf8) { validate_utf8(input); return std::string(input); }
    if (code_page != cp1250) throw std::runtime_error("Supported code pages: 1250 and 65001.");
    std::string output;
    output.reserve(input.size());
    for (size_t i = 0; i < input.size();) {
        char32_t value = next_code_point(input, i);
        if (value < 0x80) { output.push_back(static_cast<char>(value)); continue; }
        size_t index = 0;
        while (index < cp1250_high.size() && cp1250_high[index] != value) ++index;
        if (index == cp1250_high.size()) unrepresentable(); // no best-fit substitution, like WC_NO_BEST_FIT_CHARS
        output.push_back(static_cast<char>(0x80 + index));
    }
    return output;
}
}
