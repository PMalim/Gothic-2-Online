#pragma once
#include <string>
#include <string_view>

// Portable text conversion between the Squirrel VM code page (Windows-1250 or UTF-8) and the UTF-8
// used by the .NET bridge. Same results as MultiByteToWideChar/WideCharToMultiByte with strict flags,
// without WinAPI, so the module builds on Linux too.
namespace text {
constexpr unsigned cp1250 = 1250;
constexpr unsigned utf8 = 65001;
bool is_ascii(std::string_view input) noexcept;
// VM text -> UTF-8. Throws std::runtime_error("Invalid text encoding.") for malformed UTF-8 input.
std::string to_utf8(std::string_view input, unsigned code_page);
// UTF-8 -> VM text. Throws for malformed UTF-8 or characters the code page cannot represent.
std::string from_utf8(std::string_view input, unsigned code_page);
}
