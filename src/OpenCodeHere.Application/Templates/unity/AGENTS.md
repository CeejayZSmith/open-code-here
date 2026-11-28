# Unity environment

This container has the Unity CLI (`unity`) and opencode, but **no Unity Editor is
preinstalled**. Install the Editor version the project pins before anything else.

## Getting started

1. Read `ProjectSettings/ProjectVersion.txt` — it holds `m_EditorVersion`, e.g. `6000.0.47f1`.
2. Install that exact version: `unity install 6000.0.47f1` (add modules with `-m`, e.g.
   `-m linux-il2cpp android`). This downloads to the project volume and persists.
3. Verify with `unity editors -i`.

Never guess or upgrade the Editor version: the project's assets and packages expect the
pinned one.

## Licensing

The container tries to license Unity on start. Check with `unity license status`. If it is
not active, do not attempt to fix it yourself or supply credentials — tell the user, since
activation needs their account. Unity Personal generally cannot be activated unattended.

## Working with the project

- Prefer the Unity CLI and the installed agent skills over hand-editing assets. Scenes,
  prefabs, `.meta` files and `ProjectSettings/*.asset` are generated formats keyed by GUIDs;
  editing them as text corrupts references.
- The `unity-cli`, `unity-pipeline` and `unity-package-management` skills cover installing
  Editors, running the Editor, builds, tests and packages. Load them rather than guessing.
- Builds and Editor runs are headless; use `xvfb-run` when a command needs a display.
- `unity doctor` prints a diagnostic snapshot if something looks wrong.

## Conventions

- Commit `Packages/manifest.json`, `Packages/packages-lock.json`, `ProjectSettings/` and
  every `.meta` file alongside its asset.
- Keep generated output (`Library/`, `Temp/`, `Logs/`, `obj/`, `Build/`) out of git.
