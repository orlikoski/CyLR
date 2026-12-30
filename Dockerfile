# syntax=docker/dockerfile:1
# Usage: scripts/docker-build.sh
FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS source
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
RUN apt-get update && apt-get install -y --no-install-recommends zip && rm -rf /var/lib/apt/lists/*
WORKDIR /src
COPY . .

# Stages cannot safely share a NuGet cache
FROM source AS test
RUN --mount=type=cache,id=cilr-nuget-test,target=/root/.nuget/packages \
    dotnet test CyLRTests && touch /tests-passed

FROM source AS build
ARG RIDS="win-x86 win-x64 win-arm64 linux-x64 linux-arm64 linux-musl-x64 osx-x64 osx-arm64"
ARG JOBS=3
RUN --mount=type=cache,id=cilr-nuget-build,target=/root/.nuget/packages \
    mkdir -p /out && echo "$RIDS" | xargs -n1 | xargs -P "$JOBS" -I{} sh -ec ' \
        dotnet publish CyLR -c Release -r {} --artifacts-path /build/{} -o /publish/{}; \
        zip -q -9 -j /out/cilr_{}.zip $(find /publish/{} -name cilr -o -name cilr.exe)'
RUN cd /out && sha256sum *.zip > SHA256SUMS
# Fail if the tests fail
COPY --from=test /tests-passed /tests-passed

FROM scratch
COPY --from=build /out/ /
