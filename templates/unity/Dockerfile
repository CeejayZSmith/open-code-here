# och unity template image: Ubuntu 24.04 (glibc >= 2.34) + Node + opencode + Unity CLI deps.
ARG BASE_IMAGE=ubuntu:24.04
FROM ${BASE_IMAGE}

ENV DEBIAN_FRONTEND=noninteractive \
    HOME=/home/opencode \
    UNITY_CLI_HOME=/home/opencode/.local \
    PATH=/home/opencode/.local/bin:/usr/local/bin:/usr/bin:/bin

# Runtime + toolchain dependencies Unity's CLI/Editor and opencode skills need.
RUN apt-get update && apt-get install -y --no-install-recommends \
        ca-certificates curl xz-utils git unzip zip \
        libglu1-mesa libgconf-2-4 libxrandr2 libxi6 libxcursor1 libxinerama1 \
        libnss3 libasound2t64 libgtk-3-0 \
    && rm -rf /var/lib/apt/lists/*

# Node (for `npx skills` and opencode's JS toolchain).
RUN curl -fsSL https://deb.nodesource.com/setup_20.x | bash - \
    && apt-get install -y --no-install-recommends nodejs \
    && rm -rf /var/lib/apt/lists/*

# glibc-compatible opencode binary.
RUN curl -fsSL https://opencode.ai/install | bash \
    && ln -sf /root/.opencode/bin/opencode /usr/local/bin/opencode

# Unity CLI (requires glibc >= 2.34; installs to $UNITY_CLI_HOME/bin/unity).
RUN curl -fsSL https://unity.com/install.sh | bash \
    && ln -sf "$UNITY_CLI_HOME/bin/unity" /usr/local/bin/unity || true

# Non-root-friendly home owned by the invoking UID/GID at run time.
RUN mkdir -p /home/opencode/.local/share /home/opencode/.config && chmod -R 0777 /home/opencode

WORKDIR /workspace/main
