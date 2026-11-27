# och

Run [opencode](https://opencode.ai) in Docker against any directory. Install once, use anywhere.

## Install

```sh
./install.sh                 # installs to ~/.local/bin
./install.sh --modify-path   # also add ~/.local/bin to PATH (rc file)
```

## Configure

Provider, model, and credentials are yours to choose — nothing is hardcoded.

```sh
och config        # open ~/.config/och/opencode.json in $EDITOR
```

The installed config is a minimal `{"$schema": ...}`. Add a provider block or
run opencode's own login. Credentials are referenced, not baked in. Ready-made
configs live in the repo: `opencode.example.json` (minimal) and
`opencode.deepinfra.json` (DeepInfra + DeepSeek model).

### Secrets

Put each secret in its own file and reference it with `{file:...}` so it never
lands in the environment or `docker inspect`:

```sh
printf '%s' 'sk-...' > ~/.config/och/keys/deepinfra
chmod 600 ~/.config/och/keys/deepinfra
```

Then in `~/.config/och/opencode.json`:

```json
"apiKey": "{file:/run/och/keys/deepinfra}"
```

`~/.config/och/keys/` is mounted read-only at `/run/och/keys/`. For providers
that only read env vars, `~/.config/och/secrets.env` is passed as `--env-file`
(less private; see the comments in that file).

## Use

```sh
och                       # current directory
och ~/project             # specific directory
open-code-here ~/project  # same thing
och --template unity ~/game
och ~/docs -d ~/src/mylib -d ~/src/core  # extra read-only directories
```

The chosen directory is mounted **writable** at `/workspace/main` and is the
working directory. Extra directories are mounted **read-only** at
`/workspace/external/NAME` (where `NAME` is the directory's basename), so
opencode can read other repos without being able to modify them.

Runs opencode as your UID/GID so files aren't created as root. Session data
lives in the `opencode-data` / `opencode-config` / `opencode-cache` /
`opencode-state` volumes.

### Extra directories

Give opencode access to other directories (e.g. source repos for the docs you
are writing) in two ways:

- **Per run**: `-d, --dir DIR` (repeatable). Mounted read-only.
- **Persistent**: list them in `~/.config/och/mounts`, one path per line
  (`#` starts a comment). Edit it with `och config mounts`.

```sh
och config mounts   # opens ~/.config/och/mounts in $EDITOR
```

Each extra is mounted at `/workspace/external/<basename>` read-only. Two extras
with the same basename (or one clashing with an existing `external` name) is an
error — rename one on disk.

### Options

- `-t, --template NAME` — access template. `full` (default) mounts the whole directory under `/workspace/main`; `unity` mounts only `Assets/`, `ProjectSettings/`, `Packages/` and sets up the Unity CLI (see [Unity template](#unity-template)).
- `-d, --dir DIR` — mount an extra directory read-only at `/workspace/external/BASENAME`. Repeatable.
- `-c, --create` — create missing template directories.
- `--no-pull` — don't pull the image if missing.
- `-h, --help`

### Unity template

`och --template unity ~/game` runs the agent with Unity's official **`unity`
CLI** in the container, so it can compile, run tests, build and drive a running
Editor instead of only editing files:

```sh
och --template unity ~/game
```

Inside the container the agent uses `unity` directly, for example:

```sh
unity test . --mode EditMode --output /tmp/results.xml   # run tests, NUnit report
unity run  . -- -executeMethod Builder.Build              # batch/headless compile
unity build . --target StandaloneLinux64 --output ./build
unity recompile                                          # compile check (running Editor)
unity command eval "return Application.version;"         # run C# in a live Editor
```

What the template sets up, and what persists:

- **Unity CLI** — installed into the container on first run, and Unity's
  opencode **skill + plugin** (`unity.js`) are installed automatically, so the
  agent gets the full Unity workflow docs and the skill stays in sync.
- **`opencode-unity` volume** — the CLI, installed Editors and the activated
  license survive between sessions (Editors are multi-GB, so this avoids
  re-downloading).
- **`opencode-unity-project` volume** — `Library/` persists so asset imports
  stay incremental; `Temp/` and `Logs/` are ephemeral and never persisted.

Requirements:

- **Nothing extra for the image.** The published opencode image is Alpine
  (musl), which can't run the glibc-only Unity CLI, so `och --template unity`
  builds a small **custom image** automatically on first use: a glibc base
  (Ubuntu 24.04) with the glibc build of opencode and the Unity Editor's Linux
  dependencies installed. The build happens once and is cached. To
  prebuild/push your own image instead, see [`Dockerfile.unity`](Dockerfile.unity)
  and set `OCH_UNITY_IMAGE`.
- A **Unity license**. `och` reads it from the environment and activates once,
  then reuses the persisted license file:

  ```sh
  # ~/.config/och/secrets.env (also used for provider keys)
  UNITY_SERIAL=XX-XXXX-XXXX-XXXX-XXXX-XXXX
  UNITY_EMAIL=you@example.com
  UNITY_PASSWORD=your-password
  ```

  For the free Personal license, run with `OCH_UNITY_PERSONAL=1` instead (it
  accepts the EULA automatically). To activate another way, run
  `unity license activate ...` inside the container. If no license is
  configured, `och` warns but still starts; tests/builds then fail until one is
  active.

The serial for `UNITY_SERIAL` can be extracted from an already-activated
`Unity_lic.ulf`:

```sh
cat Unity_lic.ulf | grep DeveloperData | sed -E 's/.*Value="([^"]+)".*/\1/' | base64 --decode
```


## Uninstall

```sh
och-uninstall            # keeps volumes
och-uninstall --volumes  # also remove session data/config/cache and Unity volumes
```

## Initial setup

Prerequisites: [Docker](https://docs.docker.com/get-docker/) and a running
Docker daemon.

1. Install the command:

   ```sh
   ./install.sh --modify-path
   ```

   Open a new terminal (or `source` your rc file) so `och` is on `PATH`.

2. Add a provider and model to the config:

   ```sh
   och config
   ```

3. Store any credentials under `~/.config/och/keys/` and reference them from
   the config with `{file:/run/och/keys/NAME}` (see [Secrets](#secrets)).

4. Run it:

   ```sh
   och
   ```

## DeepInfra setup

A complete DeepInfra config (with the `deepseek-ai/DeepSeek-V4.1-Flash-1017`
model) ships as `opencode.deepinfra.json` and reads the key from a key file.

1. Save your key to a secret file:

   ```sh
   mkdir -p ~/.config/och/keys
   printf '%s' 'YOUR_DEEPINFRA_KEY' > ~/.config/och/keys/deepinfra
   chmod 600 ~/.config/och/keys/deepinfra
   ```

2. Copy the DeepInfra config into place:

   ```sh
   cp opencode.deepinfra.json ~/.config/och/opencode.json
   ```

   It reads the key from `{file:/run/och/keys/deepinfra}`, which is your
   `~/.config/och/keys/deepinfra` mounted read-only.

3. Run:

   ```sh
   och
   ```

To use a different model or provider, edit the config with `och config` — the
scripts never hardcode a provider.
