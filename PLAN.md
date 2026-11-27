# Plan: `och` — run opencode against a directory in Docker (fresh project)

A small CLI that runs [opencode](https://opencode.ai) in a Docker container against a
project directory, with read-only access to extra directories and reusable
**templates** (per-project environments + skills). Built as a .NET NativeAOT
single binary. Linux only for now (Ubuntu base).

This is a new project. Nothing from any previous implementation is carried over.

---

## 1. Goals

- `och [DIR]` — defaults to `$PWD`. Mounts it **writable** at `/workspace/main` and
  runs opencode there, as the invoking user's UID/GID so files aren't root-owned.
  In a project with prior state, it **resumes the last session by default**
  (`och --new` for a fresh one).
- `och DIR -d DIR2 [-d DIR3 ...]` — extra directories mounted **read-only** at
  `/workspace/external/NAME`.
- `och --template NAME DIR` — instantiate a template folder from
  `~/.config/och/templates/NAME/` (its `template.json`, plus an optional Dockerfile
  and any extra files it ships).
- `och config [templates [NAME] | FILE]` — open config, a template folder, or a file in
  `$EDITOR`.
- Installer seeds default config + templates; user edits are never overwritten.
- One thing each: simple, idempotent, easy to uninstall completely.

Non-goals (for now): Windows/macOS; non-Docker runtimes; a plugin system; a web UI.

---

## 2. Stack & distribution

- **Language:** C# on **.NET 8+**, published with `PublishAot=true` → one
  self-contained native binary (users need no .NET runtime; only the build host
  needs the SDK).
- **Structure:** a solution of three projects — `Och.Cli` (presentation + composition),
  `Och.Application` (domain/use cases + abstractions), `Och.Infrastructure` (Docker,
  filesystem, process adapters) — plus `Och.Tests`. See §9.
- **JSON:** `System.Text.Json` with a source-generated `JsonSerializerContext`
  (AOT/trim-safe, no reflection).
- **Docker interaction:** shell out to the `docker` CLI via `System.Diagnostics.Process`.
- **UID/GID:** `getuid`/`getgid` via `[DllImport("libc")]`.
- **Distribution:** GitHub Releases publish AOT binaries per arch
  (`linux-x64`, `linux-arm64`) with SHA-256 checksums. A tiny `scripts/bootstrap.sh`
  (`curl … | sh`) downloads the binary to `~/.local/bin`, verifies the checksum, and
  runs the install step. Build-from-source (`dotnet publish`) is also supported for
  development. The bootstrap shell exists only because a binary cannot install
  itself before it exists.

---

## 3. Configuration & files

Config lives in `~/.config/och/` (honoring `$XDG_CONFIG_HOME`):

```
~/.config/och/
  opencode.json            # opencode config (edit with: och config)
  secrets.env              # optional env file, mounted via --env-file (mode 600)
  keys/                    # per-provider secret files, mounted ro at /run/och/keys/
  templates/
    full/                  # seeded default template folder
      template.json
    unity/                 # seeded default template folder
      template.json
      Dockerfile           # this template's image recipe
```

Rules:

- **Seeding never overwrites** existing files; it only creates what is missing.
- `secrets.env` is mode `600`; `keys/` is `700`.
- Secrets model: keep `{file:/run/och/keys/NAME}` substitution for best privacy
  (not visible to `docker inspect`); `secrets.env` is the secondary option for
  providers that read env vars.
- `opencode.json` is bind-mounted read-only over the config volume on every run so
  edits take effect immediately.

---

## 4. Template layout & schema

A template is a **directory** in `~/.config/och/templates/`, selected by
`--template NAME` (loads `templates/NAME/template.json`). With no `--template`, the
`full` template is used.

```
~/.config/och/templates/<name>/
  template.json     # required: the template definition (schema below)
  Dockerfile        # optional: build recipe for this template's image
  ...               # optional: any extra files (scripts, config, assets) a future
                    # feature needs, referenced by relative path from template.json
```

The folder form (rather than a single `NAME.json`) means each template can ship its
own Dockerfile and any additional files it needs, and is discoverable without
rebuilding the binary. Folders are read directly from disk at run time, so a user can
add or edit a template without recompiling `och`.

```jsonc
{
  "name": "unity",
  "image": {
    "base": "ubuntu:24.04",        // base image (used with Dockerfile, or pulled as-is)
    "buildOnDemand": true,         // build from this folder's Dockerfile if missing
    "dockerfile": "Dockerfile",    // path within the template folder (default: Dockerfile)
    "pinEnv": "OCH_UNITY_IMAGE"    // if set, use that env var's image verbatim
  },
  "mounts": [
    { "source": "${PROJECT}/Assets",          "target": "/workspace/main/Assets",          "readonly": false, "create": true },
    { "source": "${PROJECT}/ProjectSettings", "target": "/workspace/main/ProjectSettings", "readonly": false, "create": true },
    { "source": "${PROJECT}/Packages",        "target": "/workspace/main/Packages",        "readonly": false, "create": true }
  ],
  "volumes": [
    { "name": "och-unity",         "target": "/home/opencode/.local" },
    { "name": "och-unity-project", "target": "/workspace/main/Library" }
  ],
  "env": [
    "UNITY_SERIAL", "UNITY_EMAIL", "UNITY_PASSWORD",
    "UNITY_SERVICE_ACCOUNT_ID", "UNITY_SERVICE_ACCOUNT_SECRET"
  ],
  "setup": [
    {
      "ifMissing": "command -v unity",
      "run": "curl -fsSL https://unity.com/install.sh | bash",
      "env": { "UNITY_CLI_SKIP_SETUP": "1" }
    },
    { "run": "npx -y skills add Unity-Technologies/skills -a opencode -g" }
  ],
  "license": {
    "mode": "personal",
    "check": "test -s $HOME/.local/share/unity3d/Unity/Unity_lic.ulf",
    "activate": "unity license activate --personal --accept-eula"
  }
}
```

Conventions:

- `${PROJECT}` is replaced with the resolved project directory; a leading `~` / `~/`
  in any source expands to `$HOME`.
- Paths in `template.json` that point at extra files (e.g. `image.dockerfile`) are
  **relative to the template folder**, and the folder is copied to the Docker build
  context when building the image. Other extra files can be referenced the same way.
- Every field is optional; unknown fields are ignored (forward compatible). Unknown
  extra files in the folder are simply available for future features.
- `setup[]` entries run once, gated by `ifMissing` (idempotent on later runs).
- The `full` template ships **no** Dockerfile: it pulls the stock opencode image.
  Its `template.json` is simply:
  `{ "name": "full", "image": { "base": "<stock opencode image>" },
     "mounts": [ { "source": "${PROJECT}", "target": "/workspace/main", "readonly": false } ] }`.

### Unity template facts (verified)

- **Unity CLI install:** `curl -fsSL https://unity.com/install.sh | bash`.
  Requires **glibc ≥ 2.34** and rejects musl → the stock Alpine opencode image cannot
  run it, so the unity template uses an **Ubuntu 24.04** base.
- `UNITY_CLI_HOME` controls the install layout (`<home>/bin/unity`);
  `UNITY_CLI_SKIP_SETUP=1` suppresses the installer's own skill setup so we control it.
- **Official skills only:** `npx -y skills add Unity-Technologies/skills -a opencode -g`
  (Unity-maintained repo, opencode/Agent Skills compatible). Requires Node in the image.
- **Licensing (personal):** `unity license activate --personal --accept-eula`.
  Personal is free for individuals and small organizations under **$200K USD** of
  revenue + funding in the last 12 months; Pro is required for closed platforms.
  Serial auth uses `UNITY_SERIAL` / `UNITY_EMAIL` / `UNITY_PASSWORD`; service accounts
  use `UNITY_SERVICE_ACCOUNT_ID` / `UNITY_SERVICE_ACCOUNT_SECRET`. `och` ships **no**
  license and redistributes no Unity assets; each user activates under their own account
  and only the resulting `Unity_lic.ulf` is persisted.
- **Persistence:** Editor installs + license (`~/.local/share/unity3d`) and the project
  `Library/` live on named volumes so imports stay incremental and Editors aren't
  re-downloaded. `Temp/` and `Logs/` stay ephemeral.

---

## 5. Per-project state (`.och/`)

On first run in a project directory, `och` writes a small state file so re-running in
the same directory reuses the original template and read-only externals:

```
<project>/.och/
  state.json
  .gitignore        # contains "*" so state is never committed
```

```jsonc
{
  "version": 1,
  "template": "unity",
  "projectDir": "/abs/path",
  "externals": [
    { "source": "/abs/other", "target": "/workspace/external/other", "readonly": true }
  ],
  "containerName": "och-<hash>",
  "lastSession": "ses_abc123",   // opencode session id to resume; null if none yet
  "createdAt": "2026-01-01T00:00:00Z",
  "updatedAt": "2026-01-01T00:10:00Z"
}
```

Behavior:

- Present → **reuse** stored template + externals (read-only flags preserved).
- Flags on a later run (`-d`, `--template`) **override** and rewrite state, printing a
  one-line notice.
- **Resume by default:** when a project already has `.och/state.json` with a
  `lastSession`, `och` resumes that opencode session instead of starting a new one
  (see §7). `och --new` starts a fresh session; `och --fresh` ignores/rewrites state
  entirely (which also clears `lastSession`).
- `och` updates `lastSession`/`updatedAt` when the session ends so the next run in the
  same directory resumes it.
- `och forget` deletes `.och/` (and thereby the resume pointer).

---

## 6. Idempotency & repeat runs

Everything is safe to run twice:

- Containers are `--rm` and ephemeral per session.
- `setup[]` steps are gated by `ifMissing` (e.g. `command -v unity`, skill dir
  present, license file exists), so a second run does nothing instead of reinstalling.
- Volume ownership fix runs only when a sentinel file is absent.
- `och install` only creates missing files.
- `och uninstall` skips anything already gone and exits 0.

---

## 7. Commands

```
och [DIR]                    # run (cwd if omitted); resumes last session if present
och --new                    # start a new session (ignore lastSession)
och --session ID             # resume a specific opencode session ID
och DIR -d DIR2 [-d DIR3]    # extra read-only dirs
och --template NAME DIR      # use a template
och -c, --create             # create missing template dirs
och --no-pull                # don't pull the image if missing
och --fresh                  # ignore .och state and rewrite it (clears resume pointer)
och config [templates|NAME|FILE]   # edit config / a template folder / a file
och forget                   # delete .och/ in this project
och install [--modify-path]  # seed config/templates + place binary
och uninstall [--yes] [--volumes] [--purge]
och version
och help
```

### Session resume

- Default in an existing project: if `.och/state.json` has a `lastSession`, `och`
  resumes that session by launching opencode with `--session <id>` instead of a bare
  launch.
- First run (no state, or no `lastSession`): start a new session, then record its id.
- Capturing the id: the interactive TUI has no "print id on exit", so `och` records the
  id with `opencode session list --max-count 1 --format json` (the most recent session
  for the project) after the run. For `opencode run`/`mini` invocations, the id is
  taken from the command output/`--format json`.
- `och --new` starts a fresh session even if a pointer exists.
- `och --session ID` resumes the given session explicitly.
- If the stored session id no longer exists (e.g. the opencode data volume was wiped),
  `och` warns and starts a new session instead of failing.
- Session data lives in the opencode data volume (`/home/opencode/.local/share/opencode`),
  so it persists across runs; the pointer in `.och/state.json` ties the project to the
  last session. (`opencode run --continue` / `mini --continue` continue the latest
  session, which `och` can also use as a fallback when the id lookup is unavailable.)

### `och install`

- Places the binary in `~/.local/bin` (or `--prefix`).
- Seeds `opencode.json`, `secrets.example.env`, and the default template folders
  `templates/full/` and `templates/unity/` — only if absent (each folder contains its
  `template.json`, and `unity/` also its `Dockerfile`).
- Optional `--modify-path` appends a guarded PATH block to the shell rc.

### `och uninstall`

- Removes the binary and the PATH block it added.
- `--purge`: also deletes **all** config & secrets under `~/.config/och/`.
- `--volumes`: also removes **all Docker resources created by och** — matched by
  labels (`och.managed=true`, `och.project=<hash>`), not by name globbing:
  `docker ps -aq --filter label=och.managed=true | xargs -r docker rm -f`, then
  remove images/volumes with the same label.
- Destructive flags prompt for confirmation unless `--yes`.
- Running twice: second run reports "nothing to remove" and exits 0.
- Default (no flags): removes only the binary + PATH block.

### `och config`

Opens something in `$EDITOR` (`$VISUAL`, else `$EDITOR`, else `nano`/`vi`):

- `och config` — `~/.config/och/opencode.json`.
- `och config templates` — prints the template folder path(s) so they can be edited.
- `och config templates NAME` — opens `~/.config/och/templates/NAME/`. Because a
  template is a folder, this uses the user's file manager / editor as a directory
  (e.g. `$EDITOR <dir>`, or `code`/`xdg-open` if that is the editor) so all files in the
  template (`template.json`, `Dockerfile`, extras) are visible. If the editor cannot
  open directories, fall back to `template.json`.
- `och config FILE` — opens a specific file.

Missing files/dirs are created (empty file, or a template folder is an error if it does
not exist — point the user at `och install` to seed defaults).

---

## 8. Docker run shape

The runner assembles roughly:

```
docker run --rm -it \
  --user <uid>:<gid> -e HOME=/home/opencode -w /workspace/main \
  --label och.managed=true --label och.project=<hash> \
  -v <dataVolume>:/home/opencode/.local/share/opencode \
  -v <stateVolume>:/home/opencode/.local/state \
  -v <configVolume>:/home/opencode/.config/opencode \
  -v <cacheVolume>:/home/opencode/.cache \
  -v <opencode.json>:/home/opencode/.config/opencode/opencode.json:ro \
  -v <keysDir>:/run/och/keys:ro \
  --env-file <secrets.env>            # when present
  <template mounts>                   # project + externals (read-only)
  <template volumes>                  # e.g. unity home + Library
  -e <forwarded env vars>             # template.env, when set
  <image>
  # session selection appended to the opencode command:
  #   default + lastSession present -> opencode --session <id>
  #   --new                         -> opencode            (fresh session)
  #   --session <id>                -> opencode --session <id>
```

- **Session selection:** resolve the resume target from `.och/state.json` + flags
  (`--new`, `--session`) and append the appropriate `--session <id>` (or none) to the
  opencode invocation. After the run, update `lastSession`/`updatedAt` in state.
- `setup[]` and the license step run as short-lived one-shot containers with the same
  labels, volumes, and env, so installed tools/skills/licenses persist.
- Image acquisition:
  - If the template folder contains a Dockerfile (`image.buildOnDemand`, default on)
    and no local image exists, `och` builds it with the **template folder as the build
    context** (so the Dockerfile and any extra files it references are available),
    passing `image.base` as a build arg. The image is tagged by a hash of the build
    context (Dockerfile + referenced files + base) so recipe changes rebuild
    automatically.
  - Otherwise the image is pulled (`image.base`); `--no-pull` is honored.
  - `full` has no Dockerfile, so it just pulls the stock opencode image.
  - `unity` ships a Dockerfile on `ubuntu:24.04` (glibc base + opencode glibc build +
    Node + Editor runtime deps).
  - `pinEnv` lets a user pin a prebuilt image verbatim (skips build/pull).

---

## 9. Architecture

The code is split into **three projects in one solution** so the CLI/parsing, the
application logic, and the concrete implementations stay independent and testable.
Dependencies point **inward only**: `Cli → Application ← Infrastructure`, and the
`Application` project never references Docker, the filesystem, or `System.Diagnostics`
directly.

### 9.1 Projects & responsibilities

```
src/
  Och.Cli/                       # presentation + composition root
    och.csproj                   # <OutputType>Exe</OutputType>, PublishAot, references the others
    Program.cs                   # entry point, DI container, wiring, top-level error handling
    Parsing/CommandLine.cs       # argv -> Command record (System.CommandLine or hand-rolled)
    Parsing/Commands.cs          # RunCommand, InstallCommand, UninstallCommand, ConfigCommand, ...
    Help/Usage.cs                # --help / --version text
    ExitCodes.cs                 # maps domain outcomes -> process exit codes

  Och.Application/              # domain + use cases; no I/O frameworks
    Och.Application.csproj       # classlib
    Models/                      # Template, Mount, Volume, SetupStep, LicenseSpec, ProjectState
    Abstractions/                # interfaces the infra implements:
                                 #   IContainerRuntime, IImageRegistry, IFileSystem,
                                 #   IConfigStore, IStateStore, IEditor, IProcessRunner, IClock
    Services/                    # use cases, pure orchestration over abstractions:
                                 #   RunProject, Install, Uninstall, Forget, EditConfig
    Sessions/                    # resume resolution logic (--session/--new/lastSession)
    Templates/                   # template parsing (JSON model) + ${PROJECT}/~ expansion
                                 #   + image-tag recipe hashing
    Results/                     # Result<T>/Outcome types (no exceptions for control flow)

  Och.Infrastructure/           # concrete adapters implementing Application abstractions
    Och.Infrastructure.csproj    # classlib
    Docker/DockerContainerRuntime.cs   # docker run/build/rm/volume, labels, uid/gid
    Docker/DockerImageRegistry.cs      # pull, build-on-demand, pinEnv
    Io/PhysicalFileSystem.cs           # XDG paths, atomic writes, chmod
    Io/JsonConfigStore.cs              # ~/.config/och seeding/reading
    Io/JsonStateStore.cs               # .och/state.json read/write
    Io/EditorLauncher.cs               # $VISUAL/$EDITOR
    Process/ProcessRunner.cs           # wrapper over System.Diagnostics.Process
    Seeding/CopiedResources.cs         # embedded default templates/config
  Och.Tests/                    # xUnit unit tests (Application with fakes) + a few integration
templates/                      # shipped defaults (embedded into Cli via resources)
  full/template.json
  unity/{template.json,Dockerfile}
scripts/bootstrap.sh            # curl|sh: download AOT binary, verify sha256, run install
secrets.example.env
README.md
.github/workflows/release.yml   # build AOT (linux-x64/arm64), publish release + bootstrap
```

### 9.2 Dependency rule & why

- `Och.Application` holds **all decisions** and depends only on its own abstractions.
  It is where the resume rules, template resolution, idempotency checks, and Docker
  argument *intent* live.
- `Och.Infrastructure` implements those abstractions against Docker/filesystem/process.
  Swapping Docker for Podman later, or the filesystem for a test double, means a new
  adapter — no change to use cases.
- `Och.Cli` only parses argv, wires the concrete implementations into the use cases,
  and maps results to exit codes/console output. It is the single composition root.
- Net effect: **unit-test the whole product without Docker** by substituting the
  abstractions; integration tests hit real Docker only where needed.

### 9.3 Key abstractions (Application)

- `IContainerRuntime` — `Run(spec)`, `Build(spec)`, `Remove(filter)`, `ListManaged()`,
  `EnsureVolume(name, target)`; returns structured results, not exit codes.
- `IImageRegistry` — `EnsureImage(templateImage)` (pull vs build-on-demand vs pin),
  `Pull`, `Build(context, dockerfile, buildArg, label)`.
- `IFileSystem` — path/exists/read/write, atomic write (temp+rename), mode bits,
  expand `~`, resolve `${PROJECT}`.
- `IConfigStore` / `IStateStore` — load/save `opencode.json`, templates, `.och/state.json`.
- `IEditor`, `IProcessRunner`, `IClock` — for `och config`, subprocess calls, timestamps.

The command specs (`ContainerRunSpec`, `ImageBuildSpec`, …) are plain records in
`Application`, so infra adapters translate them into `docker` arguments.

---

## 10. Coding best practices

**Structure & correctness**
- Treat `Application` as the core: no `docker`, no `File.*`, no `Process.*` there — only
  abstractions. Enforce with a project reference check (no transitive infra reference).
- Prefer **`Result<TOutcome>` over exceptions** for expected failures (missing key, bad
  template, no docker); reserve exceptions for programmer errors. Map results to exit
  codes in `Cli`.
- Make the run pipeline a set of **small, ordered, idempotent steps** (resolve state →
  load template → ensure image → ensure volumes → setup hooks → license → run). Each
  step reports success/skip/failure; a failure stops the pipeline with a clear message.
- Keep **all subprocess argv construction in one place** (adapters) and pass args as
  argument lists, never shell strings — avoids quoting/injection bugs.

**AOT / JSON**
- Use a source-generated `JsonSerializerContext`; no reflection-based serialization.
- Enable `InvariantGlobalization`, trim-safe patterns, and `<TreatWarningsAsErrors>` in
  Release; run `dotnet publish -r linux-x64 -c Release` in CI to catch AOT breaks early.
- Parse templates with `JsonSerializer` into immutable records; keep unknown fields
  ignored (`JsonUnmappedMemberHandling.Skip`) for forward compatibility.

**CLI/UX**
- Deterministic exit codes (e.g. 0 ok, 1 generic, 2 usage, 3 missing dependency) and
  messages to `stderr`; data to `stdout`.
- `--help`/`--version` on every command; validate args in `Cli` before invoking use cases.
- A `--dry-run` that prints the resolved docker commands (great for tests and debugging).
- Idempotency everywhere; never destructive without `--yes` or a prompt.

**Testing**
- Unit tests over `Application` with fake abstractions (no Docker): template resolution,
  state reuse, resume selection, uninstall filters, idempotent setup gating.
- A thin integration suite (opt-in, tagged) that runs real `docker` against a tiny image.
- Golden tests for generated docker argv (`--dry-run` output snapshots).

**Security**
- Secrets never in argv/`docker inspect` where avoidable; prefer `{file:}`/env from a
  key file; keep `~/.config/och/keys` at `0600` and out of git.
- Apply an `och.managed=true` label to every container/volume/image so uninstall can find
  exactly what it created; never glob by name.
- Document that mounting the Docker socket grants host-daemon control.

**Repo hygiene**
- `Directory.Build.props` for shared settings (nullable, TreatWarningsAsErrors, LangVersion).
- `dotnet format`/`dotnet build -warnaserror` and `dotnet test` in CI.
- Conventional commits; tag releases; sign/publish checksums with the AOT binaries.

---

## 11. Implementation order

1. Scaffold the solution: `src/Och.Cli` (Exe, AOT), `src/Och.Application` (classlib),
   `src/Och.Infrastructure` (classlib), `src/Och.Tests` (xUnit); `Directory.Build.props`;
   project references per §9.2.
2. `Application`: models + abstractions + `Result` types; a `RunProject` use case that
   assembles a `ContainerRunSpec` from a template + state (no I/O).
3. `Cli`: argv parsing → command records, dispatch, `help`/`version`, exit-code mapping;
   wire a fake runtime to prove the pipeline end-to-end without Docker.
4. `Infrastructure/Io`: XDG paths, atomic writes, chmod, `JsonConfigStore`,
   `JsonStateStore`, `EditorLauncher`; seeded default template folders as embedded
   resources written on `install`.
5. `Infrastructure/Docker`: `DockerContainerRuntime` + `DockerImageRegistry` (pull vs
   on-demand build, recipe-hash tag, `pinEnv`, labels, uid/gid, volumes, env, config/keys
   mounts); add `--dry-run` printing the argv.
6. Run pipeline: setup hooks + Unity license step with `ifMissing` gating.
7. Session resume: resolve `--session <id>`/`--new` from state + flags; capture the
   session id (`opencode session list --max-count 1 --format json`) and update
   `lastSession` after the run; fall back to a new session if the id is gone.
8. `uninstall` (label-based container/image/volume cleanup, `--purge`, `--volumes`,
   double-run safe); `forget`.
9. `scripts/bootstrap.sh` + release workflow (AOT linux-x64/arm64, sha256, bootstrap).
10. `README.md`: install, `och`, `-d`, `--template unity`, `.och` semantics (incl.
    resume-by-default, `--new`/`--session`), template reference, Unity licensing
    (personal + serial + eligibility), secrets, uninstall.
11. Verify: `dotnet test` (unit, no Docker) passes; `dotnet publish -r linux-x64 -c
    Release` builds AOT; `help`/`version`/`--dry-run` work; a dry-run prints the expected
    docker argv for `full` and `unity` (including resume `--session <id>` vs. fresh);
    `uninstall` twice is clean.

---

## 12. Constraints & assumptions

- **Linux only** for now; Unity image is **Ubuntu 24.04** (may be slimmed later).
- Build requires the .NET 8 SDK and Docker; the released binary requires only Docker.
- Secrets stay out of the environment where possible (`{file:}` substitution); the
  `secrets.env` fallback is documented as less private.
- Unity CLI/license failures are **warnings**, not hard failures, so the agent still
  starts and can report/fix; the glibc gate on the Unity image is a hard requirement.
