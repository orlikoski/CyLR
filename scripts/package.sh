#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
source scripts/arch.sh
mkdir -p archive
zip -j "archive/cilr_$BUILD_ARCH.zip" "CyLR/bin/Release/net10.0/$BUILD_ARCH/publish/cilr"
