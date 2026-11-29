FROM ghcr.io/anomalyco/opencode:latest

# Node.js and npm, plus git for source control. This image is Alpine-based, so the
# stock image already has a musl-compatible Node; installing the distro package keeps
# npm in sync with it.
RUN apk add --no-cache nodejs npm git
