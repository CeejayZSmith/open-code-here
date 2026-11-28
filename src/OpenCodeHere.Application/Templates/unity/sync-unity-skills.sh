#!/usr/bin/env bash
# Copies Unity's official agent skills from their GitHub repo into a target dir.
# Run at image build time so `och rebuild` refreshes the skills.
set -euo pipefail

target="${1:-/opt/och/skills}"
repo="Unity-Technologies/skills"
branch="main"
raw="https://raw.githubusercontent.com/${repo}/${branch}"

mkdir -p "$target"

# The skill list comes from the GitHub API; fall back to a baked list offline.
skills="$(curl -fsSL "https://api.github.com/repos/${repo}/contents/skills?ref=${branch}" \
  | jq -r '.[] | select(.type == "dir") | .name')" || skills=""

if [ -z "$skills" ]; then
  echo "sync-unity-skills: could not list skills" >&2
  exit 1
fi

count=0
for skill in $skills; do
  # Every skill is a directory containing SKILL.md plus optional support files.
  files="$(curl -fsSL "https://api.github.com/repos/${repo}/contents/skills/${skill}?ref=${branch}" \
    | jq -r '.[] | select(.type == "file") | .name')"
  mkdir -p "${target}/${skill}"
  for file in $files; do
    curl -fsSL "${raw}/skills/${skill}/${file}" -o "${target}/${skill}/${file}"
  done
  count=$((count + 1))
done

echo "sync-unity-skills: installed ${count} skills into ${target}"
