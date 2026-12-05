import {
  constants,
  copyFileSync,
  existsSync,
  mkdirSync,
  readFileSync,
  renameSync,
  rmSync,
  statSync,
  writeFileSync,
} from "node:fs";
import { basename, dirname, resolve } from "node:path";
import { fileURLToPath } from "node:url";

const EVENTS = [
  "SessionStart",
  "UserPromptSubmit",
  "PreToolUse",
  "PostToolUse",
  "Stop",
  "SessionEnd",
];
const LEGACY_COMMAND = "node .codex/codex-audit.mjs";
export const CODEX_HOOK_LAUNCHER = "const fs=require('node:fs'),p=require('node:path'),u=require('node:url');let s='';process.stdin.setEncoding('utf8');process.stdin.on('data',x=>s+=x);process.stdin.on('end',async()=>{let d=process.cwd();for(;;){const f=p.join(d,'.codex','codex-audit.mjs');if(fs.existsSync(f)){const m=await import(u.pathToFileURL(f).href);await m.handleInput(s);break}const n=p.dirname(d);if(n===d)break;d=n}})";
export const CODEX_HOOK_COMMAND = `node -e "${CODEX_HOOK_LAUNCHER}"`;
const SOURCE_SCRIPT = fileURLToPath(new URL("./codex-audit.mjs", import.meta.url));

function isObject(value) {
  return value !== null && typeof value === "object" && !Array.isArray(value);
}

function findAuditHooks(groups) {
  const matches = [];
  for (const group of groups) {
    if (!isObject(group) || !Array.isArray(group.hooks)) continue;
    for (const hook of group.hooks) {
      if (
        isObject(hook)
        && hook.type === "command"
        && (hook.command === CODEX_HOOK_COMMAND || hook.command === LEGACY_COMMAND)
      ) matches.push(hook);
    }
  }
  return matches;
}

function hasAuditHook(groups) {
  return findAuditHooks(groups).length > 0;
}

function upgradeLegacyHooks(groups) {
  let changed = false;
  for (const hook of findAuditHooks(groups)) {
    if (hook.command === LEGACY_COMMAND) {
      hook.command = CODEX_HOOK_COMMAND;
      changed = true;
    }
  }
  return changed;
}

function readHooksConfig(hooksPath) {
  if (!existsSync(hooksPath)) return { value: {}, original: null };
  if (!statSync(hooksPath).isFile()) {
    throw new Error(`Codex hooks 配置不是普通文件：${hooksPath}`);
  }

  const original = readFileSync(hooksPath);
  let value;
  try {
    value = JSON.parse(original.toString("utf8"));
  } catch (error) {
    throw new Error(`Codex hooks.json 无法解析，未修改目标文件：${error.message}`);
  }
  if (!isObject(value)) {
    throw new Error("Codex hooks.json 根节点必须是 JSON 对象；目标文件未修改。");
  }
  if (value.hooks !== undefined && !isObject(value.hooks)) {
    throw new Error("Codex hooks.json 的 hooks 字段必须是对象；目标文件未修改。");
  }
  return { value, original };
}

function writeConfigAtomically(hooksPath, value, expectedOriginal) {
  if (expectedOriginal === null) {
    if (existsSync(hooksPath)) {
      throw new Error("目标 hooks.json 在安装期间发生变化；未覆盖该文件。");
    }
  } else if (!existsSync(hooksPath) || !readFileSync(hooksPath).equals(expectedOriginal)) {
    throw new Error("目标 hooks.json 在安装期间发生变化；未覆盖该文件。");
  }

  const temporaryPath = resolve(dirname(hooksPath), `.${basename(hooksPath)}.${process.pid}.${Date.now()}.tmp`);
  try {
    writeFileSync(temporaryPath, `${JSON.stringify(value, null, 2)}\n`, { flag: "wx" });
    renameSync(temporaryPath, hooksPath);
  } catch (error) {
    rmSync(temporaryPath, { force: true });
    throw error;
  }
}

export function installCodexHooks(targetRoot) {
  if (typeof targetRoot !== "string" || targetRoot.trim() === "") {
    throw new Error("请提供 Codex 项目目录。");
  }

  const resolvedRoot = resolve(targetRoot.trim());
  if (!existsSync(resolvedRoot) || !statSync(resolvedRoot).isDirectory()) {
    throw new Error(`Codex 项目目录不存在：${resolvedRoot}`);
  }

  const codexDirectory = resolve(resolvedRoot, ".codex");
  const hooksPath = resolve(codexDirectory, "hooks.json");
  const scriptPath = resolve(codexDirectory, "codex-audit.mjs");
  const sourceBytes = readFileSync(SOURCE_SCRIPT);
  const config = readHooksConfig(hooksPath);
  const hooks = config.value.hooks || (config.value.hooks = {});
  const addedEvents = [];
  const existingEvents = [];
  const updatedEvents = [];

  for (const event of EVENTS) {
    const groups = hooks[event] === undefined ? [] : hooks[event];
    if (!Array.isArray(groups)) {
      throw new Error(`Codex hooks.json 中 ${event} 必须是数组；目标文件未修改。`);
    }
    if (hasAuditHook(groups)) {
      existingEvents.push(event);
      if (upgradeLegacyHooks(groups)) updatedEvents.push(event);
    } else {
      groups.push({ hooks: [{ type: "command", command: CODEX_HOOK_COMMAND, timeout: 3 }] });
      hooks[event] = groups;
      addedEvents.push(event);
    }
  }

  let copiedScript = false;
  if (existsSync(scriptPath)) {
    if (!statSync(scriptPath).isFile() || !readFileSync(scriptPath).equals(sourceBytes)) {
      throw new Error(`目标脚本已存在且内容不同，未覆盖：${scriptPath}`);
    }
  }

  if (!existsSync(codexDirectory)) mkdirSync(codexDirectory, { recursive: true });
  try {
    if (!existsSync(scriptPath)) {
      try {
        copyFileSync(SOURCE_SCRIPT, scriptPath, constants.COPYFILE_EXCL);
        copiedScript = true;
      } catch (error) {
        if (error.code !== "EEXIST" || !readFileSync(scriptPath).equals(sourceBytes)) throw error;
      }
    }

    const configUpdated = addedEvents.length > 0 || updatedEvents.length > 0 || config.original === null;
    if (configUpdated) writeConfigAtomically(hooksPath, config.value, config.original);

    return {
      ok: true,
      targetRoot: resolvedRoot,
      hooksPath,
      scriptPath,
      installed: copiedScript || configUpdated,
      copiedScript,
      configUpdated,
      addedEvents,
      existingEvents,
      updatedEvents,
    };
  } catch (error) {
    if (copiedScript && existsSync(scriptPath) && readFileSync(scriptPath).equals(sourceBytes)) {
      rmSync(scriptPath, { force: true });
    }
    throw error;
  }
}
