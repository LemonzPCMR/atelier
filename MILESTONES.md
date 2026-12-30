# Atelier native Linux port

Target: Arch Linux x86-64, KDE Plasma/Wayland; retain Windows compatibility and upstream license. No Wine or Proton required.

- [x] L00 — Preliminary feasibility research
- [x] L01 — Fork and development branch
- [x] L02 — Audit platform-specific code and dependencies
- [x] L03 — Compile and smoke-test native .NET sidecar
- [ ] L04 — Resolve CodeWalker.Core runtime compatibility
- [x] L05 — Cross-platform build scripts
- [x] L06 — Compile and launch Tauri application
- [x] L07 — Linux paths, GTA detection and credential storage
- [x] L08 — Validate YDD/YTD/YLD importing
- [ ] L09 — Validate 3D previews and animations
- [x] L10 — Validate texture processing and tattoos
- [x] L11 — Validate YMT generation and FiveM exports
- [x] L12 — Regression tests and Windows compatibility
- [x] L13 — Linux CI and AppImage/Arch packaging
- [ ] L14 — Arch desktop acceptance tests and stable release

Mark milestones complete only with recorded evidence. Preserve upstream licensing. Prioritize offline workflows; do not bypass licensing or authentication. Use CHECKPOINT.md to record build commands, results, blockers and next steps.

Evidence: https://github.com/LemonzPCMR/atelier/actions/runs/51684725047 — both native publish and startup/health smoke tests passed. Desktop compilation pending; CodeWalker functional tests pending.

Evidence: https://github.com/LemonzPCMR/atelier/actions/runs/51688118389 — desktop compilation on both platforms, frontend regression tests and Linux virtual-display startup survival passed. Interactive rendering and asset operations remain unverified.

L05 evidence: https://github.com/LemonzPCMR/atelier/actions/runs/51691876717 — unified sidecar publisher and desktop compilation passed on Linux and Windows.

L07 evidence: native credential roundtrip (run 51696766073), case-sensitive import paths (51700758885), Steam library detection (51705621799), export path normalization (51726326406). Actual desktop and installed-game acceptance remain L14.

L11/L13 evidence: run 51728805414 passed integrated FiveM resource/YMT generation and Linux AppImage packaging. In-game and Arch desktop acceptance remain L14.

L10 evidence: run 51738104770 passed native texture encoding/decoding, tattoo overlay, shop metadata and resource generation on both platforms.

L08 evidence: runs 51712858181, 51711395614 and 51748836363 passed synthetic YDD/YTD parsing and native import scanning, including metadata, case-sensitive directories, YLD and first-person associations. YLD is copied, not simulated. Real asset acceptance remains L14.
L12 evidence: run 51748836363 passed the cross-platform CI suite, including native sidecar, desktop compilation and frontend regressions. Interactive Windows and Arch desktop acceptance are not established by CI.

L02 evidence: platform audit covered native sidecar publishing, Rust window effects and credential backends, Steam discovery, physical versus virtual archive paths, case-sensitive import and cache paths, packaging and updater configuration. Run 51754513358 passed the Linux updater guard build and existing regression suite. Deferred security and maintenance findings are recorded in BUGS.md. Installed-game runtime and interactive acceptance remain L04/L09/L14.

## Acceptance scope (2026-12-30)

Owner explicitly excludes interactive Windows acceptance testing. Record it as skipped, not passed or pending owner action. Retain automated Windows builds and regression tests. Arch Linux desktop acceptance remains in scope.
