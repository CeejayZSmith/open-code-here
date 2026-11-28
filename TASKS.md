# och — task list

Open work items. Nothing here is implemented yet unless checked.

## Templates

### T1 — Separate built-in vs user template storage (XDG-correct)
Currently built-in templates are seeded into `~/.config/och/templates/`, which is user
config space, and `och install` overwrites them there. That's the wrong location and the
reason "install refreshes templates" feels unsafe.

- [ ] Move built-in templates to `$XDG_DATA_HOME/och/templates/` (default `~/.local/share/och/templates/`).
- [ ] Keep **user** templates in `$XDG_CONFIG_HOME/och/templates/` (default `~/.config/och/templates/`).
- [ ] `och install` refreshes built-in templates only; never touches user templates.
- [ ] Resolution for `--template NAME`: user dir first, then built-in dir (user shadows built-in).
- [ ] `och uninstall` removes only the data-dir built-ins (optionally), leaving user templates.
- [ ] Migration: existing files in `~/.config/och/templates/{full,unity}` that match built-in
      content can be dropped; ones the user edited should be left as user templates (or a
      one-time notice).
- [ ] `och config templates [NAME]` lists/opens both user and built-in locations distinctly.

### T2 — Rename the `full` template to `default`
`full` is a poor name (it implies "all features"). It is the default template used when no
`--template` is given.

- [ ] Rename built-in template folder/name `full` → `default`.
- [ ] Update `CommandLine` default (`template = "full"` → `"default"`), `Usage`, README, tests.
- [ ] Back-compat: treat `--template full` as an alias of `default` (warn, or silently map).
- [ ] Update any state files referencing `full` (.och/state.json) via alias when loading.

### T3 — Add support for user-defined templates
Let people author their own templates alongside the built-ins.

- [ ] User templates live in `$XDG_CONFIG_HOME/och/templates/<name>/` (see T1).
- [ ] `och install` never overwrites user templates.
- [ ] `--template NAME` resolves user templates first (shadowing built-ins by name).
- [ ] `och config templates <NAME>` creates/opens a user template folder for editing.
- [ ] Maybe: `och templates list` / `och templates new <NAME>` helpers.
- [ ] Validate user template.json with a clear error on bad JSON / missing fields.
- [ ] Docs: how to create, where they live, how they override built-ins.

### T4 — Read-only "local repo" template
A template that gives the agent the project directory (or arbitrary repo) **read-only**, for
inspecting/reviewing a codebase without letting the agent modify it.

- [ ] New built-in template (e.g. `readonly`) that bind-mounts `${PROJECT}` at `/workspace/main`
      with `"readonly": true`.
- [ ] Decide scope: whole project read-only vs. a named repo path the user points at.
- [ ] Since the mount is read-only, opencode can't write state into it — ensure data/state
      volumes (`~/.local`, `~/.local/share/opencode`, `~/.config/opencode`) still work.
- [ ] Consider allowing `-d` externals in addition (still read-only).
- [ ] Docs: when to use it (code review, exploration) and that edits will fail.

### T5 — Refuse to expose `.env`-like secret files (with confirm/override)
Both the unity template (now only `Assets`/`ProjectSettings`/`Packages`) and especially the
`full`/`default` template (whole project) can hand the agent any `.env`, `*.env`, `secrets.*`
etc. that live in the mounted tree. That can leak real secrets into the container/agent.

- [ ] On run, scan the resolved mount sources for sensitive filenames:
      `.env`, `.env.*`, `*.env`, `secrets.env`, `*.pem`, `*.key`, and anything in `.gitignore`
      patterns like `keys/`. (Decide exact list; reuse `.gitignore` entries as a hint.)
- [ ] If any are found in a **writable or readable** bind mount, **error out by default** with a
      clear list of offending paths and how to proceed.
- [ ] Override paths:
      - `--allow-secrets` flag (or `--unsafe`), and/or
      - an interactive confirmation prompt ("found N secret files the agent will be able to
        read; continue? [y/N]").
- [ ] Consider a `--exclude <glob>` / template `exclude[]` field to mask paths (e.g. mount with
      an overlay that hides them) rather than blocking entirely.
- [ ] Remember read-only mounts still *expose* secrets (agent can read them) — the check must
      apply to read-only bind mounts too, not just writable ones.
- [ ] Exit code: a detected secret without an override is a **usage/refusal** condition, so use
      exit code `2` (usage) — not `1` (generic). Confirm no override was supplied vs. the override
      being supplied but declining the interactive prompt (declining = `1`, aborted).
- [ ] Tests: detects `.env` in a mounted dir; errors without override (exit 2); proceeds with override.

## Server mode

### T6 — Run opencode as a headless server (`och serve`)
Today `och` always runs `docker run -it ... opencode` and attaches the TUI, so it only works
on the machine you're sitting at. Add a server mode: run opencode's HTTP server inside the
container, publish its port, and detach — so you can reach the same project from another
device (browser via a web UI, or the opencode mobile app) instead of (or alongside) the TUI.

- [ ] New command: `och serve [DIR]` (alias for `och DIR --serve`; `-d`, `-t/--template`,
      state/resume rules identical to a normal run). Keep plain `och` = TUI, unchanged.
- [ ] Port: `--port N` (default e.g. `4096` or `0` for auto). Publish as **loopback only by
      default** (`-p 127.0.0.1:N:N`) — phones/other devices need `--host 0.0.0.0` (or a specific
      address) to bind publicly, and that must be an explicit opt-in, not the default.
- [ ] Container flags in server mode: drop `-it`, keep `--rm` only if we don't need restarts;
      otherwise run detached (`-d`) with a stable name (`och-<project-hash>-serve`), reuse the
      existing `och.managed`/`och.project` labels, and print the URL to open.
- [ ] Container command: `opencode serve --hostname 0.0.0.0 --port <N>` (verify exact flags
      against the installed opencode version; keep them in one place so upgrades are easy).
- [ ] Lifecycle helpers: `och stop [DIR]` (stop+remove the serve container) and
      `och logs [-f] [DIR]`; `och status`-style output showing whether a server is running and
      on which port. Ensure `och uninstall --volumes` already covers it via labels.
- [ ] Avoid bind-mounting into the server container anything the TUI wouldn't get; same
      mounts, env-file, key files, template `setup`/`license` steps must still run first.
- [ ] Auth/security: opencode server may have no auth by default. Decide how to protect a
      non-loopback bind — at minimum warn loudly when `--host` is not loopback, ideally support
      the server's token/password option (or a documented reverse-proxy recommendation), and
      never publish secrets/keys beyond what the TUI already sees.
- [ ] Session continuity: a server run and a TUI run for the same project should share state
      (same volumes, same `.och/state.json` session pointer) so you can switch between them.
- [ ] `--dry-run` prints the resolved `docker run` argv for server mode (reuse
      `DockerArgvFormatter`; it currently hard-codes `-it`, so make that conditional).
- [ ] Docs: README section "Using from your phone / another device" — start `och serve
      --host 0.0.0.0 --port 4096`, open the web UI from the LAN (or over Tailscale/SSH tunnel),
      point the mobile app at that URL, plus the security caveats.
- [ ] Tests: argv for serve mode has no `-it`, has `-d`, has the `-p` publish and the
      `opencode serve` command; `--host` default is loopback; `och stop` targets the labelled
      container. Exit code for "port already in use" = `2` (usage) or `1` (decide and document).

## Project isolation

### T7 — Identify projects by a generated GUID stored in `.och`, not a path hash
Container and volume names are currently derived from a hash of the absolute project path
(`ProjectIdentity.Hash` → `och-<hash>`). That makes the identity depend on *where* the project
lives: `mv ~/a ~/b` and the project gets a brand-new container name and brand-new empty volumes
(everything looks lost, and the old volumes are orphaned), while two copies of the same tree at
different paths can never resolve to the same instance. Replace the hash with a GUID generated
once per project and persisted in `<project>/.och/`.

- [ ] Add a project id (GUID) field to `.och/state.json` (bump `ProjectState.Version`; load old
      files without an id as needing migration).
- [ ] Generate the id on first run in a directory and save it to `.och/state.json` **before**
      creating any container/volume, so a crash mid-run can't leave resources under an unrecorded id.
- [ ] Derive names from the id: container `och-<id>` and volume `och-<id>-<volumeName>`,
      replacing `ProjectIdentity.Hash` / `ContainerName` / `VolumeName`. Keep them valid Docker
      names (GUID hex, e.g. first 12 chars or the full 32).
- [ ] Keep the project id stable across templates, `--fresh`, and `och forget`-safe semantics
      (decide: `och forget` deletes `.och/`, so it drops the id — document that this orphans
      the old volumes, or have forget preserve the id / warn).
- [ ] Moving/copying: moving the project directory keeps `.och/`, so the same containers and
      volumes are reused. Copying the directory duplicates `.och/` and therefore the id — decide
      and document the behaviour (share the instance? or `--fresh`/a new id on copy detection).
      At minimum the id must never be derived from the path again.
- [ ] Migration from path-hash names: old `och-<hash>` containers/volumes exist. Detect the
      legacy hash for the current path, adopt (rename container, copy volumes via
      `CopyVolumeAsync`) into the new `<id>` names, then note the old ones as removable. Must be
      idempotent and skipped when no legacy resources exist.
- [ ] Revisit legacy template-scoped volume adoption (`RunPipeline` copying `och-<template>-<volume>`
      into a new volume) — cross-project copy; make it opt-in or drop it (see isolation findings).
- [ ] `och uninstall --volumes` / per-project cleanup must keep working via labels
      (`och.project=<id>` now carries the GUID instead of the hash).
- [ ] Isolation check: two independent projects get distinct ids and fully disjoint containers,
      volumes and session pointers; copying a project still gives two independent instances
      after `--fresh`.
- [ ] Tests: first run writes a GUID; second run reuses it; moving the dir (simulated by changing
      the path while keeping `.och/state.json`) keeps the same container/volume names; missing or
      malformed id regenerates safely; legacy hash names are migrated once.

### T8 — `och list` / `och rm`: inspect and clean up containers and volumes
Today the only cleanup path is `och uninstall --volumes`, which is global (all projects at
once) and only available at uninstall time. There is no way to see what och has created across
projects, and no way to remove one project's instance while keeping the rest. Add listing and
targeted deletion, both per project and system-wide.

- [ ] `och list` (alias `och ls`): enumerate all `och.managed=true` containers and volumes via
      **label filters only** (never name globbing). For each project show: project path (from
      the id → path mapping, or best effort when `.och/state.json` is gone), project id, template,
      container name, running/stopped state, volumes and their sizes if cheaply obtainable,
      last-session timestamp.
- [ ] Orphans section: containers/volumes labelled `och.managed=true` whose project id no longer
      maps to an existing `.och/state.json` (e.g. directory deleted or moved) — like
      `docker system df` but och-scoped.
- [ ] Default output should be a compact table; `-a/--all` includes stopped containers and
      volumes; `--json` for scripting.
- [ ] Per-project delete: `och rm [DIR]` removes that project's container and volumes
      (and `--keep-volumes` to drop only the container). Resolve the project via `.och/state.json`
      id; from anywhere by id (`och rm --id <guid>` or the short name shown in `och list`).
- [ ] System-level delete: `och rm --all` (every och-managed container + volume on the host) and
      `och rm --orphans` (only unreferenced ones). Keep `och uninstall --volumes` consistent with
      these (same code path / labels).
- [ ] Confirmation rules: destructive by default prompts with a summary of what will be deleted
      (counts + names); `--yes` to skip. Never delete resources for other projects implicitly.
      Decide exit codes (declined prompt = `1`, bad args = `2`).
- [ ] Safety: refuse while a container is running unless `--force`/`--yes` (stop then remove), and
      never touch non-`och.managed` resources even if they match a name pattern.
- [ ] Interaction with T7: everything keys off `och.project=<guid>`; `och list` must still show
      and allow removing legacy path-hash resources (marked `legacy`) until migration or delete.
- [ ] `och list` should also surface `och serve` instances (T6) with their published port.
- [ ] Docs: README section listing `och list`, `och rm [DIR]`, `och rm --all/--orphans`, and how
      they relate to `och uninstall --volumes`.
- [ ] Tests: listing picks up labelled containers/volumes from two projects; `och rm DIR` removes
      only that project's resources; `--orphans` removes only unreferenced; confirmation prompts
      and `--yes`; unlabelled resources are never removed.

## Housekeeping / known issues
- [ ] Unity template: the Unity CLI installer already adds its own opencode skills to the
      image, so no extra skills setup step is needed. If we ever re-add one, it must be
      non-interactive (the `npx skills add` menu hangs without a TTY) and its `ifMissing`
      guard must match the real path (`$HOME/.config/opencode/skills/unity-*`).
- [ ] `och uninstall --volumes` should also remove built-in template data? (Decide; likely yes with `--purge`.)
- [ ] Unity `LICENSE`: verify `unity license activate --personal` flow with a real account;
      currently warned-not-fatal, needs an end-to-end check.
- [ ] Consider `och doctor` (docker reachable, config paths, template resolution) — optional.
