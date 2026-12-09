# Python environment

This container has Python 3, `uv`, `pytest`, `ruff`, `mypy`, `git` and opencode.
Shell commands run without prompting.

## Working with the project

- Prefer `uv` over bare `pip`: `uv init`, `uv add <pkg>`, `uv add --dev pytest ruff mypy`,
  `uv sync`, and run everything through `uv run <cmd>` so the project's environment applies.
  If a project already uses Poetry or pip, follow it rather than converting it.
- Keep `pyproject.toml` and the lockfile committed. Never edit the lockfile by hand.
- Tests must be offline: no network, no credentials.
- Before reporting a change done, run `uv run ruff format .`, `uv run ruff check .`,
  `uv run mypy .` and `uv run pytest`.

## The container

- Only Python dependencies can be installed. There is no root and no runtime package
  manager, so system tools must be baked into the template's Dockerfile and picked up
  with `och rebuild`.
- `UV_PYTHON_PREFERENCE=only-system` means no interpreter can be downloaded; use the
  image's `python3` and pin it in `requires-python`.
- A long-running server (e.g. `uv run fastapi dev ...`) is for checking your work; stop
  it when done rather than leaving it bound to a port.

## Conventions

- Don't commit `.venv/`, `__pycache__/`, `.mypy_cache/`, `.ruff_cache/`, `.pytest_cache/`
  or `dist/`; add them to `.gitignore`.
