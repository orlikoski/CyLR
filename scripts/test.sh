#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
dotnet test CyLRTests /p:CollectCoverage=true /p:CoverletOutputFormat="lcov" /p:CoverletOutput=../lcov
