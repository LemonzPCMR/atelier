#!/usr/bin/env bash
set -euo pipefail
if [[ $(uname -s) != Linux || $(uname -m) != x86_64 ]]; then
  echo 'This experimental publisher targets Linux x86-64 only.' >&2
  exit 1
fi
here=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
dotnet=${ATELIER_DOTNET:-dotnet}
out=$(mktemp -d)
trap 'rm -rf -- "$out"' EXIT
"$dotnet" publish "$here/Feelgood.Atelier.Sidecar.csproj" -c Release -r linux-x64 --self-contained true -p:RuntimeIdentifiers=linux-x64 -p:PublishSingleFile=true -p:PublishTrimmed=false -o "$out"
install -Dm755 "$out/Feelgood.Atelier.Sidecar" "$here/../src-tauri/binaries/fg-atelier-sidecar-x86_64-unknown-linux-gnu"
