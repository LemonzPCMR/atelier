# Linux port checkpoint

2026-12-25: L00/L01 complete. L02/L03 in progress.

Verified source: package.json invokes PowerShell; sidecar/publish.ps1 targets win-x64; sidecar project declares RuntimeIdentifiers=win-x64 and embeds native libraries; Cargo.toml enables keyring windows-native; Tauri config uses upstream updater and Windows packaging settings.

Added experimental sidecar/publish-linux.sh, retaining existing Windows script. It overrides RuntimeIdentifiers for the Linux publish and installs the Tauri-named executable. Not yet executed or validated.

Next: run `bash sidecar/publish-linux.sh` with .NET 8 SDK on Linux x86-64, capture errors, inspect CodeWalker dependencies and smoke-test backend. Audit Rust platform-specific code before desktop build. Disable upstream release updater for experimental Linux builds without bypassing authentication. No production release or Windows changes yet.
