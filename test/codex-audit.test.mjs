import assert from "node:assert/strict";
import {
  existsSync,
  mkdirSync,
  mkdtempSync,
  readFileSync,
  rmSync,
  writeFileSync,
} from "node:fs";
import { join } from "node:path";
import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";
import { appendRecord, makeRecord } from "../.codex/codex-audit.mjs";
import {
  CODEX_HOOK_COMMAND,
  CODEX_HOOK_LAUNCHER,
  installCodexHooks,
} from "../.codex/install-codex-hooks.mjs";

const logPath = join(fileURLToPath(new URL("../desktop/", import.meta.url)), `codex-audit-test-${process.pid}.jsonl`);
const secret = "PROMPT-AND-TOOL-SECRET-MUST-NOT-BE-RECORDED";

try {
  const input = {
    hook_event_name: "PreToolUse",
    tool_name: "Bash",
    tool_input: { command: secret },
    prompt: secret,
    session_id: secret,
  };
  const record = makeRecord(input, new Date("2026-12-05T00:00:00.000Z"));
  assert.deepEqual(record, {
    timestamp: "2026-12-05T00:00:00.000Z",
    codexEvent: "PreToolUse",
    mappedEvent: "tools/pre-execute",
    tool: "Bash",
  });
  assert.equal(appendRecord(record, logPath), true);
  const contents = readFileSync(logPath, "utf8");
  assert.equal(contents.includes(secret), false);
  assert.equal(contents.includes("tool_input"), false);
  assert.equal(makeRecord({ hook_event_name: "UnknownEvent", prompt: secret }), null);
  assert.equal(makeRecord({ hook_event_name: "PostToolUse", tool_name: secret }).tool, "other");
  console.log("Codex audit hook OK: mapped events and omitted content verified");
} finally {
  rmSync(logPath, { force: true });
}

const testDirectory = fileURLToPath(new URL("./", import.meta.url));
const targetRoot = mkdtempSync(join(testDirectory, ".codex-install-target-"));
const codexDirectory = join(targetRoot, ".codex");
const hooksPath = join(codexDirectory, "hooks.json");
const scriptPath = join(codexDirectory, "codex-audit.mjs");
const expectedEvents = [
  "SessionStart",
  "UserPromptSubmit",
  "PreToolUse",
  "PostToolUse",
  "Stop",
  "SessionEnd",
];
const sourceScript = readFileSync(new URL("../.codex/codex-audit.mjs", import.meta.url));

try {
  mkdirSync(codexDirectory, { recursive: true });
  const existingHook = { hooks: [{ type: "command", command: "node existing-hook.mjs" }] };
  const existingConfig = {
    description: "Keep this project configuration",
    customField: { retained: true },
    hooks: {
      PreToolUse: [existingHook],
      CustomEvent: [{ hooks: [{ type: "command", command: "node custom.mjs" }] }],
    },
  };
  writeFileSync(hooksPath, JSON.stringify(existingConfig), "utf8");

  const first = installCodexHooks(targetRoot);
  assert.equal(first.ok, true);
  assert.equal(first.copiedScript, true);
  assert.equal(first.configUpdated, true);
  assert.equal(first.installed, true);
  assert.deepEqual(first.addedEvents, expectedEvents);
  assert.deepEqual(first.existingEvents, []);
  assert.deepEqual(JSON.parse(readFileSync(hooksPath, "utf8")).customField, { retained: true });
  assert.deepEqual(JSON.parse(readFileSync(hooksPath, "utf8")).hooks.CustomEvent, existingConfig.hooks.CustomEvent);
  assert.deepEqual(JSON.parse(readFileSync(hooksPath, "utf8")).hooks.PreToolUse[0], existingHook);
  assert.deepEqual(readFileSync(scriptPath), sourceScript);

  const auditRun = spawnSync(process.execPath, [scriptPath], {
    input: `${JSON.stringify({
      hook_event_name: "SessionStart",
      source: "startup",
      prompt: secret,
      tool_input: { command: secret },
    })}\n`,
    encoding: "utf8",
    cwd: targetRoot,
    timeout: 10000,
  });
  assert.equal(auditRun.status, 0, auditRun.stderr);
  const installedLog = readFileSync(join(codexDirectory, "codex-events.jsonl"), "utf8");
  assert.equal(installedLog.includes(secret), false);
  assert.deepEqual(JSON.parse(installedLog.trim()), {
    timestamp: JSON.parse(installedLog.trim()).timestamp,
    codexEvent: "SessionStart",
    mappedEvent: "session/event",
    source: "startup",
  });

  const second = installCodexHooks(targetRoot);
  assert.equal(second.installed, false);
  assert.equal(second.copiedScript, false);
  assert.equal(second.configUpdated, false);
  assert.deepEqual(second.addedEvents, []);
  assert.deepEqual(second.existingEvents, expectedEvents);
  const installedConfig = JSON.parse(readFileSync(hooksPath, "utf8"));
  for (const event of expectedEvents) {
    const registrations = installedConfig.hooks[event].flatMap((group) => group.hooks || [])
      .filter((hook) => hook.command === CODEX_HOOK_COMMAND);
    assert.equal(registrations.length, 1, `${event} should contain exactly one audit hook`);
  }
  console.log("Codex installer OK: existing hooks preserved and repeated install is idempotent");

  const nestedCwd = join(targetRoot, "src", "nested");
  mkdirSync(nestedCwd, { recursive: true });
  const launch = spawnSync(process.execPath, ["-e", CODEX_HOOK_LAUNCHER], {
    cwd: nestedCwd,
    input: `${JSON.stringify({
      hook_event_name: "PreToolUse",
      tool_name: "Bash",
      tool_input: { command: secret },
      prompt: secret,
    })}\n`,
    encoding: "utf8",
    timeout: 10000,
  });
  assert.equal(launch.status, 0, launch.stderr);
  const nestedLog = readFileSync(join(codexDirectory, "codex-events.jsonl"), "utf8");
  assert.match(nestedLog, /"codexEvent":"PreToolUse"/);
  assert.equal(nestedLog.includes(secret), false);
  console.log("Codex launcher OK: subdirectory startup finds the project collector without logging input");
} finally {
  rmSync(targetRoot, { recursive: true, force: true });
}

const legacyTarget = mkdtempSync(join(fileURLToPath(new URL("../test/", import.meta.url)), "tmp-codex-legacy-"));
try {
  const legacyHooksPath = join(legacyTarget, ".codex", "hooks.json");
  mkdirSync(join(legacyTarget, ".codex"), { recursive: true });
  writeFileSync(legacyHooksPath, JSON.stringify({
    hooks: { SessionStart: [{ hooks: [{ type: "command", command: "node .codex/codex-audit.mjs", timeout: 3 }] }] },
  }), "utf8");
  const migrated = installCodexHooks(legacyTarget);
  assert.deepEqual(migrated.updatedEvents, ["SessionStart"]);
  assert.equal(migrated.addedEvents.length, expectedEvents.length - 1);
  const migratedConfig = JSON.parse(readFileSync(legacyHooksPath, "utf8"));
  assert.equal(migratedConfig.hooks.SessionStart[0].hooks[0].command, CODEX_HOOK_COMMAND);
  const repeated = installCodexHooks(legacyTarget);
  assert.equal(repeated.configUpdated, false);
  assert.deepEqual(repeated.updatedEvents, []);
  console.log("Codex installer OK: legacy relative commands migrate once");
} finally {
  rmSync(legacyTarget, { recursive: true, force: true });
}

const invalidTarget = mkdtempSync(join(testDirectory, ".codex-install-invalid-"));
const invalidCodexDirectory = join(invalidTarget, ".codex");
const invalidHooksPath = join(invalidCodexDirectory, "hooks.json");
const invalidContents = "{ invalid json";
try {
  mkdirSync(invalidCodexDirectory, { recursive: true });
  writeFileSync(invalidHooksPath, invalidContents, "utf8");
  assert.throws(() => installCodexHooks(invalidTarget), /无法解析/);
  assert.equal(readFileSync(invalidHooksPath, "utf8"), invalidContents);
  assert.equal(existsSync(join(invalidCodexDirectory, "codex-audit.mjs")), false);
} finally {
  rmSync(invalidTarget, { recursive: true, force: true });
}

const conflictTarget = mkdtempSync(join(testDirectory, ".codex-install-conflict-"));
const conflictCodexDirectory = join(conflictTarget, ".codex");
const conflictHooksPath = join(conflictCodexDirectory, "hooks.json");
const conflictScriptPath = join(conflictCodexDirectory, "codex-audit.mjs");
const conflictConfig = JSON.stringify({ hooks: { CustomEvent: [] } });
try {
  mkdirSync(conflictCodexDirectory, { recursive: true });
  writeFileSync(conflictHooksPath, conflictConfig, "utf8");
  writeFileSync(conflictScriptPath, "user-owned script\n", "utf8");
  assert.throws(() => installCodexHooks(conflictTarget), /内容不同，未覆盖/);
  assert.equal(readFileSync(conflictHooksPath, "utf8"), conflictConfig);
  assert.equal(readFileSync(conflictScriptPath, "utf8"), "user-owned script\n");
} finally {
  rmSync(conflictTarget, { recursive: true, force: true });
}

const bridgeTarget = mkdtempSync(join(testDirectory, ".codex-install-bridge-"));
try {
  const bridgePath = fileURLToPath(new URL("../desktop/bridge.mjs", import.meta.url));
  const bridgeResult = spawnSync(process.execPath, [bridgePath], {
    input: `${JSON.stringify({ command: "installCodex", targetRoot: bridgeTarget })}\n`,
    encoding: "utf8",
    timeout: 10000,
  });
  assert.equal(bridgeResult.status, 0, bridgeResult.stderr);
  const response = JSON.parse(bridgeResult.stdout.trim());
  assert.equal(response.ok, true);
  assert.equal(response.targetRoot, bridgeTarget);
  assert.equal(response.addedEvents.length, expectedEvents.length);
  console.log("Codex bridge OK: installCodex request completes and returns install details");
} finally {
  rmSync(bridgeTarget, { recursive: true, force: true });
}
