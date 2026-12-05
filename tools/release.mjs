#!/usr/bin/env node
// 发布：从环境变量或 .env.local 读 GITHUB_TOKEN，推送 master 与标签。
// 用法：node tools/release.mjs [tag]
import { execFileSync } from "node:child_process";
import { readFileSync, existsSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { dirname, join } from "node:path";

const root = join(dirname(fileURLToPath(import.meta.url)), "..");

function loadEnv() {
  const f = join(root, ".env.local");
  if (!existsSync(f)) return;
  for (const line of readFileSync(f, "utf8").split(/\r?\n/)) {
    const m = /^([A-Z_]+)=(.*)$/.exec(line.trim());
    if (m && !process.env[m[1]]) process.env[m[1]] = m[2];
  }
}
loadEnv();

const token = process.env.GITHUB_TOKEN;
if (!token) {
  console.error("missing GITHUB_TOKEN (.env.local or env)");
  process.exit(1);
}
const owner = process.env.GITHUB_OWNER || "wugelaishani";
const repo = process.env.GITHUB_REPO || "agent-event-hooks";
const auth = "Basic " + Buffer.from(owner + ":" + token).toString("base64");

function run(args) {
  execFileSync("git", [
    "-c", "credential.helper=",
    "-c", "http.extraheader=Authorization: " + auth,
    ...args,
  ], { cwd: root, stdio: "inherit" });
}

const tag = process.argv[2];
run(["push", "https://github.com/" + owner + "/" + repo + ".git", "master", "--tags"]);
if (tag) run(["push", "https://github.com/" + owner + "/" + repo + ".git", tag]);
console.log("pushed " + owner + "/" + repo + (tag ? " " + tag : ""));
