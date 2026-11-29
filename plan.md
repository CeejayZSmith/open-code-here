# och — plan

`och` (or `open-code-here`) runs [opencode](https://opencode.ai) inside a Docker container
against a project directory, giving each project its own isolated container, volume, and
session.

Only one thing to remember:

```sh
och                                            # run opencode for the current directory
och --project-directory ~/code/project         # run opencode for a specific directory
```

Run it again and it opens a fresh session in the same container and volume. The project
directory is mounted read-write; nothing else on the host is.

Built from scratch on .NET 10. Greenfield: no compatibility with the previous
implementation is required.

---

## Goals

- **One command, no setup.** `och` creates what it needs in `.och/` on first run.
- **Per-project isolation.** Each project directory gets its own container and its own
  Docker volume. Two projects can run at the same time; they never share data.
- **Sessions persist in the container's volume.** `och` does not track session ids; switch
  back to a session from inside opencode.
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
OpenCodeHere.slnx
Directory.Build.props
Directory.Packages.props
global.json
src/
  OpenCodeHere.Core/                 the application: domain + use cases + ports. No Docker, no Console.
  OpenCodeHere.CLI/                  command API, argument parsing, help. No Docker.
  OpenCodeHere.Application/          executable. Composition root + Docker/FS adapters.
plan.md
README.md
```

```text
OpenCodeHere.Application ──▶ OpenCodeHere.CLI ──▶ OpenCodeHere.Core
```

- `OpenCodeHere.Core` knows nothing about how commands are parsed or how Docker is invoked.
- `OpenCodeHere.CLI` knows nothing about Docker; it only calls into `OpenCodeHere.Core`.
- `OpenCodeHere.Application` is the only project that touches `Console`, environment, UID, and processes.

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
```

### `config.json`

```jsonc
{
  "version": 1,
  "projectId": "3f2a9c1e-5b2d-4f8a-9c71-0d2e6b4a8f11",
  "template": "dotnet"
}
```

- `projectId` is a random GUID generated once, on first run, and never regenerated.
- It is machine-local: another machine running `och` on the same checkout gets its own
  `.och/` and therefore its own container and volume.
- `template` records the chosen template so plain `och` keeps using it; absent means the
  stock image.

`och` writes `.och/` only at init and when the template changes, so nothing depends on
opencode exiting cleanly. Sessions are not remembered — switch back to one from inside
opencode.

The file is loaded and created through a single `IProjectStore` port; JSON uses a
source-generated serializer so NativeAOT stays an option later.

---

## Templates

Templates package per-stack overrides. They live in the data directory,
`$XDG_DATA_HOME/och/templates/<name>` (default `~/.local/share/och/templates/<name>`), with
user templates in `$XDG_CONFIG_HOME/och/templates/<name>` (data dir wins on a clash).

```text
<data>/och/templates/dotnet/
  template.json        # required: { "name", "description" }
  Dockerfile           # optional: built as och-template-<name>
  opencode.json        # optional: replaces the user-level mount
  AGENTS.md            # optional: installed as the container's global AGENTS.md
  keys/                # optional: replaces the user-level keys mount
```

- Built-ins are embedded in the executable and installed into the data dir. They belong to
  the binary, not the user: `install.sh` clears and re-extracts them on every install, so
  upgrades always ship the current set. User templates live under the config dir and are
  left alone. v1 ships `dotnet` and `unity`.
- `opencode.json` and `keys/` **replace** the user-level ones rather than merging.
- A `Dockerfile` is built on demand (`docker build --file ... --tag och-template-<name>`)
  and its image replaces the stock one; without one the stock image is used.
- `dotnet` ships a Dockerfile adding the .NET 10 SDK (`apk add` from the Alpine 3.23
  community feed, since 3.24 has no .NET 10). No skills or `opencode.json` override: the
  model already knows dotnet, and the user's own opencode config stays in effect.
- `unity` builds Ubuntu 24.04 (the Unity CLI requires glibc). It installs the glibc
  opencode build, the Unity CLI, `xvfb` and the Editor's shared libraries. The Editor is
  not baked in; the agent installs the project's version into the volume. Unity's official
  skills are fetched from `Unity-Technologies/skills` at image build time.
- A template's env file lives at `<config>/och/templates/<name>/.env` and replaces the
  global `secrets.env`, so Unity credentials stay per-template.
- A template's `AGENTS.md` is mounted read-only as the container's global
  `~/.config/opencode/AGENTS.md`.
- The chosen template is persisted in `.och/config.json`. Passing a different `--template`
  prompts to switch; `--allow-template-switch` skips the prompt and non-interactive stdin
  refuses.
- `och rebuild` rebuilds the image with `--no-cache`, force-removes the named container,
  and runs. The volume is untouched, so sessions survive.
- Designed to grow: directory mappings (mounting select subdirectories instead of the
  whole project) will live in `template.json`. Nothing is built for that yet.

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
och init                 initialize the project directory (creates .och/)
och init --template T    initialize with a template
och                      run opencode (current directory if omitted)
och --project-directory DIR   run a specific project directory
och --template T         run with a template (prompts to switch if it differs)
och rebuild              rebuild the image and container, then run
och destroy              remove the project's container
och destroy --volumes    also remove the project volume (deletes opencode data)
och exec -- <command>    run a command inside the project's running container
och info                 show the project's container, volume, template, and image
och --dry-run            print the docker command that would run, and exit
och version              print version
och help                 print help
```

The project directory is always an explicit `--project-directory` option; a bare path is
rejected so a typo cannot silently start a container in the wrong place.

`och` refuses to run in a directory that has not been initialized with `och init`; it
fails like git does (a `fatal:` line plus a hint suggesting `och init <dir>`). `och init`
is idempotent and does nothing if `.och/` already exists.

`och` with an argument always routes to `run` (the default command). Exit codes:

| code | meaning                          |
|------|----------------------------------|
| 0    | ok                               |
| 1    | error                            |
| 2    | usage error                      |
| 3    | missing dependency (Docker)      |
| 128  | not an initialized project       |

---

## Command API (`OpenCodeHere.CLI`)

Adding a command should be a few lines, with usage and help derived from the same
definition so they cannot drift. Class handlers and function handlers are both supported.

### Core types

```csharp
namespace OpenCodeHere.CLI;

public sealed record CommandContext(ICLIWriter Out, ICLIWriter Err, CancellationToken CancellationToken);

public interface ICLICommand<in TArgs>
{
    ValueTask<int> ExecuteAsync(TArgs args, CommandContext context);
}

public sealed record RunArgs(string? ProjectDirectory, bool DryRun);
```

### Building the application

```csharp
var cli = CLIApplication.Create("och", "open-code-here")
    .Add(CommandBuilder.Create("run", "Run opencode for a project")
        .AsDefault()
        .WithOption("project-directory", "project directory (default: current)")
        .WithFlag("dry-run", "print the docker command and exit")
        .WithHandler((parsed, ctx) => new RunCommand(runner).ExecuteAsync(
            new RunArgs(parsed.Get("project-directory"), parsed.IsSet("dry-run")), ctx)))
    .Add(VersionCommand.Create());

return await cli.RunAsync(args, context);
```

- A function handler is `.WithHandler((parsed, ctx) => ...)`; commands set their own args from
  `ParsedArgs` (`Get(name)`, `IsSet(flag)`), so there is no reflection or binding magic.
- `ICLICommand<TArgs>` exists for commands that deserve a class (any real use case).
- `AsDefault()` makes bare `och` route to it.
- `ICLIWriter` abstracts stdout/stderr so commands are pure and testable.
- Unknown options produce a usage error (exit 2).

### Command implementations

```text
OpenCodeHere.CLI/
  CLIApplication.cs             routing, help, error → exit code
  CommandBuilder.cs             one command: flags, argument, parsing, usage
  CommandContext.cs             CommandContext + ICLICommand<TArgs>
  ParsedArgs.cs / UsageException.cs / ExitCodes.cs / CliWriter.cs
  Commands/RunCommand.cs        (class)
  Commands/RebuildCommand.cs    (class)
  Commands/InitCommand.cs       (class)
  Commands/DestroyCommand.cs    (class)
  Commands/HelpCommand.cs       (class; renders Help.cs)
  Commands/VersionCommand.cs    (function)
```

---

## Application (`OpenCodeHere.Core`)

```text
OpenCodeHere.Core/
  Projects/
    ProjectId.cs            random GUID; container + volume names
    ProjectConfig.cs        .och/config.json
    Project.cs              project directory + config
    IProjectStore.cs        exists / init / open; owns .och/ lifecycle
  OpenCode/
    OpenCodeRun.cs          everything needed to run one opencode session
    OpenCodeRunner.cs       use case
    IContainerRuntime.cs    port
  Config/
    IOpenCodeHereConfigStore.cs   paths + bootstrap of ~/.config/och, SecretInputs
  Abstractions/
    IFileSystem.cs, IEnvironment.cs, ICLIWriter.cs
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
    public required SecretInputs Secrets { get; init; }
    public IReadOnlyDictionary<string, string> Environment { get; init; } = ...; // TERM, etc.

    public const string HomeDirectory = "/och";
    public const string WorkspaceDirectory = "/workspace";
}
```

Identity is part of the model, so switching to a different user scheme later is a
contained change.

### `OpenCodeRunner` — the use case

```text
1. Resolve project directory (argument or cwd); fail if it does not exist.
2. ProjectStore.Open: load an initialized project, or fail (not initialized).
3. Resolve the template: recorded one, or --template (prompting on switch), and persist.
4. IOpenCodeHereConfigStore.Ensure; template opencode.json/keys replace those paths.
5. ITemplateImageBuilder.EnsureImageAsync: build the template Dockerfile if any.
6. Build OpenCodeRun from the above.
7. If --dry-run: render docker argv to stdout and return 0.
8. If rebuild: IContainerRuntime.RemoveContainerAsync.
9. IContainerRuntime.EnsureVolumeOwnedAsync(volume, uid, gid).
10. IContainerRuntime.RunInteractiveAsync(run) -> streams opencode; return its exit code.
```

---

## Container (`OpenCodeHere.Application`)

```text
OpenCodeHere.Application/
  Program.cs                  composition root (~20 lines, no DI container)
  Docker/DockerContainerRuntime.cs
  Docker/DockerArgvBuilder.cs  all argv construction lives here
  IO/PhysicalFileSystem.cs
  IO/JsonProjectStore.cs
  IO/JsonConfigStore.cs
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
  ghcr.io/anomalyco/opencode:latest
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
- `OpenCodeHere.Core` has no framework I/O; everything external is a port.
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
| Directory mappings      | new field on `template.json` → `OpenCodeRun` mounts              |
| Custom images per project | `config.json` field → `OpenCodeRun.Image`                       |
| User-authored templates | already read from `$XDG_CONFIG_HOME/och/templates`               |
| Extra directories (`-d`) | new `ContainerMount`s on `OpenCodeRun` + a `CommandBuilder` option |
| `och config`            | new `ICLICommand` in `OpenCodeHere.CLI`, use case in `OpenCodeHere.Core`           |
| `install` / `uninstall` | new commands; labels already on every resource                   |
| One container per project | check for `--name och-<guid>` before running                    |
