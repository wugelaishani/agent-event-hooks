import readline from "node:readline";
import { apply } from "../index.js";
import { installCodexHooks } from "../.codex/install-codex-hooks.mjs";

function createRuntime(config) {
  const toolMap = new Map();
  let hooks = null;
  const ctx = {
    on() { return () => {}; },
    provide(name, value) {
      if (name === "hooks") hooks = value;
    },
    effect() {},
    tools: {
      register(tool) {
        toolMap.set(tool.name, tool);
        return () => toolMap.delete(tool.name);
      },
    },
  };
  hooks = apply(ctx, { ...(config || {}), trace: false, log: "" });
  return { hooks, toolMap };
}

function makeSample(event, request) {
  const text = String(request.text || "");
  if (event === "tools/pre-execute") {
    return {
      name: String(request.tool || "bash"),
      arguments: request.arguments && typeof request.arguments === "object"
        ? request.arguments
        : { command: text },
    };
  }
  if (event === "agent/pre-step") {
    return {
      kind: "enter",
      sessionId: "desktop-local-preview",
      messages: [
        { role: "system", content: "[local preview]" },
        { role: "user", content: text },
      ],
    };
  }
  if (event === "system-prompt/assemble") {
    return { system: "", sections: [{ type: "custom", text }] };
  }
  if (event === "tools/post-execute") {
    return { name: String(request.tool || "bash"), arguments: request.arguments || {}, result: text };
  }
  if (event === "session/event") {
    return { id: "desktop-local-preview", type: "preview" };
  }
  return {
    name: String(request.tool || ""),
    arguments: request.arguments || {},
    messages: [{ role: "user", content: text }],
  };
}

async function handle(request) {
  if (request.command === "installCodex") {
    return installCodexHooks(request.targetRoot);
  }

  const config = request.config && typeof request.config === "object" ? request.config : {};
  const { hooks, toolMap } = createRuntime(config);
  const base = {
    ok: true,
    nodeVersion: process.version,
    events: hooks.events,
    shapes: hooks.shapes,
    rules: hooks.list(),
    stats: hooks.stats(),
  };

  if (request.command === "inspect") return base;

  if (request.command === "check") {
    const checker = toolMap.get("hooks_check");
    const result = await checker.execute({
      text: String(request.text || ""),
      tool: String(request.tool || ""),
      event: String(request.event || ""),
      arguments: request.arguments && typeof request.arguments === "object" ? request.arguments : {},
    });
    return { ...base, check: result };
  }

  if (request.command === "simulate") {
    const event = String(request.event || "agent/pre-step");
    if (!hooks.events.includes(event)) throw new Error("Unknown event: " + event);
    const sample = makeSample(event, request);
    const result = await hooks.run(event, sample);
    return { ...base, event, sample, result, stats: hooks.stats() };
  }

  throw new Error("Unknown command: " + String(request.command || ""));
}

const input = readline.createInterface({ input: process.stdin, crlfDelay: Infinity });
for await (const line of input) {
  if (!line.trim()) continue;
  try {
    const response = await handle(JSON.parse(line));
    process.stdout.write(JSON.stringify(response, null, 2) + "\n");
  } catch (error) {
    process.stdout.write(JSON.stringify({
      ok: false,
      error: error && error.message ? error.message : String(error),
    }) + "\n");
  }
}
