import fs from "node:fs";
import path from "node:path";
import { spawnSync } from "node:child_process";

const root = process.cwd();
const nextBin = path.join(root, "node_modules", "next", "dist", "bin", "next");

fs.rmSync(path.join(root, ".next"), { recursive: true, force: true });
fs.rmSync(path.join(root, "out"), { recursive: true, force: true });

const env = { ...process.env, NEXT_OUTPUT: "export" };
const typegen = spawnSync(process.execPath, [nextBin, "typegen"], {
  stdio: "inherit",
  env,
});
if ((typegen.status ?? 1) !== 0) {
  process.exit(typegen.status ?? 1);
}

let build = spawnSync(process.execPath, [nextBin, "build"], {
  stdio: "inherit",
  env,
});
if ((build.status ?? 1) !== 0) {
  // Next.js 16 aborts once on fresh .next when an advisory notice is emitted; retry cleanly.
  build = spawnSync(process.execPath, [nextBin, "build"], {
    stdio: "inherit",
    env,
  });
}
if ((build.status ?? 1) !== 0) {
  process.exit(build.status ?? 1);
}

if (process.argv.includes("--wwwroot")) {
  const wwwroot = path.resolve(
    root,
    "..",
    "..",
    "agent",
    "a2ui_playground",
    "wwwroot",
  );
  fs.rmSync(wwwroot, { recursive: true, force: true });
  fs.cpSync(path.join(root, "out"), wwwroot, { recursive: true });
  console.log(`Copied static export to ${wwwroot}`);
}
