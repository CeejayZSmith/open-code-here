FROM ubuntu:24.04

ENV DEBIAN_FRONTEND=noninteractive
ENV PATH="/opt/unity/bin:/opt/opencode/bin:${PATH}"

# Runtime libraries the Unity CLI and Editor need, plus tooling.
RUN apt-get update \
 && apt-get install -y --no-install-recommends \
      bash ca-certificates curl git xz-utils unzip jq less docker.io docker-compose-v2 \
      libc6 libstdc++6 libgcc-s1 libssl3t64 zlib1g \
      libglib2.0-0t64 libgtk-3-0t64 libglu1-mesa libx11-6 libxext6 libxrandr2 \
      libxi6 libxcursor1 libxinerama1 libnss3 libasound2t64 libdbus-1-3 libgbm1 \
      xvfb xauth \
 && rm -rf /var/lib/apt/lists/*

# opencode 2, glibc build (the stock image is Alpine/musl, which the Unity CLI refuses).
# The tarball is published per release; bump this to track newer 2.x builds.
ARG OPENCODE_VERSION="v2.4.3"
RUN curl -fsSL "https://github.com/anomalyco/opencode/releases/download/${OPENCODE_VERSION}/opencode-linux-x64.tar.gz" \
      | tar -xz -C /tmp \
 && mkdir -p /opt/opencode/bin \
 && mv /tmp/opencode /opt/opencode/bin/opencode \
 && chmod +x /opt/opencode/bin/opencode \
 && opencode --version

# Unity CLI. Installed outside $HOME because HOME is the project volume at runtime.
RUN UNITY_CLI_HOME=/opt/unity curl -fsSL https://unity.com/install.sh | UNITY_CLI_HOME=/opt/unity bash \
 && ln -sf /opt/unity/bin/unity /usr/local/bin/unity \
 && unity --version

# Unity's official agent skills, copied from their repo at bake time. Rebuild the
# image (och rebuild) to pick up newer skills.
COPY sync-unity-skills.sh /opt/och/sync-unity-skills.sh
RUN chmod +x /opt/och/sync-unity-skills.sh && /opt/och/sync-unity-skills.sh /opt/och/skills

# Licenses the Editor before opencode starts, so every run is activated.
COPY entrypoint.sh /opt/och/entrypoint.sh
RUN chmod +x /opt/och/entrypoint.sh

WORKDIR /workspace
ENTRYPOINT ["/opt/och/entrypoint.sh"]
