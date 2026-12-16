# VIT Multi-Agent Task Board (DSH Native)

> Updated by DSH Coordinator / `fast-worker`. Shared-file locks (`Chart.cs`, `IntelOverlay.cs`, `build.ps1`) must be recorded here before editing.

## Active Locks
- None. Lead released `Chart.cs`, `IntelOverlay.cs`, `build.ps1` after the 2026-12-16 integration gate.

## Task Queue

| ID | Task | Owner Role | Target Model | Scope | Status | Verification |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| MIG-001 | Migrate VIT git repository from `D:\localthreat` to `D:\ValeIntelTool` (excluding legacy `check/` preview scripts) | Migration Coordinator | Gemini 4 Neon | Repo root | Done | `git log f400f5c` clean |
| MIG-002 | Verify build & unit/XAML render tests in `D:\ValeIntelTool` | Migration Coordinator | Gemini 4 Neon | `build.ps1`, `Tests.cs` | Done | `PASSED 421 checks + XAML render` |
| MIG-003 | Establish 4-role DSH native collaboration framework, role specs & UI contracts | Migration Coordinator | Gemini 4 Neon | `AGENTS.md`, `.agents/**` | Done | Files created & audited |
| ENV-001 | Confirm DSH model discovery for all four roles | Coordinator | Claude Opus 5.5 / GPT 6.3 Astra / Gemini 4 Neon / DeepSeek V4.1 Flash | DSH Desktop | Done | All four provider/model pairs returned by `list_subagent_models` |
| ENV-002 | Verify DSH child dispatch via Gemini reverse MCP | intel-researcher → feature-dev + fast-worker | Gemini 4 Neon → GPT 6.3 Astra + DeepSeek V4.1 Flash | Read-only, no edits | Done | Lead confirmed both children under `intel-researcher` in DSH `list_agents`; Gemini reported `VIT-GPT-731` and `VIT-DS-482` via `send_message`. |
| UI-001 | Design & implement brand-new high-readability UI, vector icon/wordmark, and startup splash animation | `ui-designer` → Coordinator takeover | Claude Opus 5.5 (`Main.xaml`) + Gemini 4 Carbon (remaining XAML, icon/wordmark, `Splash.cs`) | `*.xaml`, `VIT.ico`, `Splash.cs`, `Chart.cs`, `IntelOverlay.cs` | Done | `PASSED 421 checks + XAML render` |
| DATA-001 | Correct all New Eden / Pochven / special Region names in `Universe.tsv` & `PackMap.ps1` to official CCP Simplified Chinese translations | Coordinator | Gemini 4 Carbon | `Universe.tsv`, `PackMap.ps1`, `Tests.cs` | Done | Verified 114 regions + `build.ps1 -Test` |
| FEAT-001B | Add Scheme B (`DOTLAN 分岛`) toggle to 4-HWWF Umbrella projection (`UmbrellaIslands`, stripping high-sec & Pochven noise into 4 DOTLAN regional islands) | Coordinator | Gemini 4 Carbon | `Projection.cs`, `Chart.cs`, `Navigation.cs`, `Monitor.cs`, `Main.xaml`, `CONTRACTS.md`, `Tests.cs` | Done | `PASSED 425 checks + XAML render` |
| SPEC-001 | Author Screen Colored Log Intel Spec (exact RGB/HSV thresholds for Fig1 `#D98D00` & Fig2 `#6868E1` + 5-stage multi-word space disambiguation) & Modern Carbon UI Style Guide for GPT 6.3 Astra | Coordinator | Gemini 4 Carbon | `.agents/collab/research/screen-colored-log-spec.md`, `.agents/collab/UI-STYLE-GUIDE.md` | Done | Ready for `feature-dev` (GPT 6.3 Astra) |

## Integration — 2026-12-16, lead working sequentially (no child writers)
- DATA-001 follow-up done: corrected Exordium → 始源星域 and Yasna Zakh → 雅斯纳·扎赫. Compared HEAD region key to CCP 20261211T110725Z `mapRegions.jsonl`: 114 regions / 8,490 systems, zero mismatches, all non-region fields unchanged.
- FEAT-001B verified: 199 ring / 152 island nodes; clamp points after pair updates, shorten narrow panel labels. Tested distinct in-bounds positions, switch-back and persistence.
- UI-002 done: Carbon/Zinc activity rail, inline local alert, split feeds, map and adaptive drawer toolbar. Kept `Modules` and `MonitorControls` indices and sample roster fixture. CTR-002 implemented. Renders: `check/umbrella-islands.png`, `check/islands-drawer.png`, `check/projection.png`, `check/results.png`.
- FEAT-002 file-backed mode implemented: opt-in `LogZone`, guarded capture, WinRT word boxes, ink voting, exact normalized recent-log match, local name segmentation, bilingual hulls, kill envelope and duplicate-client tests. Pausing restores plain log parsing. No screenshot-only alert or bulk ESI guessing. Optional eyedropper and fuzzy matching not implemented.
- OPS-001 done by lead: updated in-app help, `README.md` and `ReleaseNotes.md` (development build, not a new release).
- Gate: `powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test` → `PASSED 449 checks + XAML render`, `Built VIT.exe`. Includes two reference crops and synthetic color WinRT test. No online suite or live EVE session verified. Follow up with actual client font sizes, wrapping, themes and occlusion. Worktree uncommitted.
- Batch 15-item Polish & Feature Sprint (`CTR-003`): implemented all 15 user feedback items (dark ContextMenu/Pin/Watchlist theme, About page, 3-tab zKB with unread red dots & outer burst cue, 2-min kill dot, merged 2D/DOTLAN regional tab + icon toggle, direct `SetPlace` button, enhanced-mode plain-log pilot ID suppression, "增强 · " label, Chinese ship auto-translation, cross-reporter pilot+ship follow-up + jump distance badges, new-over-old ID reconciliation with spaced-ID lock, `clr` → 去向不明 → 3-min 星系安全 + `Cue.Clear`, 5s per-type sound repeat cooldown, low-priority shuttle bubbles restoring on other hulls, and 4-segment pilot tags `投子/单浪/小队/无威胁`). Verified via `powershell -ExecutionPolicy Bypass -File .\build.ps1 -Staged -Test` → `PASSED 478 checks + XAML render`, `Built dist\beta\VIT.exe` (`VIT.exe` currently locked by running desktop instance).
- `2.4.1-beta.4` (`CTR-004`): added live 5-theme engine (`Themes.cs`: 碳黑极简 / 深海蓝绿 / 深灰石墨 / 午夜紫晶 / 工业琥珀), local mass-entry spike detection (`>10` pilots immediate alarm bypassing 2.2s delay), excluded systems list (default `4-HWWF`) with GUI editor & optional full mute, plus 4 brand-new vector logo proposals (`check/logo-proposals.png`) awaiting user selection. Gate: `build.ps1 -Test` → `PASSED 493 checks + XAML render`, `Built VIT.exe`.
