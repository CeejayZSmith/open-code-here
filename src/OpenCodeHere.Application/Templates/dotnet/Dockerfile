FROM ghcr.io/anomalyco/opencode:latest

# .NET 10 is not in Alpine 3.24's package repositories; the 3.23 community feed has it.
# The Docker CLI (and Compose plugin) let the agent drive Docker against the daemon.
RUN apk add --no-cache --repository=https://dl-cdn.alpinelinux.org/alpine/v3.23/community dotnet10-sdk git \
 && apk add --no-cache docker-cli docker-cli-compose
