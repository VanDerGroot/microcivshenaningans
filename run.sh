#!/usr/bin/env bash
set -euo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
APP_DLL="$APP_DIR/bin/Debug/net10.0/MicroCivShenanigans.dll"

needs_build=false
if [[ ! -f "$APP_DLL" ]]; then
  needs_build=true
else
  while IFS= read -r source_file; do
    if [[ "$source_file" -nt "$APP_DLL" ]]; then
      needs_build=true
      break
    fi
  done < <(find "$APP_DIR" -maxdepth 1 \( -name '*.cs' -o -name '*.csproj' \) -print)
fi

# Rebuild only when the source is newer than the last compiled binary.
if [[ "$needs_build" == true ]]; then
  # Keep compilation single-threaded; the VS Code host is flaky with parallel MSBuild nodes.
  dotnet build "$APP_DIR/MicroCivShenanigans.csproj" --nologo -maxcpucount:1
fi

exec dotnet "$APP_DLL" "$@"
