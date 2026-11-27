# och

Run [opencode](https://opencode.ai) in a Docker container against a project directory,
with read-only extra directories, reusable **templates** (per-project images + skills),
and session resume. A single self-contained native binary (no .NET runtime required),
built with .NET NativeAOT. Linux only for now.

```
och [DIR]                  # run opencode in DIR (cwd if omitted), resuming the last session
och DIR -d DIR2 -d DIR3    # add read-only dirs at /workspace/external/<name>
och --template unity DIR   # use a template
```

## Install

Build from source (requires the .NET 10 SDK and Docker):

```sh
dotnet publish src/Och.Cli/Och.Cli.csproj -c Release -r linux-x64 -o publish
install -m 0755 publish/och ~/.local/bin/och
och install
```

Or use the bootstrap script from a release:

```sh
curl -fsSL <release-url>/bootstrap.sh | sh
```

`och install` seeds `~/.config/och/` (never overwriting existing files) and
`--modify-path` adds `~/.local/bin` to `~/.profile` (guarded, idempotent).

## Commands

```
och [DIR]                    run (cwd if omitted); resumes last session if present
och --new                    start a new session (ignore lastSession)
och --session ID             resume a specific opencode session ID
och DIR -d DIR2 [-d DIR3]    extra read-only dirs
och --template NAME DIR      use a template
och --fresh                  ignore .och state and rewrite it (clears resume pointer)
och --no-pull                don't pull the image if missing
och --dry-run                print the resolved docker commands and exit
och config [templates|NAME|FILE]   edit config / a template folder / a file
och forget [DIR]             delete .och/ in the project
och install [--modify-path]  seed config/templates + optionally amend PATH
och uninstall [--yes] [--volumes] [--purge]
och version | help
```

Exit codes: `0` ok, `1` error, `2` usage, `3` missing dependency (docker).

## Sessions

In a project with prior state, `och` resumes the last opencode session by default.
`och --new` starts fresh; `och --session ID` resumes a specific one. After each run the
most recent session id is recorded in `.och/state.json` (`opencode session list
--max-count 1 --format json`) so the next run resumes it. If the id is unavailable, the
next run simply starts a new session.

## Per-project state (`.och/`)

```
<project>/.och/
  state.json     # template, externals, container name, lastSession, timestamps
  .gitignore     # contains "*"
```

Present → reuse stored template + externals. Flags (`-d`, `--template`) override and
rewrite state. `och forget` deletes `.och/`.

## Configuration (`~/.config/och/`)

```
opencode.json          # opencode config, mount at /home/opencode/.config/opencode/opencode.json (ro)
secrets.env            # optional, mounted via --env-file (mode 600)
keys/                  # per-provider secret files, mounted ro at /run/och/keys/ (700)
templates/<name>/      # template folders (see below)
```

Prefer `{file:/run/och/keys/NAME}` substitution in `opencode.json` over `secrets.env`:
key files are not visible to `docker inspect`, whereas `--env-file` values are.

## Templates

A template is a folder in `~/.config/och/templates/<name>/` selected with `--template`
(default `full`). It contains `template.json` and optionally a `Dockerfile` and extra
files used by that template.

```jsonc
{
  "name": "unity",
  "image": {
    "base": "ubuntu:24.04",
    "buildOnDemand": true,
    "dockerfile": "Dockerfile",
    "pinEnv": "OCH_UNITY_IMAGE"      // if set, use that env var's image verbatim
  },
  "mounts": [
    { "source": "${PROJECT}/Assets", "target": "/workspace/main/Assets", "readonly": false, "create": true }
  ],
  "volumes": [
    { "name": "och-unity", "target": "/home/opencode/.local" }
  ],
  "env": ["UNITY_SERIAL", "UNITY_EMAIL"],
  "setup": [
    { "ifMissing": "command -v unity", "run": "curl -fsSL https://unity.com/install.sh | bash",
      "env": { "UNITY_CLI_SKIP_SETUP": "1" } }
  ],
  "license": {
    "mode": "personal",
    "check": "test -s $HOME/.local/share/unity3d/Unity/Unity_lic.ulf",
    "activate": "unity license activate --personal --accept-eula"
  }
}
```

- `${PROJECT}` expands to the project directory; a leading `~` expands to `$HOME`.
- Paths that reference extra files are relative to the template folder (the folder is the
  Docker build context).
- Every field is optional; unknown fields are ignored.
- `setup[]` runs once, gated by `ifMissing` (idempotent on later runs).
- `full` ships no Dockerfile and pulls the stock opencode image
  (`ghcr.io/anomalyco/opencode:latest`).

### Unity licensing

The `unity` template targets Ubuntu 24.04 (the Unity CLI requires glibc ≥ 2.34 and
rejects musl). Personal licensing (`unity license activate --personal --accept-eula`) is
free for individuals and small organisations under **$200K USD** revenue + funding in the
last 12 months; Pro is required for closed platforms. `och` ships no license and
redistributes no Unity assets — each user activates under their own account. Editor
installs, the resulting license, and the project `Library/` live on named volumes so they
persist across runs. Unity CLI/license failures are warnings, not hard failures.

## Security

- Secrets stay out of argv where possible (`{file:}` key files); `secrets.env` is the
  documented, less-private fallback.
- Every container/volume/image carries `och.managed=true` (+ `och.project=<hash>`) labels;
  `och uninstall --volumes` removes exactly those, never by name globbing.
- Containers run as your UID/GID, so files aren't root-owned.
- Mounting the Docker socket into a container grants host-daemon control; do so deliberately.

## Development

```sh
dotnet build och.sln
dotnet test och.sln                       # unit tests, no Docker
OCH_TEST_DOCKER=1 dotnet test och.sln     # also run the Docker integration tests
dotnet publish src/Och.Cli -r linux-x64 -c Release   # AOT binary
```
