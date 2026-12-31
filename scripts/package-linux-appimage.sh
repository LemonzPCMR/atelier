#!/usr/bin/env bash
# Use the host Wayland client library, not the Ubuntu runner's bundled copy.
# linuxdeploy's older Tauri-pinned binary predates the exclusion option.
# Upstream release checksum: https://github.com/linuxdeploy/linuxdeploy/releases/tag/1-alpha-20251107-1
set -euo pipefail
cache="${XDG_CACHE_HOME:-$HOME/.cache}/tauri"
mkdir -p "$cache"
tmp="$(mktemp)"
extracted="$(mktemp -d)"
trap 'rm -f "$tmp"; rm -rf "$extracted"' EXIT
curl --fail --silent --show-error --location --retry 3 --max-time 120 \
  'https://github.com/linuxdeploy/linuxdeploy/releases/download/1-alpha-20251107-1/linuxdeploy-x86_64.AppImage' \
  --output "$tmp"
printf '%s  %s\n' 'c20cd71e3a4e3b80c3483cef793cda3f4e990aca14014d23c544ca3ce1270b4d' "$tmp" | sha256sum --check
install -m 0755 "$tmp" "$cache/linuxdeploy-x86_64.AppImage"
export LINUXDEPLOY_EXCLUDED_LIBRARIES='libwayland-client.so*'
export APPIMAGE_EXTRACT_AND_RUN=1
bun run tauri bundle --bundles appimage
image="$(find src-tauri/target/release/bundle/appimage -maxdepth 1 -name '*.AppImage' -print -quit)"
test -n "$image"
image="$(realpath "$image")"
# Verify the distributed bytes, not merely the bundler's environment.
(cd "$extracted" && env -u APPIMAGE_EXTRACT_AND_RUN "$image" --appimage-extract >/dev/null)
test -d "$extracted/squashfs-root"
if test -n "$(find "$extracted/squashfs-root" -name 'libwayland-client.so*' -print -quit)"; then
  echo 'ERROR: bundled Wayland client library remains in AppImage' >&2
  exit 1
fi
echo 'AppImage verified: host Wayland client library required.'
