#pragma once
#include <string>
#include <string_view>

namespace text {
constexpr unsigned cp1250 = 1250;
constexpr unsigned utf8 = 65001;
bool is_ascii(std::string_view input) noexcept;
std::string to_utf8(std::string_view input, unsigned code_page);
std::string from_utf8(std::string_view input, unsigned code_page);
}
