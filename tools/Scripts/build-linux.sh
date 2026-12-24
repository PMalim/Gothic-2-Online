#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/../.."

case "$(uname -m)" in
    x86_64) arch=x64 ;;
    aarch64) arch=arm64 ;;
    *) printf 'Unsupported architecture: %s\n' "$(uname -m)" >&2; exit 1 ;;
esac

config="${CONFIGURATION:-Release}"
build="$PWD/build/linux-$arch"
dist="$PWD/dist/linux-$arch"
test_flag=ON
if [[ "${SKIP_TESTS:-0}" == 1 ]]; then test_flag=OFF; fi
cmake_args=()
if [[ -n "${SQAPI_SOURCE:-}" ]]; then
    cmake_args+=("-DFETCHCONTENT_SOURCE_DIR_SQAPI=$(realpath "$SQAPI_SOURCE")")
fi

cmake -S . -B "$build" -DCMAKE_BUILD_TYPE="$config" -DBUILD_TESTING="$test_flag" -DG2O_DIST_DIR="$dist" "${cmake_args[@]}"
cmake --build "$build" --parallel
cmake --install "$build" --prefix "$dist"
dotnet publish src/GothicOnline.Hosting -c "$config" -o "$dist/modules/csharp" -p:DebugType=none
dotnet publish examples/HelloGothic -c "$config" -o "$dist/gamemodes" -p:DebugType=none
dotnet publish examples/CefHello -c "$config" -o "$dist/gamemodes/CefHello" -p:DebugType=none "-p:CefTemplateDirectory=$dist/scripts/cef-example"
dotnet publish tools/ProtocolGen -c "$config" -o "$dist/tools/ProtocolGen" -p:UseAppHost=false -p:DebugType=none
dotnet "$dist/tools/ProtocolGen/ProtocolGen.dll" "$dist/gamemodes/CefHello/CefHello.dll" "$dist/scripts/cef-example/protocol.g.nut" --cef
if [[ "$test_flag" == ON ]]; then
    dotnet publish tests/BridgeTests -c "$config" -o "$build/managed-tests"
    ctest --test-dir "$build" --output-on-failure "$@"
fi

archive="$PWD/dist/gothic-online-csharp-linux-$arch.tar.gz"
tar -C "$dist" -czf "$archive" .
printf 'Package: %s\n' "$archive"
