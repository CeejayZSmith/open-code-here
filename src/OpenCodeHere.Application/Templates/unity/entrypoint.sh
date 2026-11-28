#!/usr/bin/env bash
# Container entrypoint: make the baked Unity skills visible to opencode, try to
# license Unity, then hand over to opencode.
set -uo pipefail

# Skills were baked into /opt/och/skills. Copy them into the global skills dir
# once per project volume (fast no-op afterwards, and re-copied after a rebuild).
skills_src="/opt/och/skills"
skills_dst="${HOME}/.config/opencode/skills"
if [ -d "$skills_src" ] && [ ! -f "${skills_dst}/.version" ]; then
  rm -rf "$skills_dst"
  mkdir -p "$(dirname "$skills_dst")"
  cp -R "$skills_src" "$skills_dst"
  touch "${skills_dst}/.version"
fi

# Unity Personal cannot be activated headless via serial; the serial path is for
# paid seats. Either way, activation is best-effort: a failure must not block
# opencode, it just means Unity commands will complain about licensing. The
# timeout keeps a hung network call from delaying the run forever.
if [ -n "${UNITY_EMAIL:-}" ] && [ -n "${UNITY_PASSWORD:-}" ]; then
  if ! timeout 20 unity license status >/dev/null 2>&1; then
    if [ -n "${UNITY_SERIAL:-}" ]; then
      timeout 90 xvfb-run -a unity license activate \
        --username "$UNITY_EMAIL" --password "$UNITY_PASSWORD" --serial "$UNITY_SERIAL" \
        || echo "och: Unity license activation failed; continuing unlicensed" >&2
    else
      timeout 90 xvfb-run -a unity license activate --personal --accept-eula \
        || echo "och: Unity Personal activation failed; continuing unlicensed" >&2
    fi
  fi
fi

exec opencode "$@"
