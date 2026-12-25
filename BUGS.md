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
