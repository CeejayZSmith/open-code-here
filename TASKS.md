# och — implementation tasks

Derived from `PLAN.md`. Phases 0–2 are the first milestone (scaffold + end-to-end
`--dry-run` without Docker). Docker work follows in Phase 4. Target framework: .NET 10.
See `HANDOFF.md` for current progress.

## Phase 0 — Scaffold  (DONE — written, unverified by build)
- [x] T0.1 `Directory.Build.props` (nullable, LangVersion latest, TreatWarningsAsErrors in Release, InvariantGlobalization).
- [x] T0.2 Solution + `src/Och.Cli` (Exe, PublishAot), `src/Och.Application`, `src/Och.Infrastructure`, `tests/Och.Tests`; refs per §9.2.
- [x] T0.3 Pin SDK `10.0.100` (`global.json`); `dotnet build och.sln` succeeds on SDK 10.0.404 (0 warnings). AOT publish verified in Phase 9.

## Phase 1 — Application core (no I/O)  (DONE)
- [x] T1.1 `Result<T>` / `Outcome` types (`Results/Result.cs`, `Results/StepOutcome.cs`).
- [x] T1.2 Domain models: Template, ImageSpec, Mount, Volume, SetupStep, LicenseSpec, ProjectState, ContainerRunSpec, ImageBuildSpec.
- [x] T1.3 Abstractions: IContainerRuntime, IImageRegistry, IFileSystem, IConfigStore, IStateStore, IEditor, IProcessRunner, IClock.
- [x] T1.4 `RunProject` use case (+ `RunPipeline` step orchestration, `SessionResolver`, `ProjectIdentity`).
- [x] T1.5 Unit tests with fakes (16 passing).

## Phase 2 — CLI + dry-run (no Docker)  (DONE)
- [x] T2.1 argv parser -> command records (`Cli/Parsing/CommandLine.cs`, `Commands.cs`).
- [x] T2.2 dispatch, exit-code mapping, help/version (`CliRunner`, `ExitCodes`, `Help/Usage`).
- [x] T2.3 fake runtime wiring; `--dry-run` argv golden tests (`full`, resume vs fresh).
- [x] T2.4 arg validation -> exit 2.

> Note: `PhysicalFileSystem`, `JsonConfigStore`, `JsonStateStore` were pulled forward
> from Phase 3 to make `--dry-run` run against real config/state files. Seeding is a
> stub (T3.4 still pending).

## Phase 3 — Infrastructure / Io  (DONE, except PATH edit + AOT binary placement)
- [x] T3.1 XDG paths, atomic write, chmod, `~`/`${PROJECT}` expansion (`PhysicalFileSystem`).
- [x] T3.2 JsonConfigStore + JsonStateStore with source-gen JSON.
- [x] T3.3 EditorLauncher ($VISUAL/$EDITOR).
- [x] T3.4 Embedded default templates + secrets.example.env (`EmbeddedResourceSeeder`, exact logical names).
- [x] T3.5 `och install` seeds idempotently; `uninstall`/`config`/`forget` wired; seeding tests green.
- [ ] T3.6 (deferred) `--modify-path` rc edit and binary placement (belongs with distribution, Phase 8).

## Phase 4 — Docker adapters  (DONE)
- [x] T4.1 ProcessRunner (argv lists only).
- [x] T4.2 DockerContainerRuntime (run/build/rm/volume, labels, uid/gid, env, mounts).
- [x] T4.3 DockerImageRegistry (pull vs build, recipe-hash tag, pinEnv, --no-pull).
- [x] T4.4 Golden argv tests for `full` and `unity`; opt-in real-Docker integration tests pass.
- Stock image corrected to `ghcr.io/anomalyco/opencode:latest`.

## Phase 5 — Run pipeline  (DONE)
- [x] T5.1 Ordered pipeline steps with success/skip/failure (docker→image→volumes→setup→license→run).
- [x] T5.2 setup[] ifMissing gating in one-shot containers.
- [x] T5.3 Unity license step (warnings, never fatal).
- [x] T5.4 Idempotency tests (setup gating, license already-active, activation failure).

## Phase 6 — Session resume  (DONE)
- [x] T6.1 Resume resolution (`--session` / `--new` / `lastSession`).
- [x] T6.2 Capture id via `opencode session list --max-count 1 --format json`; persist to state.
- [x] T6.3 Fallback: missing/captured-null id leaves lastSession unset → next run starts fresh.
- [x] T6.4 Tests + argv (resume vs fresh) + end-to-end persistence.

## Phase 7 — Lifecycle commands  (DONE, except --modify-path)
- [x] T7.1 `och uninstall` (label cleanup, --purge, --volumes, --yes prompt, double-run safe, default removes binary).
- [x] T7.2 `och forget`.
- [x] T7.3 `och config [templates|NAME|FILE]`.
- [x] T7.4 Tests (8 lifecycle tests).
- [ ] T7.5 (deferred) `--modify-path` rc edit → Phase 8.

## Phase 8 — Distribution  (DONE — no CI workflow, per request)
- [x] T8.1 scripts/bootstrap.sh (download, sha256 verify, install, run `och install`).
- [x] T8.2 `dotnet publish -r linux-x64` AOT verified: 3.9 MB self-contained binary (libc/libm only).
- [x] T8.3 `och install --modify-path` guarded, idempotent ~/.profile PATH block.
- [—] Release workflow intentionally omitted (user request).

## Phase 9 — Docs & final verify  (DONE)
- [x] T9.1 README.md (install, usage, .och semantics, template ref, Unity licensing, secrets, uninstall).
- [x] T9.2 Final gate: 78 tests (incl. 3 real-Docker integration) pass; Release build clean;
  AOT publish works (self-contained, libc-only); dry-run for `full` and `unity` correct
  (incl. recipe-hash tag + resume vs fresh); uninstall twice is clean.
- [x] Real Unity Dockerfile + full unity template.json (mounts, volumes, env, setup, license).
