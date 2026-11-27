# HANDOFF — read this first

A fresh OpenCode instance is picking up implementation of **`och`** (see `PLAN.md`).
This file records what already exists, the environment situation, and exactly where to
continue. It supersedes conversation history from the previous session.

## What this project is

`och` is a small Linux CLI that runs [opencode] in a Docker container against a project
directory, with read-only extra mounts, reusable template folders (per-project images +
skills), session resume, and template seeding. Built as a .NET **NativeAOT** single
binary. **Full spec is `PLAN.md` — read all of it before coding.**

## Current status

- **Phase 0 (scaffold) DONE and now compiles** on .NET 10 (SDK 10.0.404): `dotnet build och.sln` succeeds.
- **Phase 1 (Application core) DONE** — Result types, models, abstractions, `RunProject`,
  `RunPipeline`, `SessionResolver`, `ProjectIdentity`, source-gen JSON. 16 unit tests green.
- **Phase 2 (CLI + dry-run) DONE** — hand-rolled parser, dispatch, exit codes, help/version,
  and `och --dry-run` prints the resolved `docker run` argv. 38 tests green.
  `PhysicalFileSystem`/`JsonConfigStore`/`JsonStateStore` were pulled forward from Phase 3.
- **Phase 3 (Infrastructure/Io) DONE** — seeding, editor, install/uninstall/config/forget, `--modify-path`.
- **Phase 4 (Docker adapters) DONE** — real `docker` runtime + image registry; integration tests pass.
- **Phase 5 (Run pipeline) DONE** — ordered steps, setup `ifMissing` gating, license warnings.
- **Phase 6 (Session resume) DONE** — capture/persist `lastSession`, resume on next run.
- **Phase 7 (Lifecycle) DONE** — uninstall confirm/binary removal, config, forget.
- **Phase 8 (Distribution) DONE** — `scripts/bootstrap.sh`, AOT verified; no CI workflow (per request).
- **Phase 9 (Docs + final verify) DONE** — README; 78 tests pass; AOT + dry-runs verified.
- **All phases complete.** See `TASKS.md` for the checklist.

### What exists on disk (Phase 0)

```
global.json                      # pinned to SDK 10.0.100 (rollForward latestFeature)
Directory.Build.props            # net10.0, LangVersion latest, nullable, ImplicitUsings,
                                 # InvariantGlobalization, TreatWarningsAsErrors in Release
och.sln                          # solution with the 4 projects added
.gitignore                       # already ignores bin/ obj/ publish/ etc.
PLAN.md                          # the spec
secrets.example.env              # placeholder env template (embedded into Cli)
templates/full/template.json     # stock opencode image, mounts ${PROJECT} writable
templates/unity/template.json    # ubuntu:24.04, buildOnDemand, dockerfile= Dockerfile, pinEnv
templates/unity/Dockerfile       # STUB — only ARG BASE_IMAGE + FROM + TODO comment
src/Och.Cli/Och.Cli.csproj       # Exe, AssemblyName=och, PublishAot, embeds ../../templates/**/* + secrets.example.env
src/Och.Cli/Program.cs           # placeholder Main printing "och (scaffold)", returns 0
src/Och.Application/Och.Application.csproj   # classlib, IsAotCompatible
src/Och.Infrastructure/Och.Infrastructure.csproj  # classlib, refs Application
tests/Och.Tests/Och.Tests.csproj # xunit, refs all three src projects
```

Project references are already wired per PLAN §9.2: `Cli -> App + Infra`, `Infra -> App`,
`Tests -> all`.

## Project is now .NET 10 (changed from 8)

`PLAN.md` may still say ".NET 8+"; the user decided to target **.NET 10**:
- `global.json` pins `10.0.100`
- `Directory.Build.props` uses `net10.0`
- test packages set to `Microsoft.NET.Test.Sdk` 17.12.0, xunit 2.9.2, xunit.runner.visualstudio 2.8.2
- When updating the plan/README, say ".NET 10". Verify NativeAOT publishing flags are still
  correct for net10 (they are unchanged: `PublishAot`, `StripSymbols`, `InvariantGlobalization`).

## Environment blocker (resolved by redeploy as root)

Previous sandbox runs as **uid 1000** and cannot create POSIX **named semaphores**
(`sem_open` -> ENODEV). NuGet's restore (`MergeRunner` / `NuGet-Migrations` mutex) and
`dotnet` first-run setup both crash with:

```
IOException: The system cannot open the device or file specified. : 'NuGet-Migrations'
```

This is the known issue in dotnet/runtime#91987, #136920, dotnet/dotnet-docker#7426.
Running as **root** fixes it. The instance was redeployed as root.

**First thing a new instance must do:** confirm the environment works:

```bash
id                                    # expect uid=0; if uid=1000, builds will still fail
cd /workspace/main && dotnet --version   # expect 10.x
dotnet build och.sln                  # expect success
```

If `dotnet --version` is not 10.x, install/select the .NET 10 SDK before proceeding.
If the build fails with the `NuGet-Migrations` error, stop and report — the code is fine,
the sandbox is not. (`dotnet` may need first-run sentinels under `~/.dotnet/` and a
`~/.nuget/NuGet/NuGet.Config`; root usually avoids the mutex entirely.)

## Where to continue

Follow `TASKS.md`. Order:

1. **Verify Phase 0 builds** (`dotnet build och.sln`) and fix any trivial compile errors.
   The placeholder `Program.cs` should be replaced as part of Phase 2.
2. **Phase 1 — Application core** (no I/O): `Result<T>`/`Outcome`, domain models
   (Template, ImageSpec, Mount, Volume, SetupStep, LicenseSpec, ProjectState,
   ContainerRunSpec, ImageBuildSpec), abstractions (IContainerRuntime, IImageRegistry,
   IFileSystem, IConfigStore, IStateStore, IEditor, IProcessRunner, IClock), and a pure
   `RunProject` use case; unit tests with fakes.
3. **Phase 2 — CLI + dry-run**: argv parser -> command records, dispatch, exit codes,
   help/version, a fake runtime so `och --dry-run` prints resolved docker argv without
   Docker. Golden test for `full`.
4. Then Phases 3–9 per the plan file.

## Decisions already made (assumed defaults from PLAN.md)

- CLI parsing: **hand-rolled** (AOT-safe, deterministic help, easy golden tests) — not
  System.CommandLine.
- Stock opencode image for `full`: currently `ghcr.io/sst/opencode:latest` in
  `templates/full/template.json` — **verify/confirm the correct published image** before
  finalizing (the plan left it as `<stock opencode image>`).
- Session-id capture runs in a short-lived container against the opencode data volume.
- `--fresh` rewrites state and clears `lastSession` but keeps the stored template.
- Missing `docker` binary/daemon -> exit code 3.
- Keep `Application` free of `docker`/`File.*`/`Process.*` (enforce by review; it only
  references abstractions).

## Conventions to keep

- `Result<T>` over exceptions for expected failures; exceptions only for programmer errors.
- All subprocess argv construction in Infrastructure, passed as argument lists (never shell strings).
- Source-generated `JsonSerializerContext`; `JsonUnmappedMemberHandling.Skip` on models.
- Idempotency everywhere; built-in templates track the binary (overwritten), user config is create-only; destructive ops need `--yes`/prompt.
- Every container/volume/image gets `och.managed=true` (+ `och.project=<hash>`) labels;
  uninstall filters by label, never by name glob.
- Conventional commits.

## Useful commands

```bash
dotnet build och.sln
dotnet test och.sln                       # unit tests (no Docker)
dotnet publish src/Och.Cli -r linux-x64 -c Release   # AOT binary
dotnet run --project src/Och.Cli -- --dry-run        # once Phase 2 lands
```

## Git

Repo at `/workspace/main`, branch history has the plan commits. Phase 0 files are mostly
**uncommitted** — check `git status` and commit the scaffold before starting Phase 1.
