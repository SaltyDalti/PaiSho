#!/usr/bin/env node
/**
 * Reliable next build for shared / publish checkouts.
 * - Exclusive lock so two agents cannot race the same .next (that yields
 *   "SyntaxError: Unexpected end of JSON input" during Collecting page data).
 * - Wipes .next before building so stale manifests cannot poison page-data workers.
 */
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const root = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const lockDir = path.join(root, ".next-build.lockdir");
const nextDir = path.join(root, ".next");

function acquireLock() {
  try {
    fs.mkdirSync(lockDir);
    fs.writeFileSync(
      path.join(lockDir, "owner.txt"),
      `${process.pid} ${new Date().toISOString()}\n`,
      "utf8",
    );
    return true;
  } catch (err) {
    if (err && typeof err === "object" && "code" in err && err.code === "EEXIST") {
      let owner = "";
      try {
        owner = fs.readFileSync(path.join(lockDir, "owner.txt"), "utf8").trim();
      } catch {
        /* ignore */
      }
      console.error(
        "Another art-pipeline build holds .next-build.lockdir. Aborting to avoid Collecting page data JSON race.",
      );
      if (owner) console.error(`Lock owner: ${owner}`);
      return false;
    }
    throw err;
  }
}

function releaseLock() {
  try {
    fs.rmSync(lockDir, { recursive: true, force: true });
  } catch {
    /* ignore */
  }
}

if (!acquireLock()) {
  process.exit(1);
}

process.on("exit", releaseLock);
process.on("SIGINT", () => {
  releaseLock();
  process.exit(130);
});
process.on("SIGTERM", () => {
  releaseLock();
  process.exit(143);
});

try {
  fs.rmSync(nextDir, { recursive: true, force: true });
  const nextBin = path.join(root, "node_modules", "next", "dist", "bin", "next");
  const result = spawnSync(process.execPath, [nextBin, "build"], {
    cwd: root,
    stdio: "inherit",
    env: {
      ...process.env,
      NEXT_TELEMETRY_DISABLED: process.env.NEXT_TELEMETRY_DISABLED || "1",
    },
  });
  process.exit(result.status ?? 1);
} catch (err) {
  console.error(err);
  process.exit(1);
}
