# och — plan

`och` (or `open-code-here`) runs [opencode](https://opencode.ai) inside a Docker container
against a project directory, giving each project its own isolated container, volume, and
session.

Only one thing to remember:

```sh
och                 # run opencode for the current directory
och ~/code/project  # run opencode for a specific directory, from anywhere
```

Run it again and it **resumes the last session**. The project directory is mounted
read-write; nothing else on the host is.

Built from scratch on .NET 10. Greenfield: no compatibility with the previous
implementation is required.

---

## Goals

- **One command, no setup.** `och` creates what it needs in `.och/` on first run.
- **Per-project isolation.** Each project directory gets its own container and its own
  Docker volume. Two projects can run at the same time; they never share data.
- **Sessions resume.** The last opencode session id is remembered per project.
- **Your opencode config and secrets load automatically**, so models, providers, and API
  keys work without per-run flags.
- **Never run as root.** Containers run as the host UID/GID.
- **Small, honest v1.** Custom templates, extra mounts, and lifecycle commands come later
  and are designed for, not stubbed in.

## Non-goals (v1)

- Custom images or build recipes (planned extension point: `config.json` image field).
- Extra read-only directories (`-d`).
- `install` / `uninstall` / `doctor` commands.
- Enforcing one running container per project.

---

## Solution layout

```
och.sln
Directory.Build.props
Directory.Packages.props
global.json
src/
  Och.Core/                 the application: domain + use cases + ports. No Docker, no Console.
  Och.Cli/                  command API, argument parsing, help. No Docker.
  Och.Host/                 executable. Composition root + Docker/FS adapters.
plan.md
README.md
```

```text
Och.Host ──▶ Och.Cli ──▶ Och.Core
```

- `Och.Core` knows nothing about how commands are parsed or how Docker is invoked.
- `Och.Cli` knows nothing about Docker; it only calls into `Och.Core`.
- `Och.Host` is the only project that touches `Console`, environment, UID, and processes.

`global.json` pins SDK 10.0.x with `rollForward: latestFeature`.
`Directory.Build.props` sets `net10.0`, nullable, implicit usings, latest analyzers, and
`TreatWarningsAsErrors` in Release.

---

## `.och/`

Created in the project root on first run. **Never committed** — it is local development
environment state. `och` writes `.och/.gitignore` containing `*`.

```text
<project>/.och/
  .gitignore     # "*"
  config.json    # slow-changing project settings
  state.json     # changes every run
```

### `config.json`

```jsonc
{
  "version": 1,
  "projectId": "3f2a9c1e-5b2d-4f8a-9c71-0d2e6b4a8f11"
}
```

- `projectId` is a random GUID generated once, on first run, and never regenerated.
- It is machine-local: another machine running `och` on the same checkout gets its own
  `.och/` and therefore its own container and volume. Session ids are never carried
  between machines.
- Designed to grow: `template` / `image` overrides will live here.

### `state.json`

```jsonc
{
  "version": 1,
  "lastSession": "ses_..."
}
```

- `lastSession` is `null` until a session has been recorded.
- Only machine-specific, frequently-changing values go here, so `config.json` stays quiet.

Both files are loaded and saved through a single `IProjectStore` port; JSON uses
source-generated serializers so NativeAOT stays an option later.

---

## User configuration and secrets

All under `och`'s config directory (`$XDG_CONFIG_HOME/och`, default `~/.config/och`).

```text
~/.config/och/
  opencode.json     # your opencode config (models, providers, ...)
  keys/             # secret files referenced by opencode.json
  secrets.env       # optional environment-style secrets
```

### `opencode.json`

Mounted **read-only** so the container uses the same models and providers you use
outside it:

```
-v ~/.config/och/opencode.json:/och/.config/opencode/opencode.json:ro
```

Because `HOME=/och`, opencode finds it at `$HOME/.config/opencode/opencode.json`
automatically — no flags, no copying. If the file does not exist, nothing is mounted and
opencode starts with its defaults.

### `keys/`

Mounted **read-only** at a stable in-container path:

```
-v ~/.config/och/keys:/run/och/keys:ro
```

`opencode.json` references them with opencode's `{file:}` substitution, so secrets never
appear in process arguments or `docker inspect`:

```jsonc
{
  "provider": {
    "anthropic": { "options": { "apiKey": "{file:/run/och/keys/anthropic}" } }
  }
}
```

### `secrets.env`

Optional, passed via `--env-file` for providers that read environment variables:

```
--env-file ~/.config/och/secrets.env
```

This is the documented, less-private fallback: `--env-file` values are visible to
`docker inspect`. The file is never required; when absent, the flag is omitted.

### Bootstrapping the config directory

On each run, if the config directory is missing, `och` creates it with:

- `opencode.json` containing `{}` (only if missing; never overwrites yours)
- `keys/` at mode `700`
- `secrets.example.env` (only if missing) documenting the above

An explicit `och config` command to open these in `$EDITOR` is a later addition.

---

## Commands

```
och [DIR]        run opencode (current directory if omitted); resumes the last session
och --new        start a fresh session
och --dry-run    print the docker command that would run, and exit
och version      print version
och help         print help
```

`och` with an argument always routes to `run` (the default command). Exit codes:

| code | meaning                          |
|------|----------------------------------|
| 0    | ok                               |
| 1    | error                            |
| 2    | usage error                      |
| 3    | missing dependency (Docker)      |

---

## Command API (`Och.Cli`)

Adding a command should be a few lines, with usage and help derived from the same
definition so they cannot drift. Class handlers and function handlers are both supported.

### Core types

```csharp
namespace Och.Cli;

public sealed record CommandContext(ICliWriter Out, ICliWriter Err, CancellationToken CancellationToken);

public interface ICliCommand<in TArgs>
{
    ValueTask<int> ExecuteAsync(TArgs args, CommandContext context);
}

public sealed record RunArgs(string ProjectDirectory, bool NewSession, bool DryRun) : CliArgs;
```

### Building the application

```csharp
var cli = CliApplication.Create("och", "open-code-here")
    .Add(CommandBuilder.Create("run", "Run opencode for a project")
        .AsDefault()
        .WithArgument("dir", "project directory (default: current)", s => s)
        .WithFlag("new", "start a fresh session")
        .WithFlag("dry-run", "print the docker command and exit")
        .WithTypedHandler<RunArgs>((args, ctx) => new RunCommand(runner).ExecuteAsync(args, ctx)))
    .Add(versionCommand)
    .Add(helpCommand);

return await cli.RunAsync(args);
```

- `WithTypedHandler<T>` maps parsed arguments, options, and flags onto a `TArgs` record.
- A function handler is equally valid: `.WithHandler((parsed, ctx) => ...)`.
- `ICliCommand<TArgs>` exists for commands that deserve a class (any real use case).
- `AsDefault()` makes `och` and `och DIR` route to it.
- `ICliWriter` abstracts stdout/stderr so commands are pure and testable.
- Unknown commands or options produce a usage error (exit 2).

### Command implementations

```text
Och.Cli/
  CliApplication.cs
  CommandBuilder.cs
  CommandContext.cs / ICliCommand.cs / ParsedArgs.cs / ICliWriter.cs / CliWriter.cs
  Commands/RunCommand.cs          (class)
  Commands/VersionCommand.cs      (function)
  Commands/HelpCommand.cs         (generated from the builder)
  Help/Usage.cs
```

---

## Application (`Och.Core`)

```text
Och.Core/
  Projects/
    ProjectId.cs            random GUID; container + volume names
    ProjectConfig.cs        .och/config.json
    ProjectState.cs         .och/state.json
    IProjectStore.cs        load / create / save; owns .och/ lifecycle
  Sessions/
    SessionResolver.cs      explicit -> stored -> new
  OpenCode/
    OpenCodeRun.cs          everything needed to run one opencode session
    OpenCodeRunner.cs       use case
    IContainerRuntime.cs    port
  Config/
    IOchConfigStore.cs      paths + bootstrap of ~/.config/och
    SecretInputs.cs         resolved config file, keys dir, secrets.env
  Abstractions/
    IFileSystem.cs
    IClock.cs
  Results/
    Result.cs, FailureKind.cs
```

### `OpenCodeRun` — the whole intent of a run

```csharp
public sealed record OpenCodeRun
{
    public required string Image { get; init; }              // ghcr.io/anomalyco/opencode:latest
    public required string ProjectDirectory { get; init; }
    public required string ContainerName { get; init; }      // och-<guid>
    public required string VolumeName { get; init; }         // och-<guid>-data
    public required int Uid { get; init; }
    public required int Gid { get; init; }
    public string HomeDirectory { get; init; } = "/och";
    public string? SessionId { get; init; }                  // resume when set
    public required SecretInputs Secrets { get; init; }
    public IReadOnlyDictionary<string, string> Environment { get; init; } = ...; // TERM, etc.
}
```

Identity is part of the model, so switching to a different user scheme later is a
contained change.

### `OpenCodeRunner` — the use case

```text
1. Resolve project directory (argument or cwd); fail if it does not exist.
2. ProjectStore.Open: create .och/ (with .gitignore "*") and config.json if missing.
3. SessionResolver: resume state.lastSession unless --new.
4. OchConfigStore.Ensure: create ~/.config/och defaults if missing.
5. Build OpenCodeRun from the above.
6. If --dry-run: render docker argv to stdout and return 0.
7. IContainerRuntime.EnsureVolumeOwnedAsync(volume, uid, gid).
8. IContainerRuntime.RunInteractiveAsync(run)  -> streams opencode; wait for exit.
9. IContainerRuntime.CaptureLatestSessionAsync(run) -> state.lastSession, save state.json.
```

### Session capture

After a successful run, list sessions in the same container/volume:

```
opencode session list --max-count 1 --format json
```

Parse the first `id` and store it. Parse failures are a warning, not a run failure: the
next run simply starts a new session.

---

## Container (`Och.Host`)

```text
Och.Host/
  Program.cs                  composition root (~20 lines, no DI container)
  Docker/DockerContainerRuntime.cs
  Docker/DockerArgvBuilder.cs  all argv construction lives here
  Io/PhysicalFileSystem.cs
  Io/JsonProjectStore.cs
  Io/JsonConfigStore.cs
  Process/ProcessRunner.cs
  Process/UserIds.cs
```

### Invocation

The stock image runs as root with `HOME=/root` (`0700`). `och` never runs as root, so
the home directory is moved to a neutral path backed by the per-project volume.

Preparation, only when the volume is first created (the volume is empty and root-owned,
so it must be handed to the run user once):

```sh
docker run --rm --user 0:0 --entrypoint sh \
  -v och-<guid>-data:/och \
  ghcr.io/anomalyco/opencode:latest \
  -c 'chown -R <uid>:<gid> /och'
```

(The image's entrypoint is `opencode`, so the shell must be selected explicitly with
`--entrypoint sh`.)

Every run:

```sh
docker run --rm -it \
  --name och-<guid> \
  --user <uid>:<gid> \
  --security-opt no-new-privileges \
  -e HOME=/och \
  -e TERM=<host TERM> \
  -v <project>:/workspace \
  -v och-<guid>-data:/och \
  -v ~/.config/och/opencode.json:/och/.config/opencode/opencode.json:ro   # if present
  -v ~/.config/och/keys:/run/och/keys:ro                                  # if present
  --env-file ~/.config/och/secrets.env                                    # if present
  -w /workspace \
  --label och.managed=true --label och.project=<guid> \
  --entrypoint opencode \
  ghcr.io/anomalyco/opencode:latest [--session <stored>]
```

Notes:

- `TERM` is forwarded (defaulting to `xterm-256color`) — without it the TUI hangs.
- The Docker socket is **not** mounted; the project is the only read-write host path.
- `--rm` plus `--name` keeps the label-scoped cleanup story simple later.
- Non-root means files opencode writes into the project are owned by you.

---

## Failure model

- Expected failures return `Result<T>` with a `FailureKind` (`Usage`, `MissingDependency`,
  `Generic`); commands map them to exit codes. User errors never throw.
- Docker missing is `MissingDependency` with an actionable message.
- Progress and warnings go to stderr; command output goes to stdout.

## Conventions

- One file per concept; folders mirror namespaces.
- `Och.Core` has no framework I/O; everything external is a port.
- JSON via source-generated `JsonSerializerContext`.
- Linux-only: `SupportedOSPlatform("linux")`, UID/GID from libc.

---

## README outline

1. One paragraph on what `och` is.
2. Quickstart: `och`, `och ~/proj`.
3. "What `.och/` is" — local, never committed.
4. "Config and secrets" — `opencode.json`, `keys/`, `secrets.env`.
5. Isolation and security: per-project GUID container + volume, non-root, no Docker socket.

---

## Extension points (deliberately designed for, not built)

| Later feature           | Where it lands                                                   |
|-------------------------|------------------------------------------------------------------|
| Custom images/templates | `config.json` field → `OpenCodeRun.Image`; no CLI change needed  |
| Extra directories (`-d`) | new `ContainerMount`s on `OpenCodeRun` + a `CommandBuilder` option |
| `och config`            | new `ICliCommand` in `Och.Cli`, use case in `Och.Core`           |
| `install` / `uninstall` | new commands; labels already on every resource                   |
| One container per project | check for `--name och-<guid>` before running                    |
