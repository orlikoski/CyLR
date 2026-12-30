#!/usr/bin/env bash
# Builds for this machine, or for BUILD_ARCH if set. See docker-build.sh for all platforms.
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/arch.sh
dotnet publish CyLR -c Release -r "$BUILD_ARCH"
