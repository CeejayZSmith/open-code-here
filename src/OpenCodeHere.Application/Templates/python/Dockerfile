FROM ghcr.io/anomalyco/opencode:2.4.3

# This image is Alpine-based and already ships a musl-compatible Python, so the
# distro packages keep pip, venv and the tooling on the same interpreter. uv is
# the package manager and runner; pytest, ruff and mypy cover testing and linting.
# The Docker CLI lets the agent build the project's own image when a Dockerfile
# exists (e.g. an MCP server packaged for the Docker MCP catalog), against a
# daemon it can reach; och never mounts the Docker socket.
RUN apk add --no-cache \
      python3 py3-pip py3-virtualenv python3-dev \
      build-base git bash libffi-dev openssl-dev \
      curl jq less \
      py3-pytest py3-mypy py3-ruff \
      uv docker-cli

# uv must not try to download its own Python: the interpreter is the image's.
ENV UV_PYTHON_DOWNLOADS=never \
    UV_PYTHON_PREFERENCE=only-system \
    UV_LINK_MODE=copy

RUN python3 --version && uv --version

WORKDIR /workspace
