# och dotnet template image: .NET SDK + git + opencode on Debian.
# Minimal: gives the agent the .NET SDK so it can build/test a C# project.
ARG BASE_IMAGE=mcr.microsoft.com/dotnet/sdk:10.0
FROM ${BASE_IMAGE}

ENV DEBIAN_FRONTEND=noninteractive

# git/jq/curl for the agent; unzip for SDK/nupkg tasks.
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates curl git jq unzip \
    && rm -rf /var/lib/apt/lists/*

# opencode: install to a fixed HOME and link onto PATH.
RUN curl -fsSL https://opencode.ai/install | HOME=/opt/opencode bash -s -- --no-modify-path \
    && ln -sf /opt/opencode/.opencode/bin/opencode /usr/local/bin/opencode \
    && opencode --version

# Writable home for the non-root run UID.
RUN mkdir -p /home/opencode/.local/share /home/opencode/.local/state /home/opencode/.config \
        /home/opencode/.nuget/packages /home/opencode/.dotnet \
    && chmod -R 0777 /home/opencode

ENV HOME=/home/opencode \
    DOTNET_CLI_HOME=/home/opencode \
    NUGET_PACKAGES=/home/opencode/.nuget/packages \
    DOTNET_NOLOGO=1 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

RUN dotnet --info >/dev/null && git --version && opencode --version

WORKDIR /workspace/main
