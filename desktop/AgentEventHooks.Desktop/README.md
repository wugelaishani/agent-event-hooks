# Agent Event Hooks Desktop

Windows Forms interface for editing local rule configuration, previewing rules, and viewing Codex project event metadata.

## One-click Codex setup

1. Copy the complete `po甲` project folder to the other computer. Keep its files and subfolders together; the desktop executable uses the adjacent Node bridge and project sources.
2. Install Node.js 20 or newer on that computer and make `node.exe` available on `PATH`.
3. Run `desktop\AgentEventHooks.Desktop\bin\Release\AgentEventHooks.Desktop.exe`.
4. Open **Codex 接入**, choose the target Codex project root, then click **一键接入**.
5. Review and trust the project hook in Codex on that computer. The trust state is managed by Codex per local environment.

The installer copies `.codex\codex-audit.mjs` and merges six event entries into `.codex\hooks.json`. Existing hook entries are preserved, and repeating setup does not add duplicate copies. The launcher searches the current directory and its parents for the selected project, so starting Codex from a subdirectory still finds the collector. The collector writes content-free event metadata to `.codex\codex-events.jsonl`; it does not read prompt bodies, tool arguments, or results, and it does not alter Codex behavior. The log stays in the selected project folder.

If the target already has a different `.codex\codex-audit.mjs`, setup stops with a conflict instead of replacing it. A malformed `hooks.json` also stops setup before the config is changed.

## Requirements and build

- Windows with .NET Framework 4.8 or newer
- Node.js 20 or newer on `PATH`

Build without NuGet packages by running `build.cmd`. The executable is written to `bin\Release\AgentEventHooks.Desktop.exe`. The project file is also included for Visual Studio or MSBuild.

The app does not install Node, .NET, an SDK, a Node package, or NuGet dependencies.
