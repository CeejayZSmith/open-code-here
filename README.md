# OpenCodeHere

`och` easily creates self-contained Docker instances of [opencode](https://opencode.ai).
An instance can access one project directory on the host, and nothing else. Built-in
environment templates cover .NET and Unity development.

## Install

Requires Linux and Docker.

```sh
curl -fsSL https://raw.githubusercontent.com/CeejayZSmith/open-code-here/main/install.sh | sh
```

## Use

```sh
och init    # once per project
och         # run opencode
```

To work on another directory without leaving the current one, pass `--project-directory`:

```sh
och --project-directory ~/code/project
```

Add `--template dotnet`, `--template node` or `--template unity` to `init` for a
stack-specific image. `och` only runs in an initialized directory; `och help` lists every
command.

To give the agent **read-only** access to other sources on the host — for example running
`och` in a docs repo while documenting a separate source tree — pass `--additional-directory`
one or more times. Each directory is mounted read-only at `/additional/<name>` and recorded
in `.och/config.json`:

```sh
och init --additional-directory ~/code/project
```

`och init` fails if the project is already initialized. To add another directory later, pass
it to `och add-additional-directory`; add `--project-directory` to target a project other
than the current one:

```sh
och add-additional-directory ~/code/source
och add-additional-directory ~/code/other --project-directory ~/code/docs
```

| Command | |
|---|---|
| `och init` | initialize a project (creates `.och/`; fails if already initialized) |
| `och add-additional-directory` | add read-only host directories to an existing project |
| `och copy-template NAME` | copy a built-in template into your config for editing (`--to-project` for `./och-template/`) |
| `och` | run opencode (default; current directory) |
| `och --template T` | use a named template, prompting before switching (refused if `och-template/` exists) |
| `och rebuild` | rebuild the image and container, then run |
| `och destroy [--volumes]` | remove the container (and the volume, deleting data) |
| `och exec -- CMD` | run a command in the project's running container |
| `och info` | show the container, volume, template and image |
| `och --dry-run` | print the docker command instead of running it |

## Configuration

`~/.config/och/`, created on first run:

```text
opencode.json   your opencode config, mounted read-only (models, providers)
keys/           secret files, mounted at /run/och/keys
secrets.env     optional; passed to the container as environment variables
```

Keeps your API keys out of `docker inspect` — reference them from `opencode.json`:

```jsonc
{ "provider": { "anthropic": { "options": { "apiKey": "{file:/run/och/keys/anthropic}" } } } }
```

## Templates

Templates add a stack image, extra config, and agent instructions. `dotnet`, `node` and
`unity` ship built in; put your own under `~/.config/och/templates/<name>/` with a
`template.json`, and optionally a `Dockerfile`, `opencode.json`, `keys/`, `AGENTS.md` or
`env.example`. A project can also commit its own template in `och-template/` (see
[Project templates](#project-templates)).

A user template whose name matches a built-in one (`dotnet`, `node`, `unity`) **overrides**
it, and `och` prints a warning when it does. This is the supported way to customise a
built-in image — for example a `dotnet` template that adds more tooling — without waiting
for an `och` upgrade.

To customise a built-in, copy it into your config first, then edit the copy:

```sh
och copy-template dotnet   # -> ~/.config/och/templates/dotnet/
och rebuild                # pick up the changes
```

Containers run as your unprivileged UID with `no-new-privileges`, so the agent **cannot**
install packages at runtime (`apk`, `apt-get`, `npm -g`). Anything it needs must be baked
into the template's `Dockerfile` — every built-in template installs `git`, and the `dotnet`
and `unity` templates also include the Docker CLI and Compose. Add your own tools there:

```dockerfile
FROM ghcr.io/anomalyco/opencode:latest
RUN apk add --no-cache git nodejs npm   # or `apt-get install -y ...` on a Debian base
```

Then `och rebuild` to pick up the change.

### Project templates

A project can commit its own template next to the code, so everyone who clones it gets the
same image and agent setup without copying anything into `~/.config`. Put it in
`och-template/` at the project root — this directory **is** committed (unlike `.och/`, which
stays generated and ignored):

```text
och-template/
  template.json   required; optional "shmSize"
  Dockerfile      optional; built as och-template-project-defined
  opencode.json   optional; mounted read-only
  AGENTS.md       optional; installed as the agent's global instructions
  <scripts/...>   optional; anything the Dockerfile COPYs
```

When `och-template/` exists it is the project's template, and it is **standalone** (it does
not extend a built-in or user template). The importable name is always `project-defined`.

- `och init` notices it and uses it; `och init --template X` on such a project is refused.
- `och --template X` / `och rebuild --template X` is refused; remove `och-template/` to switch.
- If the project previously used a named template, the first `och` run after adding
  `och-template/` asks before replacing it and stops if you decline. The answer is not
  remembered, so deleting `och-template/` does not quietly fall back to the old template.

To start from a built-in, copy it into the project and commit it:

```sh
och copy-template dotnet --to-project   # -> ./och-template/
och rebuild
```

**Secrets never go in `och-template/`.** `och` refuses a project template that contains
`keys/`, `.env`, `secrets.env` or any `*.env` file (an empty `env.example` is fine). Keep
keys and env values in `~/.config/och/` — they are user- and machine-specific and must not
be committed.

### Unity

The `unity` image has the Unity CLI and Unity's official agent skills, but not the Editor —
the agent installs the version from `ProjectSettings/ProjectVersion.txt` into the volume.
It currently builds for x86_64 only, matching the Unity Editor.
Licensing is opt-in via `~/.config/och/templates/unity/.env` (created for you):

```sh
UNITY_SERIAL=              # activates unattended
UNITY_LICENSE_FILE=        # or a .ulf file
UNITY_INSECURE_STORAGE=1   # needed for the one-time sign-in below
```

The Unity CLI has no password sign-in. A *subscription* serial needs one interactive
sign-in first:

```sh
och exec -- unity auth login --insecure-storage
och exec -- unity license activate --serial "$UNITY_SERIAL"
```

Don't know your serial? It's in the `Unity_lic.ulf` of an already-activated machine:

```sh
grep -o 'Main Value="[^"]*"' ~/.local/share/unity3d/Unity/Unity_lic.ulf | sed 's/.*Value="//; s/"$//'
```

A missing licence never blocks opencode; Unity commands just refuse to run.

## How it works

Each project gets a container `och-<id>` and a volume `och-<id>-data`, both named from a
random id in `.och/config.json` (never committed — `och` writes `.och/.gitignore` with `*`).

- Containers run as **your UID/GID**, never root, with `no-new-privileges` — the only root
  step is a one-off `chown` when a volume is first created. Runtime package installs are
  therefore impossible; install tools in the template's Dockerfile instead.
- The project is mounted read-write; additional directories, config and keys read-only; the
  Docker socket never.
- `HOME` points at the project volume, so opencode data and caches stay per project.

## Development

```sh
./build.sh    # NativeAOT publish into ./publish
./install.sh  # install the local build
dotnet test
```

`OpenCodeHere.Core` holds the domain and use cases, `OpenCodeHere.CLI` the command API and
parsing, `OpenCodeHere.Application` the executable and Docker/filesystem adapters.
