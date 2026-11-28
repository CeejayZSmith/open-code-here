# open-code-here

> Easily run [opencode](https://opencode.ai) inside a docker container with a hosts project directory
> One self-contained native binary. No .NET runtime required.

`open-code-here`, or `och`, wraps opencode in a purpose-built container. Your project is mounted writable at
`/workspace/main`; extra directories can be attached read-only; per-project *templates*
provide the right image, skills, and setup steps (for example, a full Unity toolchain).
State is kept per project, so re-running `och` picks up exactly where you left off.

---

## Quickstart

**Requirements:** Linux (x64 or arm64) and Docker.

```sh
# Install (downloads the release binary, verifies its checksum, and seeds config)
curl -fsSL https://raw.githubusercontent.com/ceejayzsmith/open-code-here/main/scripts/bootstrap.sh | sh

# Run opencode in the current directory
cd ~/my-project
och
```

That's it. The first run pulls the opencode image and starts a session; subsequent runs in
the same directory **resume the last session** automatically.

```sh
och ~/my-project -d ~/shared          # add a read-only directory
och --template unity ~/my-game        # use a template
och --new                             # start a fresh session
och --dry-run                         # print the docker command, change nothing
```

<details>
<summary>Build from source</summary>

Requires the .NET 10 SDK.

```sh
dotnet publish src/Och.Cli/Och.Cli.csproj -c Release -r linux-x64 -o publish
install -m 0755 publish/och ~/.local/bin/och
och install
```

</details>

---

## How it works

```
        host                                 container (--rm, runs as your UID/GID)
  ┌──────────────────────┐               ┌──────────────────────────────────────────┐
  │ ~/my-project         │──── rw ──────▶│ /workspace/main                           │
  │ ~/shared             │──── ro ──────▶│ /workspace/external/shared                 │
  │ ~/.config/och/       │               │                                           │
  │   opencode.json      │──── ro ──────▶│ /home/opencode/.config/opencode/opencode.json
  │   keys/              │──── ro ──────▶│ /run/och/keys                             │
  │   secrets.env        │── env-file ──▶│ (optional)                                │
  └──────────────────────┘               │ named volumes: opencode data/state/config │
                                         └──────────────────────────────────────────┘
```

- Your project and externals are bind-mounted; opencode's own data lives on named volumes
  so sessions and caches persist across runs.
- Every container, volume, and image carries `och.managed=true` (plus
  `och.project=<hash>`) labels, so `och uninstall --volumes` removes exactly what `och`
  created — never by name globbing.
- Containers run as your UID/GID, so files are never left root-owned.

### What is and isn't on the host

For a project run, the only host paths the container sees are:

- the project directory (or the paths a template explicitly shares, see
  [Project layouts](#project-layouts)),
- extra directories passed with `-d` (read-only),
- your `~/.config/och/` config that is mounted read-only (`opencode.json`, `keys/`, and
  `secrets.env` via `--env-file`).

Everything else is inside Docker named volumes. Volume names are scoped to the project
(`och-<project-hash>-<name>`), so `och` stopped and started again on the same directory
resumes with the same data, and two different projects can never share caches or sessions.
For the `full`/`dotnet` templates the volumes live under `/home/opencode/`.

No temporary files are written into the project, and per-project state (template,
externals, resume pointer) lives in `$XDG_DATA_HOME/och/projects/<hash>/` — not in the
project. So the only host files a project run produces are inside the project directory
itself.

`och doctor [DIR]` checks this without changing anything: it verifies Docker is reachable,
that only the project (or a template's declared paths) is bind-mounted from the host, that
nothing under the project leaks into the container root filesystem, and that every volume is
scoped to this project so it survives a restart.

---

## Commands

```
och [DIR]                     run opencode (current directory if DIR is omitted)och DIR -d DIR2 [-d DIR3]     extra directories, mounted read-only at /workspace/external/<name>
och --template NAME DIR       use a template (default: full)
och --new                     start a fresh session (ignore the stored session id)
och --session ID              resume a specific opencode session
och --fresh                   ignore and rewrite stored state (clears the resume pointer)
och --no-pull                 do not pull the image if it is missing
och --dry-run                 print the resolved docker command and exit
och config                    edit ~/.config/och/opencode.json in $EDITOR
och config templates [NAME]   list template folders, or open one
och config FILE               open (or create) a specific file
och forget [DIR]              delete stored state for the project
och doctor [DIR]             verify the project is contained in Docker (read-only)
och install [--prefix DIR] [--modify-path]
och uninstall [DIR] [--yes] [--volumes] [--purge]   DIR = this project's resources only
och version | help
```

**Run options:** `-d/--dir`, `-t/--template`, `--new`, `--session`, `--fresh`,
`--no-pull`, `--dry-run`.

**Exit codes:** `0` ok · `1` error · `2` usage · `3` missing dependency (docker).

---

## Sessions

In a directory with prior state, `och` resumes the last opencode session by default.
After each run it records the most recent session id
(`opencode session list --max-count 1 --format json`) in och's state file, so the next
run picks it up. If that id is no longer available (for example the opencode data volume
was cleared), `och` simply starts a new session.

- `och --new` — start fresh regardless of the stored id.
- `och --session ID` — resume a specific session.
- `och forget` — delete stored state, including the resume pointer.

---

## Per-project state

State is kept **outside** the project (no `<project>/.och/` anymore), under the XDG data dir:

```
$XDG_DATA_HOME/och/projects/<project-hash>/
  state.json     # template, externals, container name, lastSession, timestamps
  .gitignore     # contains "*"
```

`och` reuses the stored template and read-only externals; passing `-d` or `--template`
overrides them and rewrites the state. `och --fresh` ignores and rewrites state from
scratch, and `och forget [DIR]` deletes it. Projects that still have a legacy `.och/` are
read as before and migrated automatically on the next write (the old files are removed).

---

## Configuration

Everything lives in `~/.config/och/` (honouring `$XDG_CONFIG_HOME`). `och install` seeds
defaults: **built-in templates (`full`, `unity`) are kept in sync with the binary** and are
overwritten when they change, while your `opencode.json` and other config are only created
when missing. Run `och install` after upgrading to pick up template fixes.

```
~/.config/och/
  opencode.json          # opencode config, mounted read-only into the container
  secrets.example.env    # template for the optional secrets.env
  secrets.env            # optional; passed via --env-file (mode 600)
  keys/                  # per-provider secret files, mounted ro at /run/och/keys/ (700)
  templates/<name>/      # template folders
```

### Secrets

Prefer **key files** over environment variables. opencode supports
`{file:/run/och/keys/NAME}` substitution, and key files are not visible to
`docker inspect`. `secrets.env` (via `--env-file`) is supported as a secondary option for
providers that read environment variables, but it is less private.

```jsonc
// ~/.config/och/opencode.json
{
  "provider": {
    "anthropic": { "options": { "apiKey": "{file:/run/och/keys/anthropic}" } }
  }
}
```

`och config` opens this file in `$VISUAL`/`$EDITOR` (falling back to `nano`/`vi`).

---

## Templates

A template is a folder under `~/.config/och/templates/<name>/` selected with
`--template` (default: `full`). It holds a `template.json` and, optionally, a `Dockerfile`
and any extra files the template needs. Templates are read from disk at run time, so you
can add or edit them without rebuilding `och`.

```jsonc
{
  "name": "unity",
  "image": {
    "base": "ubuntu:24.04",
    "buildOnDemand": true,          // build from this folder's Dockerfile when missing
    "dockerfile": "Dockerfile",     // path within the template folder
    "pinEnv": "OCH_UNITY_IMAGE"     // if set, use that env var's image verbatim
  },
  "mounts": [
    { "source": "${PROJECT}/Assets", "target": "/workspace/main/Assets", "readonly": false, "create": true }
  ],
  "volumes": [
    { "name": "unity-home", "target": "/home/opencode/.local" }
  ],
  "env": ["UNITY_SERIAL", "UNITY_EMAIL"],
  "setup": [
    { "ifMissing": "command -v unity", "run": "curl -fsSL https://unity.com/install.sh | bash",
      "env": { "UNITY_CLI_SKIP_SETUP": "1" } }
  ],
  "license": {
    "mode": "personal",
    "check": "test -s $HOME/.local/share/unity3d/Unity/Unity_lic.ulf",
    "activate": "unity license activate --personal --accept-eula"
  }
}
```

**Conventions**

- `${PROJECT}` expands to the project directory; a leading `~` expands to `$HOME`.
- Files referenced by the template (for example `image.dockerfile`) are relative to the
  template folder, which is used as the Docker build context.
- Every field is optional; unknown fields are ignored (forward compatible).
- `setup[]` entries run once and are gated by `ifMissing` (idempotent on later runs).
- Images built on demand are tagged by a hash of the Dockerfile and base image, so recipe
  changes rebuild automatically. `pinEnv` lets you pin a prebuilt image verbatim.

### Project layouts

A template can declare that the agent sees **only part of the project**. Everything else is
container-only, and this is what makes the `unity` template safe to use while you have the same
project open in the Unity Editor on the host: the container and the host never share
`Library/`, `Temp/`, `Logs/` or build output.

```jsonc
{
  "project": {
    "manageGitIgnore": true,
    "shared": [
      { "path": "Assets" },                             // folder, read-write, created if missing
      { "path": "ProjectSettings" },
      { "path": "ProjectVersion.txt", "type": "file" }  // optional file, mounted only if present
    ],
    "private": ["Library", "Temp", "Logs"]              // container-only: never on the host
  }
}
```

- The project root is **not** bind-mounted: it is one och volume, so anything the toolchain
  writes to an undeclared path stays in the container.
- `shared` paths are the only host paths. A shared folder is shared **wholesale** — you can't
  exclude something inside it (a `private` path under a `shared` one is ignored); list exactly
  what you mean to share instead.
- `private` paths are mounted from empty directories in och's data dir
  (`$XDG_DATA_HOME/och/projects/<hash>/private/<name>`), so the toolchain writes there, never
  to the host project. Empty ones are removed again on a clean exit.
- With `manageGitIgnore`, missing `/Library`, `/Temp`, ... lines are added to the project's
  `.gitignore` (an existing `.gitignore` is otherwise never modified).
- Templates without `project` (`full`) bind the whole project writable.

`och doctor [DIR] --template NAME` reports what a run will mount and whether only the shared
paths come from the host.

### Built-in templates
| Template | Image | Notes |
|----------|-------|-------|
| `full`    | `ghcr.io/anomalyco/opencode:latest` | Stock opencode image, no build required. opencode data/state/cache on per-project volumes. |
| `unity`   | `ubuntu:24.04` built from `Dockerfile` | Node, opencode, Unity CLI. Shares only `Assets`, `Packages`, `ProjectSettings` and `ProjectVersion.txt`; `Library`/`Temp`/`Logs`/build output stay in the container, so the host can keep the project open in the Editor. |
| `dotnet`  | `mcr.microsoft.com/dotnet/sdk:10.0` built from `Dockerfile` | .NET SDK + git + opencode. Whole project mounted writable (no layout: root configs and `Directory.Build.props` etc. stay visible); NuGet + opencode state on volumes. |

### Unity licensing

The `unity` template targets Ubuntu 24.04 (the Unity CLI requires glibc ≥ 2.34 and rejects
musl). Personal licensing (`unity license activate --personal --accept-eula`) is free for
individuals and small organisations under **$200K USD** of revenue plus funding in the last
12 months; Unity Pro is required for closed platforms. `och` ships no license and
redistributes no Unity assets — each user activates under their own account, and only the
resulting license file is persisted. Unity CLI/license failures are surfaced as warnings
rather than hard failures, so the agent still starts.

---

## Uninstalling

```sh
och uninstall              # remove the binary (and the PATH block it added)
och uninstall --purge      # also delete ~/.config/och/ (config + secrets)
och uninstall --volumes    # also remove all Docker resources created by och (by label)
och uninstall ~/proj --volumes   # only the Docker resources for that project
```

Destructive flags prompt for confirmation unless `--yes`. Running `och uninstall` twice is
safe: the second run reports "nothing to remove" and exits `0`.

---

## Security

- Secrets stay out of process arguments where possible (`{file:}` key files); `secrets.env`
  is the documented, less-private fallback.
- All Docker resources are labelled `och.managed=true`; cleanup never globs by name.
- Containers run as your UID/GID, so host files are not left root-owned.
- The container sees only the project paths a template shares (plus `-d` externals and the
  read-only `~/.config/och/` config). Nothing else in your home directory is mounted.
- Mounting the Docker socket into a container grants host-daemon control — do so
  deliberately.
- `.env`, `*.env`, `*.pem`, `*.key` and similar files inside the project are readable by the
  agent. `och` warns about them on every run, `och doctor` lists them, and the `unity`
  template's managed `.gitignore` excludes them — move real secrets out of the project.

---

## Development

### Local build & install (fast loop)

```sh
scripts/dev-install.sh          # build + install `ochdev` to ~/.local/bin (fast, JIT)
scripts/dev-install.sh --aot    # NativeAOT single binary (slower, release-like)
scripts/dev-install.sh --run    # build, install, and print `ochdev version`
```

The dev build installs as **`ochdev`**, never `och`, so you can keep a stable `och`
installed and use `ochdev` to test your changes — handy when you're using `och` to develop
`och` itself. Re-run after code changes to refresh `ochdev`. Override the target with
`PREFIX=/some/dir scripts/dev-install.sh`. If `~/.local/bin` isn't on your PATH, the
script prints the line to add.

```sh
ochdev ~/proj --dry-run         # exercise your local build
```

### Manual commands

```sh
dotnet build och.sln                                   # build
dotnet test och.sln                                    # unit tests (no Docker)
OCH_TEST_DOCKER=1 dotnet test och.sln                  # + real-Docker integration tests
dotnet run --project src/Och.Cli -- --help             # run from source
dotnet run --project src/Och.Cli -- ~/proj --dry-run   # print the docker command
dotnet publish src/Och.Cli -r linux-x64 -c Release     # AOT binary
```

**Layout:** `Och.Cli` (presentation + composition root) → `Och.Application` (use cases and
abstractions, no I/O) ← `Och.Infrastructure` (Docker, filesystem, process adapters), plus
`Och.Tests`. Dependencies point inward only, so the product is fully unit-testable without
Docker.
