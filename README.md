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
```

Runs opencode as your UID/GID so files aren't created as root. Session data
lives in the `opencode-data` / `opencode-config` / `opencode-cache` /
`opencode-state` volumes.

### Options

- `-t, --template NAME` — access template. `full` (default) mounts the whole directory; `unity` mounts only `Assets/`, `ProjectSettings/`, `Packages/`.
- `-c, --create` — create missing template directories.
- `--no-pull` — don't pull the image if missing.
- `-h, --help`

## Uninstall

```sh
och-uninstall            # keeps volumes
och-uninstall --volumes  # also remove session data/config/cache volumes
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
