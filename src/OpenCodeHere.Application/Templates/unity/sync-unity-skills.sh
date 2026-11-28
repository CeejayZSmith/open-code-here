#!/usr/bin/env bash
# Copies Unity's official agent skills from their GitHub repo into a target dir.
# Run at image build time so `och rebuild` refreshes the skills.
#
# Uses the repo tarball rather than the GitHub API, which rate-limits
# unauthenticated requests (HTTP 403).
set -euo pipefail

target="${1:-/opt/och/skills}"
ref="${UNITY_SKILLS_REF:-main}"
tarball="https://codeload.github.com/Unity-Technologies/skills/tar.gz/refs/heads/${ref}"

mkdir -p "$target"

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

curl -fsSL --retry 3 --retry-delay 2 "$tarball" | tar -xz -C "$work" --wildcards '*/skills/*'

# Strip the top-level "skills-<ref>/" directory so the target holds one
# directory per skill, each with its SKILL.md.
inner="$(find "$work" -mindepth 2 -maxdepth 2 -type d -name skills -print -quit)"
if [ -z "$inner" ]; then
  echo "sync-unity-skills: no skills directory in tarball" >&2
  exit 1
fi

cp -R "$inner"/. "$target"/
echo "sync-unity-skills: installed $(find "$target" -name SKILL.md | wc -l | tr -d ' ') skills into $target"
