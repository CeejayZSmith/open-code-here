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

## Housekeeping / known issues
- [ ] Unity template: the Unity CLI installer already adds its own opencode skills to the
      image, so no extra skills setup step is needed. If we ever re-add one, it must be
      non-interactive (the `npx skills add` menu hangs without a TTY) and its `ifMissing`
      guard must match the real path (`$HOME/.config/opencode/skills/unity-*`).
- [ ] `och uninstall --volumes` should also remove built-in template data? (Decide; likely yes with `--purge`.)
- [ ] Unity `LICENSE`: verify `unity license activate --personal` flow with a real account;
      currently warned-not-fatal, needs an end-to-end check.
- [ ] Consider `och doctor` (docker reachable, config paths, template resolution) — optional.
