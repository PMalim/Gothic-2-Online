#pragma once
#include "bridge.h"
#include <filesystem>
InitializeManaged load_managed_host(const std::filesystem::path& module_directory);
std::filesystem::path dotnet_root();
