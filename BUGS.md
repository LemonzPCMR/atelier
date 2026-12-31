# Deferred bugs and technical debt

The Linux port prioritizes native compatibility and functional regressions. Record unrelated defects here instead of expanding the port scope. Security issues remain release considerations; deferral does not imply acceptance.

## Open

### BUG-001 — Vulnerable Magick.NET dependency
- Component: `sidecar/Feelgood.Atelier.Sidecar.csproj`, `Magick.NET-Q8-AnyCPU` 13.5.0.
- Evidence: [CI run 22](https://github.com/LemonzPCMR/atelier/actions/runs/51699457789), NuGet NU1901/NU1902/NU1903 warnings, including [GHSA-rqq8-jh93-f4vg](https://github.com/advisories/GHSA-rqq8-jh93-f4vg).
- Impact: known low, moderate and high severity dependency advisories; exploitability in Atelier has not been assessed.
- Status: deferred by project owner; prioritize Linux port. Review and upgrade to a supported patched version with texture regression tests before stable release.

### BUG-002 — Deprecated GitHub Actions runtime
- Evidence: run 22 warns that Node.js 20 actions are being forced to run on Node.js 24.
- Status: deferred CI maintenance; update action versions separately unless it blocks port verification.

### BUG-003 — Refresh-token plaintext fallback
- Component: `src/lib/settings.ts`.
- Keychain failures fall back to settings-store token persistence, including native desktop failures rather than only browser development.
- Impact: refresh tokens may be stored without OS keychain protection when Secret Service is unavailable.
- Status: deferred security review; native keychain roundtrip passed CI. Resolve before stable release.

### BUG-004 — Authentication browser launch failure on Linux AppImage (resolved on tested desktop)
- Reported on KDE Wayland with LD_PRELOAD workaround. Root cause not confirmed.
- Native opener migration, listener ordering and stage logging implemented in 01df401a80ef3739705ce838c4f8a1cbb0f64128; runtime verification pending.
- Manual URL fallback and cancellation implemented; CI run 51880813020 passed.
- Server address validation and late listener cleanup implemented; CI and desktop authentication verification pending.
- Desktop URL handlers verified working outside AppImage; native opener returned success without opening browser. Upstream evidence: https://github.com/tauri-apps/tauri/issues/10617 and https://github.com/tauri-apps/plugins-workspace/issues/2315.
- Host xdg-open launcher with sanitized child environment implemented; CI and desktop retest pending. Exact runtime root cause remains unconfirmed.

### BUG-005 — AppImage WebKit graphics failures
- Startup EGL_BAD_PARAMETER requires system Wayland client preload. Shutdown SIGABRT stack includes Mesa Gallium and TLS deallocation; cause not confirmed.
- 2026-12-31: owner reproduced blank window/EGL_BAD_PARAMETER in the latest AppImage; forcing Wayland and preloading the system client library restored UI and GTA asset loading. Package using a checksum-verified linuxdeploy release that excludes libwayland-client.so*; inspect the extracted package to enforce the exclusion. Reference: https://github.com/thunderbird/thunderbolt/pull/1076. Owner launch without preload remains pending.
- AppImage GTK hook forced X11; production executable now selects Wayland with X11 fallback before GTK initialization. Unmodified distributed AppImage passed X11 and headless Wayland startup in CI run 52695970922, without host library preload. Arch hardware startup and clean shutdown remain unverified.

- BUG-005 follow-up, 2026-12-31: first package exclusion build e440d1d passed Linux and Windows CI (52890139622), including the extracted-package gate and API persistence regression. Owner still reproduced EGL_BAD_PARAMETER in normal launch. Owner subsequently confirmed the same AppImage renders correctly when extracted to a temporary directory, all bundled libwayland-*.so* files removed, and AppRun launched with explicit native Wayland without preload. Expand the packaging exclusion and verification gate to the whole Wayland library family. Preserve GPU acceleration. Retest the distributed AppImage without environment overrides.

### BUG-006 — Desktop window lifecycle
- Duplicate native/custom decorations; closing main window can leave log window open. Native decoration detection implemented; existing main-window destruction handler closes secondary windows. Desktop retest pending; Windows interactive testing excluded by owner.

### BUG-007 — Import diagnostics and alternation limits
- Import UI now shows complete scrollable warnings; scanner prioritizes exact YLD matches and reports unmatched or competing candidates. Synthetic regression tests passed.
- Only one first-person companion is represented; higher alternations are deliberately unsupported. Document rather than expand Linux port scope.
- User retest of correctly named and paired assets passed; no confirmed Linux import regression.

- CI retry: workflows re-enabled after fork workflow suspension; trigger a fresh cross-platform build for authentication verification.

### BUG-008 — Authentication backend unavailable
- Default API URL is http://127.0.0.1:3095; desktop curl returned connection refused. OAuth callback and sidecar listeners are separate services.
- 2026-12-31: owner's API health returned 200 on port 3096 and connection refused on 3095; setting apiUrl in settings.json restored sign-in. Keep the upstream default 3095 for unconfigured installs, expose the address on the sign-in screen, and explicitly save it to disk before reporting success. Retest after restarting the app. Do not automatically redirect credentials to a different server or embed credentials.

- Upstream documentation verified: https://github.com/grandTheftAtelier/atelier-api/blob/master/README.md. Backend is separately deployed (Bun + MongoDB); real Discord credentials are server-side. GET /health and /health/ready are documented probes. Development-only ATELIER_DEV_FAKE_AUTH supports callback/exchange testing without Discord credentials. No public production origin established. Do not enable fake auth in production.
- Host opener patch passed CI: https://github.com/LemonzPCMR/atelier/actions/runs/51884444813; desktop retest pending.

- BUG-004 runtime verification: KDE Wayland AppImage host launcher opened Firefox automatically on two consecutive attempts; launcher exited successfully both times. Browser-launch regression resolved on tested desktop. BUG-008 local backend and authentication subsequently confirmed working by owner on 2026-12-30. Hosted/cloud acceptance remains deferred.
