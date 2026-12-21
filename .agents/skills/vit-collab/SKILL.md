---
name: vit-collab
description: >-
  Coordinate the four specialized Vale Intel Tool (VIT) subagent roles in
  DeepSeek Harness (DSH): ui-designer (Claude Opus 5.5), feature-dev (GPT 6.3
  Astra), intel-researcher (GPT 6.3 Astra), and fast-worker (DeepSeek V4.1
  Flash). Enforce XAML/C# contracts, manage shared-file locks, and run VIT
  build/test gates in D:\ValeIntelTool.
---

# VIT Multi-Agent Collaboration Skill (DSH Native)

Use this skill whenever coordinating UI redraws, feature development, research, or batch maintenance in `D:\ValeIntelTool` under **DeepSeek Harness (`DSH`)**.

## 1. Verify DSH Native Subagent Availability
Before dispatching work:
1. Confirm DSH `standard` exposes `list_subagent_models` and `subagent` directly or through the session's `dsh-tools-*` MCP server. On `agy-link`, discover lazy tools and use this same server for DSH `list_agents`, `send_message` and `wait_agent`, not AGY built-ins. An adapter name alone is not a failure.
2. Read [agents.json](../../collab/agents.json) and match the 4 target models discovered in DSH:
   - **`ui-designer`** → **Claude Opus 5.5** → prompt spec: [ui-designer.md](../../collab/roles/ui-designer.md)
   - **`feature-dev`** → **GPT 6.3 Astra** → prompt spec: [feature-dev.md](../../collab/roles/feature-dev.md)
   - **`intel-researcher`** → **GPT 6.3 Astra** (`portdan008/gpt-6.3-astra`) → prompt spec: [intel-researcher.md](../../collab/roles/intel-researcher.md)
   - **`fast-worker`** → **DeepSeek V4.1 Flash** → prompt spec: [fast-worker.md](../../collab/roles/fast-worker.md)
3. **Strict Honesty Rule**: If a required model is not enabled in DSH Subagent settings — or if this session is running through an external adapter (`agy-link`) without DSH's multi-model `subagent` tool — STOP and tell the user rather than silently substituting another model.

## 2. DSH Dispatch Procedure
1. Check [BOARD.md](../../collab/BOARD.md) for active tasks and shared-file locks (`Chart.cs`, `IntelOverlay.cs`, `build.ps1`).
2. Dispatch **`intel-researcher` (GPT 6.3 Astra)** first via `subagent` for unfamiliar modules, bug investigations, or external API specs (ESI, SDE, DOTLAN, zKillboard R2Z2). The `feature-dev` and `intel-researcher` roles share the model route but retain separate prompts and non-overlapping file scopes. Gemini-family models are not used for subagent execution.
3. Freeze any XAML `Name` / `x:Key` changes in [CONTRACTS.md](../../collab/CONTRACTS.md) BEFORE parallelizing UI and feature work.
4. Dispatch **`ui-designer` (Claude Opus 5.5)** and **`feature-dev` (GPT 6.3 Astra)** in parallel via `subagent` (or `agent-team`) ONLY on non-overlapping file scopes; always include the role's `.agents/collab/roles/<role>.md` spec path and allowed file list in the prompt.
5. Dispatch **`fast-worker` (DeepSeek V4.1 Flash)** via `subagent` for repetitive tasks, `Pack*.ps1`, TSV/doc syncing, formatting, and `BOARD.md` bookkeeping.
6. After all handoffs return, run the mandatory verification gate:
   ```powershell
   powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test -Module <affected-module>
   ```
   Repeat for affected modules in `Modules.psd1`; only major releases omit `-Module` for full regression. Confirm PASSED with scope and build output, release locks, and update [BOARD.md](../../collab/BOARD.md).
