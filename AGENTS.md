# Vale Intel Tool (VIT) — Workspace Rules & DSH Multi-Agent Collaboration

## 1. Project Overview
- **Project**: Vale Intel Tool (`VIT`), a Windows desktop EVE Online intelligence & local-threat tool targeting Windows 10/11 x64 and .NET Framework 4.8 (WPF + WinRT OCR).
- **Origin**: Migrated from local Codex project `D:\localthreat` (commit `f400f5c`, `VIT 1.0.0-beta.1`). Legacy preview scripts/screenshots under `D:\localthreat\check\` are intentionally NOT copied.
- **Build & Verify (Mandatory Gate)**:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test -Module Overlay
  ```
  - Builds `VIT.exe` directly with `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe` (no `.csproj` / MSBuild; C# 5 compatible).
  - For routine changes edit only the affected modules in `Modules.psd1` and run `-Test -Module <name>` for each affected module (Overlay above is an example). Include Integration only for affected cross-module flows. Version-only edits do not expand test scope.
  - Reserve `-Test` without `-Module` (all suites + XAML render) for major releases. `-Staged` works with either scope. Record the actual scope and counts.

## 2. Critical Architecture Constraint (XAML ↔ C# Contract)
- All `.xaml` files (`Main.xaml`, `Location.xaml`, `Sample.xaml`, `Slot.xaml`, `SoundHistory.xaml`, `Tune.xaml`, `VIT.xaml`, `Wordmark.xaml`) are compiled as **embedded resources** (`/resource:*.xaml`) and loaded dynamically at runtime via `XamlReader` + `FindName("...")`.
- **Rule**: UI redraws and layout changes MUST preserve every existing `Name="..."` element identifier and `x:Key="..."` resource key listed in `.agents/collab/CONTRACTS.md`, unless a synchronized contract change is explicitly agreed in `.agents/collab/CONTRACTS.md` and updated in C# by `feature-dev`.
- Register new sources, resources and test files in the owning entry of `Modules.psd1`, consumed by `build.ps1`.

## 3. DSH Native Four-Role Subagent Allocation

Under the **DeepSeek Harness (`DSH`)** `standard` preset, the coordinator MUST allocate subagents by role and target model using DSH's `subagent` tool. The lead can be Gemini, GPT, or DeepSeek; the four roles below are children, not restrictions on the lead.

Use DSH-native `subagent`, `list_agents`, and messaging tools only. Gemini-family models are not used for subagent execution. If a required DSH route or tool is unavailable, report the actual error and stop rather than substituting another backend.

| Role ID | Target Model in DSH | Role Prompt Spec | Scope & Responsibilities | Primary Owned Paths |
| :--- | :--- | :--- | :--- | :--- |
| `ui-designer` | **Claude Opus 5.5** | `.agents/collab/roles/ui-designer.md` | UI redrawing, visual hierarchy, typography, spacing, themes, icon/splash visuals, responsive layout | `*.xaml`, `Splash.cs`, `Desktop.cs`, `MakeIcon.ps1`, `docs/` |
| `feature-dev` | **GPT 6.3 Astra** | `.agents/collab/roles/feature-dev.md` | Core C# feature development, state management, OCR/screen monitoring, ESI/zKB/chat parsing, routing, unit tests | `App.cs`, `Monitor.cs`, `ChannelIntel.cs`, `Reports.cs`, `Intel.cs`, `Bridges.cs`, `Navigation.cs`, `Projection.cs`, `Tactical.cs`, `Threat.cs`, `SoundPolicy.cs`, `SoundHistory.cs`, `Location.cs`, `Lookup.cs`, `CaptureGuard.cs`, `Chat.cs`, `PilotLinks.cs`, `RosterCount.cs`, `Ships.cs`, `Space.cs`, `Workspace.cs`, `World.cs`, `Tests.cs`, `build.ps1` |
| `intel-researcher` | **GPT 6.3 Astra** (`portdan008/gpt-6.3-astra`) | `.agents/collab/roles/intel-researcher.md` | Codebase exploration, CCP ESI / SDE / DOTLAN / zKillboard research, bug root-cause analysis, architecture briefs (read-only on source code) | Read-only across repo; writes briefs to `.agents/collab/research/` |
| `fast-worker` | **DeepSeek V4.1 Flash** | `.agents/collab/roles/fast-worker.md` | Simple & repetitive work: data packing scripts, TSV updates, doc/changelog syncing, formatting, mechanical test runs, boilerplate | `Pack*.ps1`, `*.tsv`, `JumpBridges.txt`, `README.md`, `ReleaseNotes.md`, `BETA.txt`, `FEEDBACK.txt`, `.agents/collab/BOARD.md` |

## 4. DSH Dispatch & Collaboration Rules
1. **Model Discovery First (DSH Native)**: Before dispatching the first subagent in a DSH session, inspect the models exposed by DSH's `subagent` tool (`modelDiscovery: true`) and bind each role to the exact matching provider/model ID for Claude Opus 5.5, GPT 6.3 Astra, and DeepSeek V4.1 Flash. Both `feature-dev` and `intel-researcher` use GPT 6.3 Astra with distinct role prompts and file scopes. Gemini-family models are not used for subagent execution.
2. **Never Silently Substitute Models**: If a requested model is missing or disabled in DSH's Subagent settings (or if running in an external adapter session such as `agy-link` without DSH's `subagent` tool), STOP and report the missing model/backend instead of silently substituting another model.
3. **Coordinator-Led Dispatch**: The coordinator decomposes requests into `.agents/collab/BOARD.md`, passes the corresponding `.agents/collab/roles/<role>.md` spec in each `subagent` task prompt, enforces file-ownership boundaries, and runs the final integration check.
4. **No Overlapping Edits**: Two active subagents must NEVER edit the same file concurrently. Shared boundary files (`Chart.cs`, `IntelOverlay.cs`, `build.ps1`) require explicit turn-taking recorded under `Active Locks` in `.agents/collab/BOARD.md`.
5. **Contract-First UI ↔ Feature Handoffs**: Before renaming, adding, or removing any XAML `Name` or `x:Key`, log the proposal in `.agents/collab/CONTRACTS.md` and coordinate both `ui-designer` and `feature-dev`.
6. **Structured Handoffs**: Every subagent finishes its slice by reporting changed files, contract impacts, verification results, and follow-ups per `.agents/collab/PROTOCOL.md`.

## 5. Collaboration Workspace Files
- Protocol & DSH dispatch workflow: `.agents/collab/PROTOCOL.md`
- Role prompt specs: `.agents/collab/roles/*.md`
- Active task board & locks: `.agents/collab/BOARD.md`
- UI ↔ C# interface contracts: `.agents/collab/CONTRACTS.md`
- Role & DSH model roster: `.agents/collab/agents.json`
- Orchestration skill (auto-discovered by DSH `skill-filesystem` and Antigravity): `.agents/skills/vit-collab/SKILL.md`

## 6. Automated Release & Publishing Rule (User Mandate)
- On every completed feature/fix update in `D:\ValeIntelTool`, the agent MUST automatically:
  1. Summarize the changes into `ReleaseNotes.md` (and `dist\release-notes-<version>.md`) and sync `BETA.txt`, `FEEDBACK.txt`, and `README.md`.
  2. Bump the version number consistently across `App.cs`, `Desktop.cs`, `Main.xaml`, `About.xaml`, `BETA.txt`, `FEEDBACK.txt`, `README.md`, and `ReleaseNotes.md`.
  3. Run the scoped gate in section 1 and `PackBeta.ps1` to generate `VIT.exe`, `dist\VIT-<version>-win-x64.zip`, and `.sha256`.
  4. Commit all changes, create annotated tag `v<version>`, push `main` + `v<version>` to GitHub (`origin`), and publish the GitHub Release via `gh release create` with the ZIP and `.sha256` assets (whenever GitHub authentication and push permissions succeed; if blocked by auth/permission, report the exact reason immediately).

## 7. Local VIT replacement and restart (user mandate)
- When a running `D:\ValeIntelTool\VIT.exe` prevents overwriting it, build and test the replacement first (section 1 with `-Staged`, then `PackBeta.ps1 -Staged`). Do not leave the update only in `dist\beta`.
- Verify the executable path, force-stop only the instance(s) running that exact target, wait for exit, replace the root `VIT.exe` with the tested binary, verify its SHA-256, then restart it once with `D:\ValeIntelTool` as the working directory. Verify the new process path and version. No additional confirmation is needed for this replacement.
- Preserve local settings and `JumpBridges.txt`. Never terminate a different installation or start VIT automatically if it was not running. Keep the old binary available for rollback on replacement failure.
