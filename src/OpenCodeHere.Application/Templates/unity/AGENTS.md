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

Check with `unity license status`. If no license is active, do **not** try to fix it
yourself or ask for credentials: the Unity CLI has no password sign-in, and activation
needs the user's account. Tell the user which path fits and let them choose:

- `unity auth login` — prints a URL; the user signs in. Required before a *subscription*
  serial can be activated.
- `unity license activate --serial <serial>` — works without sign-in for perpetual/legacy
  serials only.
- `UNITY_LICENSE_FILE` (a `.ulf`) is activated automatically by the container on start.

Never put credentials in project files or commit them.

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
