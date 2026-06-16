#!/usr/bin/env bash
set -euo pipefail

APP_DIR="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
INSTALL_DIR="${1:-${HOME}/.local/share/mcivs}"

dotnet publish "$APP_DIR/MicroCivShenanigans.csproj" -c Release -o "$INSTALL_DIR" --nologo -p:AssemblyName=mcivs

printf 'Installed to %s\n' "$INSTALL_DIR"
printf 'Add that folder to PATH, then run mcivs\n'
