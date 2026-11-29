# OpenCodeHere

OpenCodeHere (command `och`) runs [opencode](https://opencode.ai) inside a Docker container
against a project directory, giving each project its own isolated container, volume, and
session.

MIT licensed.

```sh
och init --project-directory ~/code/project   # initialize the project once
och                                            # run opencode for the current directory
och --project-directory ~/code/project         # run opencode for a specific directory
```

Each run opens a fresh session in the same container and volume; use opencode's own
commands to switch between past sessions. The project directory is mounted read-write;
nothing else on the host is.

## Install

Requires **Linux x86_64** and Docker. `och` ships as a self-contained binary — no .NET
runtime needed.

```sh
curl -fsSL https://raw.githubusercontent.com/CeejayZSmith/open-code-here/main/install.sh | sh
```

It installs to `~/.local/share/och/bin` and links `och` into `~/.local/bin` (or `~/bin`),
whichever is on your `PATH`. Pin a version with `OCH_VERSION=v0.1.0`. To install somewhere
else, set `OCH_PREFIX` and put its `bin` on your `PATH`.

`./uninstall.sh` reverses the install but keeps your config and templates.

### From source

Requires the .NET 10 SDK:

```sh
./build.sh        # NativeAOT publish into ./publish
./install.sh      # same installer, using the local build
```

## Quickstart

```sh
och init --project-directory ~/code/project     # once per project
och --project-directory ~/code/project
```

Use `--template dotnet` or `--template unity` to initialize with a stack-specific image.
`och info` shows the project's container, volume, template and image; `och exec -- <cmd>`
runs a command inside the running container; `och help <command>` explains each command.

`och` refuses to run in a directory that hasn't been initialized with `och init` (like
git, it fails with a `fatal:` error and suggests the command). Project directories are
always passed explicitly with `--project-directory`; a bare path is rejected.

| Command          | Description                                        |
|------------------|----------------------------------------------------|
| `och init`       | initialize the project directory                   |
| `och`            | run opencode (default command)                     |
| `och --project-directory DIR` | run a specific project directory        |
| `och --template T` | run with a built-in template (see below)         |
| `och rebuild`    | rebuild the image and container, then run          |
| `och destroy`    | remove the project's container                     |
| `och destroy --volumes` | also remove the project volume (deletes data) |
| `och exec -- CMD` | run a command inside the project's running container |
| `och info`       | show the project's container, volume, template, and image |
| `och --dry-run`  | print the docker command that would run, then exit |
| `och version`    | print version                                      |
| `och help`       | print help                                         |

Exit codes: `0` ok, `1` error, `2` usage error, `3` missing dependency (Docker),
`128` not an initialized project.

## What `.och/` is

`och init` creates `.och/` in the project root. It is local development environment state
and is **never committed** — `och` writes a `.och/.gitignore` containing `*`.

```text
<project>/.och/
  .gitignore     # "*"
  config.json    # version, random projectId (once), and the chosen template
```

Each machine gets its own `projectId`, so a checkout shared between machines gets its own
container and volume per machine. `och` never writes back after the first run, so nothing
depends on opencode exiting cleanly; sessions live in the volume and are switched from
inside opencode.

## Config and secrets

Everything lives in `$XDG_CONFIG_HOME/och` (default `~/.config/och`), created on first run:

```text
~/.config/och/
  opencode.json        # your opencode config; mounted read-only
  keys/                # secret files; mounted read-only at /run/och/keys
  secrets.env          # optional; passed via --env-file
  secrets.example.env  # generated documentation
```

`opencode.json` is mounted read-only at `$HOME/.config/opencode/opencode.json`, so the
container uses the same models and providers you use outside it.

Reference secrets from `opencode.json` with opencode's `{file:}` substitution — they never
appear in process arguments or `docker inspect`:

```jsonc
{
  "provider": {
    "anthropic": { "options": { "apiKey": "{file:/run/och/keys/anthropic}" } }
  }
}
```

`secrets.env` is the documented, less-private fallback (`docker inspect` can see it) for
providers that read environment variables.

## Templates

Templates package per-stack overrides. Built-ins are embedded in the binary and extracted to
`$XDG_DATA_HOME/och/templates` (default `~/.local/share/och/templates`); they are binary-owned,
so `install.sh` wipes and re-extracts them on every install. User templates live in
`$XDG_CONFIG_HOME/och/templates` (default `~/.config/och/templates`) and are never touched
by the installer.

```
~/.local/share/och/templates/dotnet/
  template.json     # required: { "name", "description" }
  Dockerfile        # optional: built as och-template-<name> and run instead of stock
  opencode.json     # optional: replaces your ~/.config/och/opencode.json mount
  keys/             # optional: replaces your ~/.config/och/keys mount
  AGENTS.md         # optional: installed as the container's global AGENTS.md
```

```sh
och init --template dotnet     # initialize with a template
och --template unity           # switch (prompts if one is already set)
och --template unity --allow-template-switch   # switch without prompting
och rebuild                    # rebuild image (--no-cache) + fresh container
```

The template is recorded in `.och/config.json`, so plain `och` keeps using it. Passing a
different `--template` prompts `switch to 'unity'? [y/N]`; `--allow-template-switch` skips
the prompt and non-interactive stdin refuses. `och rebuild` rebuilds the image without
cache and removes any stale container; **the volume (and your sessions) is kept**.

Template `opencode.json` and `keys/` *replace* the user-level ones rather than merging. A
template `Dockerfile` is normally `FROM ghcr.io/anomalyco/opencode:latest` plus extra
packages — the stock image is Alpine with no node/npm, so install what you need.

A template's `AGENTS.md` is mounted read-only at `~/.config/opencode/AGENTS.md`, so it acts
as global instructions for that project. The project's own `AGENTS.md` still loads too.

### Built-in `dotnet`

`dotnet` ships a Dockerfile that adds the .NET 10 SDK to the stock image. .NET 10 is not in
Alpine 3.24's repositories, so it installs from the 3.23 community feed:

```dockerfile
FROM ghcr.io/anomalyco/opencode:latest
RUN apk add --no-cache --repository=https://dl-cdn.alpinelinux.org/alpine/v3.23/community dotnet10-sdk
```

`dotnet build`, `dotnet test`, and friends work as your own user; NuGet and SDK caches live
in the project volume (`HOME=/och`), so they persist between runs.

### Built-in `unity`

`unity` builds a Ubuntu 24.04 image (the Unity CLI requires glibc, which the stock Alpine
image lacks) containing the glibc opencode build, the Unity CLI, `xvfb`, and the libraries
the Editor needs. The Editor itself is **not** baked in, since projects pin different
versions — the agent installs the one from `ProjectSettings/ProjectVersion.txt` with
`unity install <version>` and it persists in the project volume.

The image is built for **x86_64 only** (the Unity Editor is x64); arm64 hosts are not
supported yet.

Unity's official agent skills are copied from `Unity-Technologies/skills` when the image is
built, then placed in the container's global skills directory on first run. Refresh them
with `och rebuild`.

Unity licensing is opt-in and configured in a per-template env file, which replaces
`secrets.env` for this project. The template ships an `env.example`, and `och` copies it to
`~/.config/och/templates/unity/.env` the first time (never overwriting your edits):

```sh
# ~/.config/och/templates/unity/.env
UNITY_LICENSE_FILE=        # path to a .ulf license file
UNITY_SERIAL=              # perpetual/legacy serial
UNITY_INSECURE_STORAGE=1   # needed for a one-time `unity auth login` (no keyring)
```

With neither set, `och` never prompts or signs in and Unity simply stays unlicensed.

The Unity CLI has **no email/password sign-in**, so `UNITY_EMAIL`/`UNITY_PASSWORD` do not
work; they're ignored with a warning.

- **`.ulf` file** — set `UNITY_LICENSE_FILE`; activated unattended on start.
- **Perpetual/legacy serial** — `UNITY_SERIAL` activates unattended.
- **Subscription serial** (e.g. `F4-…`) — needs a one-time sign-in, then the serial, both
  inside the container:

  ```sh
  och exec -- unity auth login --insecure-storage
  och exec -- unity license activate --serial "$UNITY_SERIAL"
  ```

  Don't know your serial? It's inside the `Unity_lic.ulf` from a machine you've already
  activated. Extract it on the host (it's the `<Main Value="…">` under `<Serial>`):

  ```sh
  # Linux
  grep -o 'Main Value="[^"]*"' ~/.local/share/unity3d/Unity/Unity_lic.ulf | sed 's/.*Value="//; s/"$//'
  # macOS
  grep -o 'Main Value="[^"]*"' "/Library/Application Support/Unity/Unity_lic.ulf" | sed 's/.*Value="//; s/"$//'
  # Windows (PowerShell)
  Select-String -Path 'C:\ProgramData\Unity\Unity_lic.ulf' -Pattern 'Main Value="([^"]+)"' |
    % { $_.Matches.Groups[1].Value }
  ```

  Copy the `F4-…` value into `~/.config/och/templates/unity/.env` as `UNITY_SERIAL=…`, and
  the container reactivates automatically on each start.

  `--insecure-storage` is required because the container has no keyring.

A failed or missing licence never blocks opencode; Unity commands just refuse to run until
it is activated.

## Isolation and security

- **Per-project isolation.** Each project gets its own container (`och-<guid>`) and its own
  Docker volume (`och-<guid>-data`). Two projects run at the same time without sharing data.
- **Never root.** Containers run as your host UID/GID, so files opencode writes into the
  project are owned by you.
- **Only the project is writable.** The project is mounted read-write; config and keys are
  read-only; the Docker socket is not mounted.
- **No host data leakage.** `HOME` points at the per-project volume, not your host home.

## Development

```sh
dotnet build
dotnet test
```

The solution is split into `OpenCodeHere.Core` (domain and use cases, no I/O), `OpenCodeHere.CLI` (command
API, parsing, help, no Docker), and `OpenCodeHere.Application` (executable, composition root, Docker and
filesystem adapters).
