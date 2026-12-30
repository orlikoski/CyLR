#!/usr/bin/env bash
# Runs the tests and builds release zips for every platform. Only needs Docker.
# Usage: scripts/docker-build.sh [output directory] [runtime identifier]...
set -euo pipefail

OUTPUT="$(mkdir -p "${1:-artifacts}" && cd "${1:-artifacts}" && pwd)"
shift || true
cd "$(dirname "$0")/.."

ARGS=()
if [ $# -gt 0 ]; then ARGS=(--build-arg "RIDS=$*"); fi

DOCKER_BUILDKIT=1 docker build ${ARGS[@]+"${ARGS[@]}"} --output "$OUTPUT" .
ls -l "$OUTPUT"
