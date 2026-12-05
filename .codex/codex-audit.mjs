import { appendFileSync, existsSync, mkdirSync, statSync } from "node:fs";
import { dirname, join, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const CODEX_EVENTS = new Set([
  "SessionStart",
  "UserPromptSubmit",
  "PreToolUse",
  "PostToolUse",
  "Stop",
  "SessionEnd",
]);

const EVENT_MAP = {
  SessionStart: "session/event",
  SessionEnd: "session/event",
  UserPromptSubmit: "agent/pre-step",
  PreToolUse: "tools/pre-execute",
  PostToolUse: "tools/post-execute",
};

const SAFE_TOOL_NAMES = new Set([
  "Bash",
  "Read",
  "Edit",
  "Write",
  "Search",
  "Glob",
  "Task",
  "WebSearch",
  "WebFetch",
  "Skill",
  "ApplyPatch",
]);

const LOG_PATH = join(dirname(fileURLToPath(import.meta.url)), "codex-events.jsonl");
const MAX_LOG_BYTES = 2 * 1024 * 1024;

function safeSource(value) {
  return ["startup", "resume", "clear", "compact", "fork"].includes(value) ? value : "";
}

export function makeRecord(input, now = new Date()) {
  if (!input || typeof input !== "object") return null;
  const codexEvent = input.hook_event_name;
  if (!CODEX_EVENTS.has(codexEvent)) return null;

  const record = {
    timestamp: now.toISOString(),
    codexEvent,
    mappedEvent: EVENT_MAP[codexEvent] || "",
  };

  if (codexEvent === "PreToolUse" || codexEvent === "PostToolUse") {
    record.tool = SAFE_TOOL_NAMES.has(input.tool_name) ? input.tool_name : "other";
  }
  if (codexEvent === "SessionStart") {
    const source = safeSource(input.source);
    if (source) {
      record.source = source;
    }
  }

  return record;
}

export function appendRecord(record, logPath = LOG_PATH) {
  if (!record) return false;
  try {
    if (existsSync(logPath) && statSync(logPath).size >= MAX_LOG_BYTES) return false;
    mkdirSync(dirname(logPath), { recursive: true });
    appendFileSync(logPath, JSON.stringify(record) + "\n", "utf8");
    return true;
  } catch {
    return false;
  }
}

export async function handleInput(text, logPath = LOG_PATH) {
  try {
    const input = JSON.parse(text);
    return appendRecord(makeRecord(input), logPath);
  } catch {
    return false;
  }
}

if (process.argv[1] && fileURLToPath(import.meta.url) === resolve(process.argv[1])) {
  let input = "";
  for await (const chunk of process.stdin) input += chunk;
  await handleInput(input);
}
