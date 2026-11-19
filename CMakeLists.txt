cmake_minimum_required(VERSION 3.24)
project(g2o-csharp VERSION 0.2.0 LANGUAGES CXX)
set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
include(FetchContent)

# Official ABI, pinned together with its Squirrel / Sqrat revisions.
FetchContent_Declare(sqapi
  GIT_REPOSITORY https://gitlab.com/gothic-online/dependencies/sqapi.git
  GIT_TAG cfcb0c276d391feec1e0e315baa539764ca0f814
  GIT_SUBMODULES squirrel sqrat
  GIT_SUBMODULES_RECURSE FALSE)
FetchContent_MakeAvailable(sqapi)

# Architecture suffix used by G2O: <module src="modules/g2o-csharp"> resolves to g2o-csharp.<arch>.<dll|so>.
if(CMAKE_SYSTEM_PROCESSOR MATCHES "^(aarch64|arm64|ARM64)$")
  set(G2O_ARCH arm64)
  set(HOST_ARCH arm64)
elseif(CMAKE_SIZEOF_VOID_P EQUAL 8)
  set(G2O_ARCH x64)
  set(HOST_ARCH x64)
else()
  set(G2O_ARCH x86)
  set(HOST_ARCH x86)
endif()
if(WIN32)
  set(HOST_RID win-${HOST_ARCH})
  set(NETHOST_FILE nethost.dll)
elseif(CMAKE_SYSTEM_NAME STREQUAL "Linux")
  set(HOST_RID linux-${HOST_ARCH})
  set(NETHOST_FILE libnethost.so)
else()
  message(FATAL_ERROR "Supported G2O server platforms: Windows and Linux.")
endif()

find_program(DOTNET_EXECUTABLE dotnet REQUIRED)
set(DOTNET_HOST_DIR "" CACHE PATH "SDK host pack directory containing nethost.h and the nethost library")
if(NOT DOTNET_HOST_DIR)
  get_filename_component(DOTNET_EXECUTABLE_REAL "${DOTNET_EXECUTABLE}" REALPATH)
  get_filename_component(DOTNET_ROOT "${DOTNET_EXECUTABLE_REAL}" DIRECTORY)
  file(GLOB HOST_DIRS "${DOTNET_ROOT}/packs/Microsoft.NETCore.App.Host.${HOST_RID}/10.*/runtimes/${HOST_RID}/native")
  list(SORT HOST_DIRS COMPARE NATURAL ORDER DESCENDING)
  list(LENGTH HOST_DIRS HOST_COUNT)
  if(HOST_COUNT EQUAL 0)
    message(FATAL_ERROR "Install the .NET 10 SDK host pack for ${HOST_RID} or set DOTNET_HOST_DIR.")
  endif()
  list(GET HOST_DIRS 0 DOTNET_HOST_DIR)
endif()

add_library(g2o-csharp SHARED native/module.cpp native/runtime.cpp native/text.cpp native/devtools.cpp)
target_include_directories(g2o-csharp PRIVATE native "${DOTNET_HOST_DIR}")
target_link_libraries(g2o-csharp PRIVATE sqapi ${CMAKE_DL_LIBS})
target_compile_definitions(g2o-csharp PRIVATE SCRAT_EXPORT)
set_target_properties(g2o-csharp PROPERTIES PREFIX "" OUTPUT_NAME "g2o-csharp.${G2O_ARCH}")
if(MSVC)
  target_compile_definitions(g2o-csharp PRIVATE WIN32_LEAN_AND_MEAN NOMINMAX)
  target_compile_options(g2o-csharp PRIVATE /W4 /utf-8 /EHsc)
  # The loader resolves undecorated symbols on 32-bit Windows too.
  target_sources(g2o-csharp PRIVATE native/exports.def)
else()
  # Only sqmodule_load/unload (SQRAT_API) are exported; everything else stays private to the module.
  set_target_properties(g2o-csharp PROPERTIES CXX_VISIBILITY_PRESET hidden VISIBILITY_INLINES_HIDDEN ON)
  target_compile_options(g2o-csharp PRIVATE -Wall -Wextra)
endif()
add_custom_command(TARGET g2o-csharp POST_BUILD
  COMMAND ${CMAKE_COMMAND} -E copy_if_different "${DOTNET_HOST_DIR}/${NETHOST_FILE}" "$<TARGET_FILE_DIR:g2o-csharp>")

