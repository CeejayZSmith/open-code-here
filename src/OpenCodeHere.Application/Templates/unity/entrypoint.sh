#!/usr/bin/env bash
# Container entrypoint: make the baked Unity skills visible to opencode, try to
# license Unity, then hand over to opencode.
set -uo pipefail

# Skills are baked into /opt/och/skills. Copy them into opencode's global skills
# directory so they survive into the project volume. A marker keyed on the
# baked content means a rebuilt image re-copies, while a plain run is a no-op.
skills_src="/opt/och/skills"
skills_dst="${HOME}/.config/opencode/skills"
if [ -d "$skills_src" ]; then
  stamp="$(find "$skills_src" -type f -name SKILL.md -exec cat {} + | sha256sum | cut -d' ' -f1)"
  if [ "$(cat "${skills_dst}/.stamp" 2>/dev/null)" != "$stamp" ]; then
    rm -rf "$skills_dst"
    mkdir -p "$skills_dst" 2>/dev/null
    if cp -R "$skills_src"/. "$skills_dst"/ 2>/dev/null; then
      printf '%s\n' "$stamp" > "${skills_dst}/.stamp"
    else
      echo "och: could not install Unity skills into ${skills_dst}" >&2
    fi
  fi
fi

# Licensing is opt-in and best-effort. Nothing here runs unless the template .env
# supplies a license file or serial, so a fresh project never prompts or signs in.
#
# The Unity CLI has no username/password sign-in. A *subscription* serial needs a
# one-time `unity auth login` first; the container has no keyring, so that login
# needs UNITY_INSECURE_STORAGE=1 (set in env.example) to store the token in a file.
license_unity() {
  timeout 20 unity license status >/dev/null 2>&1 && return 0

  if [ -z "${UNITY_LICENSE_FILE:-}" ] && [ -z "${UNITY_SERIAL:-}" ]; then
    return 0
  fi

  if [ -n "${UNITY_LICENSE_FILE:-}" ] && [ -f "${UNITY_LICENSE_FILE}" ]; then
    timeout 120 unity license activate --file "$UNITY_LICENSE_FILE" --non-interactive && return 0
    echo "och: could not activate the license file '${UNITY_LICENSE_FILE}'" >&2
  fi

  if [ -n "${UNITY_SERIAL:-}" ]; then
    timeout 120 unity license activate --serial "$UNITY_SERIAL" --non-interactive && return 0
    echo "och: serial activation failed. A subscription serial needs a sign-in first:" >&2
    echo "och:   docker exec -it <container> unity auth login --insecure-storage" >&2
    echo "och:   docker exec -it <container> unity license activate --serial \$UNITY_SERIAL" >&2
    return 0
  fi

  if [ -n "${UNITY_EMAIL:-}" ] || [ -n "${UNITY_PASSWORD:-}" ]; then
    echo "och: UNITY_EMAIL/UNITY_PASSWORD are ignored: the Unity CLI has no password sign-in." >&2
  fi
}

license_unity

exec opencode "$@"
