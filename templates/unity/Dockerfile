# och unity template image: Ubuntu 24.04 (glibc >= 2.34) + Node + opencode + Unity CLI deps.
ARG BASE_IMAGE=ubuntu:24.04
FROM ${BASE_IMAGE}

ENV DEBIAN_FRONTEND=noninteractive \
    HOME=/home/opencode \
    UNITY_CLI_HOME=/home/opencode/.local \
    PATH=/home/opencode/.local/bin:/usr/local/bin:/usr/bin:/bin

# Runtime + toolchain dependencies Unity's CLI/Editor and opencode skills need.
# Note: libgconf-2-4 was removed from Ubuntu 24.04 (noble); Unity 6+ no longer needs it.
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates curl xz-utils git unzip zip \
        libglu1-mesa libgl1 libegl1 mesa-utils \
        libxrandr2 libxi6 libxcursor1 libxinerama1 libxtst6 \
        libxcomposite1 libxdamage1 libxfixes3 libxkbcommon0 \
        libnss3 libasound2t64 libgtk-3-0 libgbm1 \
        libatk-bridge2.0-0 libpango-1.0-0 libcups2t64 \
    && rm -rf /var/lib/apt/lists/*

# Node (for `npx skills` and opencode's JS toolchain).
RUN curl -fsSL https://deb.nodesource.com/setup_20.x | bash - \
    && apt-get install -y --no-install-recommends nodejs \
    && rm -rf /var/lib/apt/lists/*

# glibc-compatible opencode binary. The installer writes to $HOME/.opencode/bin, so pin
# HOME to a stable location and link it onto PATH.
RUN curl -fsSL https://opencode.ai/install | HOME=/opt/opencode bash -s -- --no-modify-path \
    && ln -sf /opt/opencode/.opencode/bin/opencode /usr/local/bin/opencode \
    && opencode --version

# Unity CLI (requires glibc >= 2.34; installs to $UNITY_CLI_HOME/bin/unity).
RUN curl -fsSL https://unity.com/install.sh | bash \
    && ln -sf "$UNITY_CLI_HOME/bin/unity" /usr/local/bin/unity

# Fail the build early if any required tool is missing.
RUN node --version && npx --version && opencode --version && unity --version

# /workspace/main is a named volume (Library/Temp/Logs stay container-only) layered with
# read-write binds for the project's Assets/ProjectSettings/Packages. A *new* volume is seeded
# by copying the image content at /workspace/main, so that content must be strictly the three
# synced folders and nothing else (no Library, no install leftovers): otherwise it lands in
# the container's copy and the host project.
RUN rm -rf /workspace/main \
    && mkdir -p /workspace/main/Assets /workspace/main/ProjectSettings /workspace/main/Packages

# Non-root-friendly home owned by the invoking UID/GID at run time.
RUN mkdir -p /home/opencode/.local/share /home/opencode/.config && chmod -R 0777 /home/opencode

WORKDIR /workspace/main
