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
- `och DIR -d DIR2 [-d DIR3 ...]` — extra directories mounted **read-only** at
  `/workspace/external/NAME`.
- `och --template NAME DIR` — instantiate a template from
  `~/.config/och/templates/NAME.json`.
- `och config [templates|NAME|FILE]` — open config/template/file in `$EDITOR`.
- Installer seeds default config + templates; user edits are never overwritten.
- One thing each: simple, idempotent, easy to uninstall completely.

Non-goals (for now): Windows/macOS; non-Docker runtimes; a plugin system; a web UI.

---

## 2. Stack & distribution

- **Language:** C# on **.NET 8+**, published with `PublishAot=true` → one
  self-contained native binary (users need no .NET runtime; only the build host
  needs the SDK).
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
    full.json              # seeded default
    unity.json             # seeded default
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

## 4. Template JSON schema

A template is a JSON file in `~/.config/och/templates/`. `--template NAME` loads
`NAME.json`. With no `--template`, the `full` template is used.

```jsonc
{
  "name": "unity",
  "image": {
    "base": "ubuntu:24.04",       // image to pull/build from
    "buildOnDemand": true,        // build from the embedded Dockerfile if missing
    "pinEnv": "OCH_UNITY_IMAGE"   // if set, use that env var's image verbatim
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
- Every field is optional; unknown fields are ignored (forward compatible).
- `setup[]` entries run once, gated by `ifMissing` (idempotent on later runs).
- `full.json` is simply:
  `{ "name": "full", "image": { ...stock opencode image... },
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
  "createdAt": "2026-01-01T00:00:00Z"
}
```

Behavior:

- Present → **reuse** stored template + externals (read-only flags preserved).
- Flags on a later run (`-d`, `--template`) **override** and rewrite state, printing a
  one-line notice.
- `och --fresh` ignores existing state and rewrites it.
- `och forget` deletes `.och/`.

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
och [DIR]                    # run (cwd if omitted)
och DIR -d DIR2 [-d DIR3]    # extra read-only dirs
och --template NAME DIR      # use a template
och -c, --create             # create missing template dirs
och --no-pull                # don't pull the image if missing
och --fresh                  # ignore .och state and rewrite it
och config [templates|NAME|FILE]   # edit config/template/file
och forget                   # delete .och/ in this project
och install [--modify-path]  # seed config/templates + place binary
och uninstall [--yes] [--volumes] [--purge]
och version
och help
```

### `och install`

- Places the binary in `~/.local/bin` (or `--prefix`).
- Seeds `opencode.json`, `templates/full.json`, `templates/unity.json`,
  `secrets.example.env` — only if absent.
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
```

- `setup[]` and the license step run as short-lived one-shot containers with the same
  labels, volumes, and env, so installed tools/skills/licenses persist.
- Image acquisition: `full` pulls the stock opencode image (`--no-pull` honored);
  `unity` builds from an embedded Dockerfile on `ubuntu:24.04` (glibc base + opencode
  glibc build + Node + Editor runtime deps), tagged by a hash of the recipe so recipe
  changes rebuild automatically; `pinEnv` lets a user pin a prebuilt image.

---

## 9. Project layout (new)

```
src/och/
  och.csproj                 # net8.0, PublishAot, JsonSerializerContext, InvariantGlobalization
  Program.cs                 # dispatch
  Cli/Args.cs                # argument parsing
  Config/Paths.cs            # XDG paths, seeding, editor launch
  Templates/Template.cs      # model + loader + ${PROJECT}/~ expansion
  Templates/State.cs         # .och/state.json read/write
  Docker/Runner.cs           # docker args, run, labels, uid/gid, volumes, env
  Docker/Image.cs            # pull / build-on-demand / recipe-hash tag / pinEnv
  Commands/{Run,Install,Uninstall,Forget,Config,Version}.cs
templates/
  full.json
  unity.json
  unity.Dockerfile           # embedded resource
scripts/
  bootstrap.sh               # curl|sh: download release binary, verify sha256, run install
secrets.example.env
README.md
.github/workflows/release.yml  # build AOT (linux-x64/arm64), publish release + bootstrap
```

---

## 10. Implementation order

1. Scaffold `src/och` (AOT csproj + source-gen JSON context).
2. Paths + seeding (`och install` logic) with embedded default templates.
3. Arg parser + dispatch + `help`/`version`.
4. Template loader + `${PROJECT}`/`~` expansion; `.och/state.json` read/write
   (reuse / override / `--fresh`).
5. Docker runner (args, labels, UID/GID, volumes, env, config/keys mounts).
6. Image acquisition (pull vs on-demand build, recipe-hash tag, `pinEnv`).
7. Run pipeline: setup hooks + Unity license step with `ifMissing` gating.
8. `uninstall` (label-based container/image/volume cleanup, `--purge`, `--volumes`,
   double-run safe); `forget`.
9. `bootstrap.sh` + release workflow.
10. `README.md`: install, `och`, `-d`, `--template unity`, `.och` semantics, template
    reference, Unity licensing (personal + serial + eligibility), secrets, uninstall.
11. Verify: `dotnet publish -r linux-x64 -c Release` builds AOT; `help`/`version` work;
    a dry-run prints the expected docker args for `full` and `unity`; `uninstall` twice
    is clean.

---

## 11. Constraints & assumptions

- **Linux only** for now; Unity image is **Ubuntu 24.04** (may be slimmed later).
- Build requires the .NET 8 SDK and Docker; the released binary requires only Docker.
- Secrets stay out of the environment where possible (`{file:}` substitution); the
  `secrets.env` fallback is documented as less private.
- Unity CLI/license failures are **warnings**, not hard failures, so the agent still
  starts and can report/fix; the glibc gate on the Unity image is a hard requirement.
