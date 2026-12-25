// Run from the repository root using Bun.
const command = process.platform === "win32"
  ? ["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", "sidecar/publish.ps1"]
  : process.platform === "linux"
    ? ["bash", "sidecar/publish-linux.sh"]
    : null;
if (!command) {
  console.error("Unsupported sidecar build platform: " + process.platform);
  process.exit(1);
}
const result = Bun.spawnSync(command, { stdin: "inherit", stdout: "inherit", stderr: "inherit" });
process.exit(result.exitCode);
