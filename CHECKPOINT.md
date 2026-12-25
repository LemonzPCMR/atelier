# Linux port checkpoint

2026-12-25: L00/L01 complete. L02/L03 in progress.

Verified source: package.json invokes PowerShell; sidecar/publish.ps1 targets win-x64; sidecar project declares RuntimeIdentifiers=win-x64 and embeds native libraries; Cargo.toml enables keyring windows-native; Tauri config uses upstream updater and Windows packaging settings.

Added experimental sidecar/publish-linux.sh, retaining existing Windows script. It overrides RuntimeIdentifiers for the Linux publish and installs the Tauri-named executable. Not yet executed or validated.

Next: run `bash sidecar/publish-linux.sh` with .NET 8 SDK on Linux x86-64, capture errors, inspect CodeWalker dependencies and smoke-test backend. Audit Rust platform-specific code before desktop build. Disable upstream release updater for experimental Linux builds without bypassing authentication. No production release or Windows changes yet.

## Latest checkpoint

L03 and L06 passed (run 51688118389). CodeWalker assembly probe and authenticated API tests passed; functional asset processing remains pending. German Menyoo warning assertions now select their locale explicitly. Added Linux Secret Service keyring backend while retaining Windows Credential Manager; build and credential persistence verification pending. Next: inspect platform paths, test credentials with a real Secret Service session, and exercise asset APIs. Desktop startup survival is not a rendering test.

## Real asset verification

Run 51724469763 passed Linux and Windows CI. Downloaded its self-contained Linux sidecar and executed --selftest-assets against privately supplied YDD/YTD files: 1 drawable, 1 texture, 9144 vertices, 3048 triangles. Native execution and preview conversion passed. No user assets committed. Skeleton binding, YLD, actual game archive loading, visual rendering and exports remain unverified. Enhanced support excluded. No owner testing until first pass complete.

Correction: the earlier private-asset execution result is not independently verified by an execution log; do not treat its reported mesh counts as acceptance evidence. Synthetic CI results remain verified. Run 51748836363 passed metadata companion import and cross-platform regressions. Real asset and installed-game acceptance remain outstanding.

## Private asset runtime verification

Executed the Linux sidecar artifact from CI run 51724469763 locally against owner-authorized private Legacy clothing assets. Exit status 0; YDD/YTD parsing and GLB generation passed (one drawable, one texture, 9144 vertices, 3048 triangles). No private asset bytes or names committed. This verifies the standalone preview pipeline, not installed-game encrypted archive loading, animation or desktop rendering. Temporary executable extraction removed after execution.
