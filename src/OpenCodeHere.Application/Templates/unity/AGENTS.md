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

Check with `unity license status`. Licensing is **opt-in**: the container activates from
`UNITY_LICENSE_FILE` or `UNITY_SERIAL` in the template's `.env`, and does nothing otherwise.

The Unity CLI has **no username/password sign-in** — do not ask the user for credentials or
try `--username`/`--password`. When a license is needed, tell the user which path fits:

- **Subscription serial** (e.g. `F4-…`): needs a one-time sign-in, then the serial:
  ```sh
  och exec -- unity auth login --insecure-storage   # prints a URL to open in a browser
  och exec -- unity license activate --serial <serial>
  ```
- **Perpetual/legacy serial**: `och exec -- unity license activate --serial <serial>` — no
  sign-in.
- **`.ulf` license file**: set `UNITY_LICENSE_FILE`; the container activates it on start.

**Finding the serial.** A subscription serial lives in the `Unity_lic.ulf` of a machine
that is already activated. If the user doesn't know it, give them the extraction command
for their host — search for `Main Value="` under `<Serial>`:

```sh
# Linux
grep -o 'Main Value="[^"]*"' ~/.local/share/unity3d/Unity/Unity_lic.ulf | sed 's/.*Value="//; s/"$//'
# macOS
grep -o 'Main Value="[^"]*"' "/Library/Application Support/Unity/Unity_lic.ulf" | sed 's/.*Value="//; s/"$//'
```

The result looks like `F4-XXXX-XXXX-XXXX-XXXX-XXXX`; it goes in `UNITY_SERIAL` in the
template's `.env` (`~/.config/och/templates/unity/.env`), after which the container
re-activates on every start. Never ask the user to paste the serial into the chat, and
never write it into the project.

`--insecure-storage` (or `UNITY_INSECURE_STORAGE=1`) is required in this container because
there is no system keyring; without it the login fails with `KEYRING_WRITE_FAILED`.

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
