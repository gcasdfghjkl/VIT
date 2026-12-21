# VIT Multi-Agent Collaboration Protocol (DSH Native)

This protocol coordinates four specialized subagent roles in **DeepSeek Harness (`DSH`)** for **Vale Intel Tool (`VIT`)** in `D:\ValeIntelTool`.

## 1. DSH Architecture & Role Topology

DSH Desktop's `standard` preset automatically loads:
- `D:\ValeIntelTool\AGENTS.md` (via `@deepseek-ai/dsh-agent-instructions`)
- `D:\ValeIntelTool\.agents\skills\vit-collab\SKILL.md` (via `@deepseek-ai/dsh-skill-filesystem`)
- Multi-model subagent dispatch (`@deepseek-ai/dsh-tool-subagent` with `modelSelection: true` & `modelDiscovery: true`, plus `@deepseek-ai/dsh-tool-agent-team`)

```text
                        ┌────────────────────────────────────┐
                        │  DSH Coordinator (standard preset) │
                        │  Model Discovery · Dispatch · Gate │
                        └───────┬──────────┬──────────┬──────┘
                                │ subagent │ subagent │ subagent
          ┌─────────────────────┘          │          └─────────────────────┐
          ▼                                ▼                                ▼
┌───────────────────┐          ┌─────────────────────┐          ┌───────────────────────┐
│ intel-researcher  │          │    ui-designer      │◄────────►│      feature-dev      │
│ (GPT 6.3 Astra)   │          │ (Claude Opus 5.5)   │          │   (GPT 6.3 Astra)     │
│ roles/intel-...md │          │ roles/ui-designer.md│          │ roles/feature-dev.md  │
└───────────────────┘          └──────────┬──────────┘          └───────────┬───────────┘
                                          │          CONTRACTS.md           │
                                          └────────────────┬────────────────┘
                                                           ▼ subagent
                                          ┌──────────────────────────┐
                                          │       fast-worker        │
                                          │ (DeepSeek V4.1 Flash)    │
                                          │ roles/fast-worker.md     │
                                          └──────────────────────────┘
```

## 2. Standard Task Lifecycle (5 Stages)

Use DSH-native delegation and follow-up tools. Gemini-family models are not used for subagent execution. Verify children with DSH `list_agents`; an external worker or a local plan does not count as a DSH child.

1. **Stage 1 — Model Discovery & Board Intake (DSH Coordinator)**
   - Verify the target routes exist in DSH's `subagent` model catalog (`modelDiscovery: true`): Claude Opus 5.5, GPT 6.3 Astra, and DeepSeek V4.1 Flash. `feature-dev` and `intel-researcher` share GPT 6.3 Astra but use distinct role prompts and file scopes. Gemini-family models are not used for subagent execution.
   - Decompose the user request into atomic tasks in `.agents/collab/BOARD.md`, specifying `Owner Role`, exact file scope, and dependencies.
2. **Stage 2 — Research & Specification (`intel-researcher` / GPT 6.3 Astra)**
   - Spawn `subagent` with model **GPT 6.3 Astra** (`portdan008/gpt-6.3-astra`) and instructions from `.agents/collab/roles/intel-researcher.md`.
   - Inspect existing code, external API specs (ESI / SDE / DOTLAN / zKB), and contract risks before any edit starts.
3. **Stage 3 — Contract Alignment (`CONTRACTS.md`)**
   - If a task adds, renames, or removes any XAML `Name="..."` or `x:Key="..."`, update `.agents/collab/CONTRACTS.md` FIRST so `ui-designer` and `feature-dev` code against the exact same identifiers.
4. **Stage 4 — Parallel Execution via DSH `subagent` / `agent-team`**
   - Spawn `ui-designer` (**Claude Opus 5.5**, `.agents/collab/roles/ui-designer.md`) for `*.xaml` / visual layout edits.
   - Spawn `feature-dev` (**GPT 6.3 Astra**, `.agents/collab/roles/feature-dev.md`) for core `*.cs` / `Tests.cs` / `build.ps1` edits.
   - Spawn `fast-worker` (**DeepSeek V4.1 Flash**, `.agents/collab/roles/fast-worker.md`) for repetitive updates, `Pack*.ps1`, TSV/doc syncing, and `BOARD.md` maintenance.
   - **Shared-file lock**: `Chart.cs`, `IntelOverlay.cs`, and `build.ps1` may only be edited by ONE role at a time, recorded under `Active Locks` in `BOARD.md`.
5. **Stage 5 — Integration & Verification Gate**
   - Run the mandatory build + test gate:
     ```powershell
     powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test -Module <affected-module>
     ```
   - Repeat for affected modules in `Modules.psd1`. Only major releases omit `-Module` for full regression. Confirm PASSED with scope and build output.
   - Release all shared-file locks and update `BOARD.md` & `CONTRACTS.md`.

## 3. Standard Subagent Prompt Envelope (for DSH `subagent` Calls)

When the DSH Coordinator spawns any role via `subagent`, include:
1. Role spec path: `Read and strictly follow D:\ValeIntelTool\.agents\collab\roles\<role>.md`
2. Relevant contracts/briefs: `.agents/collab/CONTRACTS.md` (and `.agents/collab/research/<topic>.md` if applicable)
3. Exact task ID, allowed files to modify, and explicit forbidden files
4. Expected verification command (scoped per Stage 5) and Handoff output format

## 4. Handoff Message Format

```markdown
### Handoff — <Task ID> (<Role> / <Model>)
- **Status**: Done | Blocked | Needs Contract Change
- **Files Changed**: `<relative paths>`
- **Contract Impact**: None | Updated `CONTRACTS.md` (<details>)
- **Verification**: affected module names and results (<pass/fail or N/A for read-only>)
- **Next Action / Notes**: <concise handoff note for downstream role>
```

## 5. Escalation & Honesty Rules
- **Out-of-Scope Edit Prohibition**: Never silently edit files owned by another role; return `Status: Needs Contract Change` or report the exact change to the Coordinator.
- **No Silent Model Fallback**: If a required DSH tool or target route is unavailable, stop and report which tool, provider/model, or permission failed. Do not switch models or use an AGY-native worker instead.
