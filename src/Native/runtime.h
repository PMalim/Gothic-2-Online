#pragma once
#include "bridge.h"
#include <filesystem>
InitializeManaged load_managed_host(const std::filesystem::path& module_directory);
// .NET install root found through hostfxr (valid after load_managed_host); used to locate createdump.
std::filesystem::path dotnet_root();
