# VIT Multi-Agent Task Board (DSH Native)

> Updated by DSH Coordinator / `fast-worker`. Shared-file locks (`Chart.cs`, `IntelOverlay.cs`, `build.ps1`) must be recorded here before editing.

## Active Locks
- None. VIT-REDRAW-MIN-TOOLBAR (3.0.1-beta.3): both reviewers confirmed the vertical compression. UI removed vertical padding and feature-dev added a 1000×640 scale regression. Lead verified both ZIPs via WPF at 1000×640, 1440×845 and 1618×960: Region height within the toolbar 18 → 26 DIP, row height unchanged. All 328 Name/key entries across the four edited XAML files matched. Staged Workspace 76 + Welcome 77 = 153 checks passed, PackBeta -Staged verified all seven entries. Prerelease only; stable manifest unchanged.
- VIT-REDRAW-BUGS and VIT-REDRAW-CONTRAST were released after structured handoffs on 2026-12-22.
- None. 3.0.1-beta.1: audit301 checked release channel, design301 reviewed layout, pilots301 implemented pilot identities, review301 handled review rules and queue, filters301 added channel filters, docs301 synced guides. Lead integrated map navigation, situation strip, dismissal and release. Staged Overlay 204, Intel 188, Covert 182, Workspace 72, Welcome 77, Integration 694 (1,417 targeted checks). Stable manifest remains at 2.12.3.
- None. 2.12.3 completed and released.
- None. 2.12.2: audit122, ui122 and test122 reviewed pilot row alignment, docs122 synchronized guides. Lead aligned text and hit areas, verified ink offsets at 96/120/144/192 DPI. Staged Overlay 175, Welcome 77, Integration 688 (940 checks), PackBeta -Staged passed. No XAML contract change.
- None. 2.12.1: audit121 reviewed edge placement, ui121 reviewed the update page, tests121 implemented and tested variable-height desktop cards, docs121 synced docs. Lead integrated adaptive map bubbles, ESS glyph regression, update page and release. No XAML Name/key changes. Staged Overlay 144, Edge 64, Welcome 77, Integration 688, Map 913 (1886 checks), PackBeta -Staged passed. All locks released.
- None. 2.11.4: audit214 reviewed report boundaries, review214 added opt-in Horkkisen and three bare reports, motion214 implemented map rings, docs214 updated documentation. Lead integrated list arrivals, inline verification, settings migration and overlap tests. No XAML Name/key changes. Staged Intel 172, Overlay 138, Integration 688, Covert 164, Map 913, Welcome 77, Workspace 50, Threat 32, OCR 109, Sound 140, DScan 54 (2537 checks). PackBeta -Staged passed.
- None. 2.11.3 shipped at 49f4ac2, locks released.
- None. 2.11.2: compact212 measured cards, audit212 checked dependencies, docs212 synced docs. Lead integrated line alignment, footer gap and evidence-based status colors. No contract changes. Staged Overlay 132, Workspace 50, Sound 140, Covert 144, Welcome 70, Integration 682; PackBeta -Staged passed.
- None. 2.11.1: audit211 reviewed dependencies; tags211r implemented menu input, 72-hour ID memory and one-hour display history; docs211 synced docs. After ui211 released locks with design notes only, lead implemented the compact bar, review badges and ChannelLog alignment, integrated sound and update guide. No XAML key changes. Scoped staged checks: Sound 140, Threat 32, Intel 166, DScan 54, OCR 105, Favorites 28, Overlay 117, Covert 144, Welcome 67, Workspace 50, Map 913, Integration 679 (2495 total). PackBeta -Staged passed.
- None. 2.10.8: all subagents handed off and released locks. Lead integrated local-panel gating, activity journal/replay, delayed KM links, white-text correction, verification help, matched-field preview, account-binding removal, AW1-2I endpoint and theme-aware 15-second Horkkisen backdrop with three complete audio motifs. Scoped staged gates passed Sound 139, Map 913, Overlay 122, Intel 159, OCR 105, Integration 677, Welcome 65, Workspace 50, Covert 139, Location 14, Bridges 8, Threat 23, Favorites 28, DScan 54, Edge 42 (2538 total). Latest Sound/Bridges/Integration rerun includes custom-umbrella routing. No full-suite run. Ten theme renders reviewed; initial brush opacity corrected. PackBeta -Staged validates embedded risk/manual/bridges and archive hashes. Final publication and local replacement are coordinator operations.
- None. 2.10.7: ui106 reviewed compact layout, docs106 synced docs. Lead restored inline multi-select bar, 20/34 px rows and verification hover, including minimum-width hit checks. Staged Overlay 98, Covert 132, Map 908, Integration 677, Welcome 65 passed (1880). No XAML key changes.
- None. 2.10.6: tags106 multi-identity storage and management, ui106 six buttons, docs106 release docs, verify106 public history probes. audit106 returned HTTP 400 twice; lead reviewed tag semantics, integrated scheme E, left range gaps and per-pilot verification/retry. No XAML key changes. Staged Covert 131, Overlay 92, Threat 23, Intel 151, OCR 101, Favorites 28, Welcome 64, Map 908, Integration 677 passed (2175). Both map sizes: 199 names, 237 gates.
- None. 2.10.5 audit105/ui105/edge105/mtu105/manage105/docs105 handoffs complete. Staged Covert 110, Intel 148, Overlay 73, Edge 42, Favorites 28, Workspace 39, Welcome 63, OCR 101, Threat 22, Integration 671 passed. No XAML contract changes.

## Completed Task — VIT-REDRAW (3.0.1-beta.2)
- **Scope**: Completed the user-authorized full-software visual redesign from `UI_REDESIGN_BRIEF.md`, based on `3.0.1-beta.1` (`ba0d554`). Preserved all existing XAML `Name` / `x:Key` contracts and business/privacy behavior.
- **Theme system**: Central semantic tokens drive XAML and runtime rendering. Added the five named dark palettes while preserving previous palette IDs and saved choices; `midnight-cyan` is the default. Live theme refresh covers generated windows, map, overlays, and HUDs.
- **Layout**: Main window and secondary XAML redrawn. Settings drawer uses internal scrolling, including at minimum window size. Existing navigation and feature groupings remain.
- **Regression coverage**: Added stale-frame protection, semantic bubble/alert color checks, same-screen event checks, and minimum-window drawer scroll reachability. Updated ordinary alert assertion to compare `Themes.Current.Warning` after palette redesign.
- **Verification**: `build.ps1 -Test -Staged` PASSED 2,947 checks plus XAML render. `git diff --check` PASSED. `PackBeta.ps1 -Staged` passed content validation and generated beta.2 ZIP with SHA-256 `928F672080EDD3505A5493D07A9A308E9D76D21F174E9C37A637011B80BB2567`. No XAML contract changes.
- **Publication**: Published as [v3.0.1-beta.2](https://github.com/gcasdfghjkl/VIT/releases/tag/v3.0.1-beta.2) at `eb45be4` (GitHub prerelease). Stable Latest remains 2.12.3.
- **Completed theme follow-up**: `redraw-live-huds` updated Monitor.cs live picker and EdgeAlerts.cs generated popup with current semantic theme values and active font. No contract impact. Main.xaml residual dangerous/status colors and EdgeScreen foreground were converted to existing semantic resource keys. Location contract inventory was reconciled to current 8 names while documenting the historic removal of 6 legacy account-binding names.
- **Completed secondary-XAML slice (`redraw-secondary-pass`, ui-designer)**: audited `Location.xaml`, `Sample.xaml`, `Slot.xaml`, `SoundHistory.xaml`, `Tune.xaml` — all already on semantic tokens; residual hex limited to Sample.xaml EVE roster fixture + rank-button calibration colors, Tune.xaml `#09090B` preview stage and `NumberRect` `#65F0CC`/`#4028CDB6` (deliberate per CTR-006). This worktree adds only `AutomationProperties.Name`/`HelpText`, ToolTips, `ResizeMode=CanResizeWithGrip` + min sizes on Location/Tune; zero Name/x:Key changes. Staged gates: Location 14, Sound 145, Workspace 72 checks — all PASSED. Lock `VIT-REDRAW-UI-REMAINING` released.

## Pending Handoffs
- None for VIT-REDRAW-BUGS or VIT-REDRAW-CONTRAST. The recognized-hull label was traced to the existing deliberate one-report stand-down rule; no behavior change was justified without a product-intent change.
- **COVERT-V6 — 已授权 2.10.1**：见 [隐投标定、预警及本地目击记录](covert-v6.md)。同步开发更新三级容错、合并按钮。仅测试 Covert 和 Update。

## Task Queue (2.12.3 in progress, unreleased)
- **2.12.3 — In progress; planned, not yet verified**: lead owns XAML and shared chart/UI work (`Main.xaml`, `Chart.cs`); feature-state owns core C# persistence/defaults/manual-review work (`App.cs`, `Monitor.cs`, `Desktop.cs`, `Tactical.cs`, `Navigation.cs`, `PilotLinks.cs`) and tests; docs-state owns `README.md`, `ReleaseNotes.md`, `BETA.txt`, `FEEDBACK.txt`. Planned user-facing changes: restore window size, maximized state and last chart page on next launch; default chat keywords `wc.Vale` + `wc.Dek`; clickable pilot-review status labels on the chart (disabled `未启动` guides to the auto covert-review setting; enabled `未触发` requests a manual review even without an existing ledger record). No XAML Name/x:Key contract change planned. Documentation marks all three as 2.12.3 unreleased/planned and keeps the current 2.12.2 text and account-risk warning; implementation, verification, version, binaries and release assets remain pending/untouched by docs-state.

## Diagnostics (v2.9.2)
- **UPDATE-DIAG — 已定位，未修复**：2026-12-19 11:32 UTC+8 本机 CheckAsync 实测 GitHub API HTTP 403，匿名 core 额度 60/60；官方 releases/latest 网页 302 指向 v2.9.2。Gemini 4 Neon 只读复核：手动重试仍请求同一接口，失败原因被统一显示。Update 41 项通过，真实元数据隔离回放 2.9.1 → 2.9.2、2.9.2 无更新均正确。

## Task Queue (v2.9.2 stable)
- **RISK-001 — Done**: risk292 (GPT 6.3 Astra) integrated the approved `.agents/collab/risk-notice.md` verbatim, including the English-only Author’s Ramblings and bold sign-off. Lead wired first-run, About, update guide and package verification; docs292 synchronized docs. Keep this file as the single source, without translation or softening.
- Lead implemented individual shuttle tint, normal priority for mixed reports and regression coverage after review292's analysis. Staged checks: Intel 111, Overlay 24, Welcome 59, Integration 675 (869 total). Package integrity verified.

## Task Queue (v2.9.1 stable)
- Done: events291 implemented event snapshots and details; docs291 synced docs and reviewed WPF renders. review291 returned AGY_ERROR; lead traced dispatch, implemented BR thresholds (including low-sec), delayed KMs, links and lookup stars. Staged gates: Sound 97, Favorites 28, Integration 675, Threat 22, Workspace 39, Welcome 54, Edge 38. 953 scoped checks passed.

## Task Queue (v2.9.0 stable)
- Done: fetch290 implemented official release verification, watch290 the favorite editor and settings, docs290 synced docs and inspected screenshots. review290 returned AGY_ERROR; lead reviewed lifecycle, integrated alerts, installer and UI. Full gate 2138 checks + XAML render. Isolated GitHub download, replacement, backup and live ESI ID lookup verified.

## Task Queue (v2.8.0.9 stable)
- Done: lead removed channel row and tooltip hops; docs2809 synced docs. Integration 664, Intel 92, Workspace 39, Welcome 50 passed.

## Task Queue (v2.8.0.8 stable)
- Done: lead updated distance and kill labels; docs2808 synced docs. Welcome 52, Intel 92, Edge 38, Sound 76, Integration 663, Workspace 39 passed.

## Task Queue (v2.8.0.7 stable)
- Done: lead dual routing, settings, bridge manifest and integration. sound2807 alert snapshots, hull2807 current-ship corrections, docs2807 release docs. Welcome 52, Integration 663, Intel 92, Bridges 8, Sound 76, Overlay 21, Edge 38, Workspace 39, OCR 90 passed.

## Task Queue (v2.8.0.6 stable)
- Done: lead moved feedback to title and aligned rail. docs2806 synced docs. Workspace 39, Welcome 52 passed; 13 icon centers within 0.5 px at 1600×920.

## Task Queue (v2.8.0.5 stable)
- Done: docs2805 feedback and release docs. Lead added idle roster graphic and feedback prompts. Welcome 52 and Workspace 39 passed. No XAML ID changes.

## Task Queue (v2.8.0.4 stable)
- Done: modules2804 split 13 suites, docs2804 synced release docs. Lead integrated per-pilot history rows, scoped gates and visual checks. Overlay 21, Welcome 46, Threat 22 passed. No XAML ID changes.

## Task Queue (v2.8.0.3 stable)
- Done: research2803 checked zKB FAQ; docs2803 updated manuals. Lead integrated historical labels and hover help. 2018 checks + XAML render. No XAML ID changes.

## Task Queue (v2.8.0.2 stable)
- Done: squad2802 regional repeat detection; evidence2802 hull classification and event navigation; docs2802 manual and release docs. Lead integrated persisted downgrade, squad views, alt filtering, version, UI and tests. No XAML ID changes.

## Task Queue (v2.8.0.1 stable)
- Done: color272 amber IDs; watch272 covert pairing; audit272 review; manual272 and notes272 docs; du280 departures; br280 link research; edge280 clickable reports; famous280 public characters. Lead integrated confirmation, pilot tags, manual, preview consent, quiet area, BR alerts, UI, tests and packaging.

## Task Queue (v2.7.1.3 stable)
- Done: pilot13 direction parsing and color matching; verify13 independent zKB counters; audit13 reviewed OCR fallback; docs13 release docs. Lead integrated real image regression, roster isolation and bridge endpoint hints. 1942 checks including optional screenshot + XAML render; live ESI/zKB verified.

## Task Queue (v2.7.1.2 stable)
- Done: safe2712 implemented departure timing and three-gate quiet checks; audit2712 reviewed notification paths; hull2712 added English plural recognition. docs2712 synced docs and verified WPF screenshots. Lead integrated local and battle alerts, focus-aware quick reports, wider sidebar, contact and versioned release guide. 1912 checks + XAML render.

## Task Queue (v2.7.1.1 stable)
- Done: map271 restored regional dots and fixed cluster clipping; ess271 implemented group-aware ESS alerts; history271 anchored history; version271 updated the release parser; docs271 synced docs; audit271 checked source fields. Lead integrated duration settings, history timeline, channel/region badges, About and stable packaging. 1860 checks + XAML render.

## Task Queue (v2.7.0-beta.2)
- Done: edge272 extended all alert lifetimes; review272 audited map state; docs272 updated release docs. Lead integrated selection, distance HUD and tests. 1001 checks + XAML render.

## Task Queue (v2.7.0-beta.1)
- Done: maps270 restored world and ring renderers; events270 separated history from sound playback; docs270 synced docs. audit270 ended with EMPTY_RESPONSE; lead reviewed UI, corrected layout and theme issues, restored proportional label sizing, integrated and verified. All 10 XAML contracts intact, 993 checks + XAML render. Four 1440×870 renders match beta.6 byte for byte (ring, world, nearby, world-events). Clean build matches packaged executable.

## Task Queue (v2.6.1-beta.8)
- Done: scan68 dual site, cards68 event diamonds, world68 card layout, ring68 single bends, docs68 release text. Lead integrated, fixed repeated hull, verified 48 ships live and 990 checks + XAML.

## Task Queue (v2.6.1-beta.7)
- Done: grid67 Vale B and North C, globe67 world B, cards67 atlas labels, straight67 ring gates, notes67 docs. Lead integrated Chart.cs, build.ps1, independent layout preferences, previews and tests. 972 checks + XAML render; 220/237 straight at 1440×870. No XAML IDs changed.

## Task Queue (v2.6.1-beta.6)
- Done: concepts66 (six non-shipping candidates in check/concepts66), west66 (West A and rally points), hull66 (30 min memory & inquiries), light66 (adaptive contrast), bridge66 (author list & sync), notes66 (docs). audit66 returned EMPTY_RESPONSE twice; lead checked gates and coverage against the data directly. Lead integrated XAML, KM links, screen picker, world zoom, feed, generated author table, tests and packaging. 958 checks + XAML render. Core covers 19 low-sec systems; west adds two. No new layouts for the other groups pending selection.

## Task Queue (v2.6.1-beta.5)
- Done: audit65 reviewed linking, audio65 updated Monitor.cs, fetch65 wrote DScan.cs, west65 produced three non-shipping concepts in check/west65/, notes65 synced docs. Lead integrated the opt-in DScan queue, report annotations, sound and edge updates, upper-right Vale caption, build and tests. Staged and clean gates both passed 913 checks + XAML render with identical binaries. Live scan matched the offline sample (7 ships, 6 types).

## Task Queue (v2.6.1-beta.4)
- Done: audit64 checked local monitor gating; audio64 restored the beta.2 covert/clear waveforms and rebuilt cues; parse64 isolated KM and WH messages in chat and color matching; notes64 synced docs. Lead integrated compact mirrored cards, UI, double confirmation, event queue, build.ps1 and tests. Staged gate passed 871 checks + XAML render; three reference WAV hashes match beta.2.

## Task Queue (v2.6.1-beta.3)
- Done: audit63 reviewed alert routing; audio63 rebuilt Chime; tags63 added CYNO history and loss filter; maps63 optimized 3 tactical groups; notes63 synced docs. Lead owned UI, build.ps1, routing and integration. 812 checks + XAML render, including native overlay styles and animation. Clean and staged builds matched while the previous binary was running.

## Task Queue (v2.6.1-beta.2)
- Done: check262 diagnosed missing gate pass and 2D crowding, nav262 updated hints, notes261b2 synced docs. Lead rebuilt Fade and Vale group, restored gate mesh and checked spacing. 768 checks + XAML render, 237 ring gates, ZIP verified.

## Task Queue (v2.6.1-beta.1)
- Done: research261 checked five gates; nav261 integrated six tabs and merged nearby; docs261 synchronized docs. Lead rebuilt layouts, entry markers, tests and previews. 765 checks + XAML render passed; ZIP verified.

## Task Queue (v2.6.0-beta.4)
- Completed: researcher checked layout and filters, feature-dev shortened feed badges, fast-worker synced docs. Lead merged umbrella layouts, weighted cards, added name placement, zoom and highlights. 758 checks + XAML render; both west views 180/180 at 1440×870.

## Task Queue (v2.6.0-beta.3)
- Completed: intel-researcher verified local SDE snapshot; feature-dev separated zKB unread dots from map controls; fast-worker synced docs. Lead integrated map controls, geometry, constellation highlights, release and tests.
- Standalone gate passed (746 checks); both staged compilers passed 748 checks + XAML render. Nine distinct WPF renders; 351 distance and island seats unchanged. User's running binary left untouched. Prerelease only.

## Task Queue (v2.6.0-beta.2)
- Completed: intel-researcher reviewed coordinate and distance constraints, fast-worker synced release docs. Lead took over feature integration, moved Dotlan to the shared toolbar without changing XAML IDs, added panel-scaled CCP 2D, sparse gate diagrams and the 4-H route fan.
- Both compilers: 740 checks + XAML render. Verified reproducible coordinates (70 regions, 5,485 systems, 788 tactical seats), nine WPF previews, 4-H exits and ZIP contents. Prerelease only, retaining stable Latest.

## Task Queue (v2.6.0-beta.1)
- Completed: intel-researcher audited static map paths. feature-dev integrated regional topology, navigation and regression checks, then handed Chart.cs back. fast-worker refreshed docs. Lead generated all maps, integrated label placement, beta filtering, UI, previews, tests and packaging. No changes to XAML names or legacy preference keys.
- Both compilers passed 719 checks + XAML render. Verified 70 regions / 5,485 systems, 788 tactical positions, reproducible layouts, five independent previews, ZIP contents and SHA-256. Publish as prerelease only; retain the current stable Latest.

## Task Queue (v2.5.3)
- Lead: ChannelIntel.cs headcount syntax, UI version strings, release. feature-dev: Tests.cs only. fast-worker: README/BETA/FEEDBACK/ReleaseNotes and dist notes. No shared locks or XAML contract changes. Done: 638 checks + XAML render with both compilers, ZIP verified.

## Task Queue (v2.5.2)
- `RES-252` / `FEAT-252`: intel-researcher audited count/clear paths; feature-dev updated ChannelIntel.cs and Intel.cs. Explicit headcounts, round-trip copy, local departure labels. Done.
- `UI-252` / `DOC-252`: lead held Chart.cs and IntelOverlay.cs locks for font and status integration; fast-worker synchronized docs. No XAML contract changes. Done.
- `REL-252`: lead verified 620 checks + XAML render with both the Framework compiler and Roslyn; packaged Windows x64 with SHA-256. Done.

## Task Queue (v2.5.1 Sprint)
- Integration review: intel-researcher audits privacy (read only); ui-designer checks Welcome.xaml/About.xaml; feature-dev reviews staged work in core C#/build/tests; fast-worker checks README/ReleaseNotes/BETA/FEEDBACK/dist notes. Existing contracts frozen. Lead owns history, GitHub, integration and packaging.
- `RES-251` (`intel-researcher` / Gemini 4 Neon): Full C# performance & privacy/security audit → `.agents/collab/research/opt-2.5.1-audit.md` [Done]
- `UI-251` (`ui-designer` / Claude Opus 5.5): Create `Welcome.xaml` first-run tutorial/risk/privacy dialog, add SMT credits & guide trigger to `About.xaml`, bump UI version strings to `2.5.1` (`Main.xaml`, `Splash.cs`, `Desktop.cs`) [Done — verified XAML parse & 4-theme render]
- `DOC-251` (`fast-worker` / DeepSeek V4.1 Flash): Sync `2.5.1` docs, add prominent account-risk & privacy notices across `README.md`, `BETA.txt`, `ReleaseNotes.md`, and all `dist/release-notes-*.md` (including historical `LocalWatch 2.3.0-beta.1..4`, `VIT 2.3.0-beta.5`, `VIT 1.0.0-beta.1`), plus author & SMT credits [Done — 20 release notes verified]
- `FEAT-251` (`feature-dev` → lead): Gated first-run services and capture behind explicit acceptance. Optimized parsing, OCR, feed and rendering; retained Framework 4.8. [Done: 589 checks + XAML render with both compilers]
- `REL-251` (lead): 19 historical releases verified against original assets. About and warnings updated. GitHub mixes the reset v1 tag with same-day v2 betas; chronological index added without changing source dates. 2.5.1 packaged for release.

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
- `2.4.1-beta.5`: refined excluded-system behavior so marked systems (default `4-HWWF`) suppress scanned local whites/neutrals while still alerting immediately when local headcount jumps `>20` (`ExcludedSpikeThreshold`, default `20`) with explicit notice `「人数大量增长，请注意观察。」`. Gate: `build.ps1 -Test` → `PASSED 496 checks + XAML render`, `Built VIT.exe`.
- `2.4.2-beta.1`: adopted Proposal B (`深空折翼 / Stealth Vector`) across `VIT.xaml`, `VIT.ico` (16–256px), `Wordmark.xaml`, and redesigned `Splash.cs` (`SplashArt`) with carbon-obsidian stealth stage, kinetic delta-wing fly-in lock, diagonal laser calibration axis, specular blade scanline sweep, and twin amber/cyan telemetry lock pulse. Gate: `build.ps1 -Test` → `PASSED 496 checks + XAML render`, `Built VIT.exe`.
- `2.4.3-beta.1`: added `MapNorth` (`血·特·维`, 257 systems) and `MapWest` (`斐·德·黑`, 180 systems) DOTLAN multi-region cluster star-chart tabs alongside 4-H umbrella; switched zKB feed to fast-refresh active tab + always-fast Vale core while throttling unselected outer tabs to 30s; defaulted Set System dialog to last focused star and temporarily disabled ESI login tracking; upgraded enhanced color recognition to explicitly identify and exclude white OCR words from pilot IDs (mixed & pure-white rows); removed native OS window frame via `WindowChrome` with custom dark titlebar and top-right Min/Max/Close controls; added dedicated Horkkisen (`霍尔吉森`) special tracking (channel keywords, headcount delta, zKB, local spike, `HorkBanner` + `Cue.Horkkisen`). Gate: `PASSED 514 checks + XAML render`.
- `2.4.3-beta.2`: rewrote System/Ship/Spaced-Pilot-ID recognition pipeline (`ChannelIntel.cs`, `Ships.cs`, `ScreenLog.cs`, `Chat.cs`); switched enhanced color mode to per-line color authority so unmatched log lines keep pilot IDs & suspected dropper IDs while matched colored lines strictly exclude white text; fixed OCR single-space Gap splitting using line max height + OCR confusable matching (`L/I/1`, `O/0`, `S/5`, `Z/2`); prevented 225 short English systems (`Cat`, `Vale`, etc.) and Title-Case `The <Ship>` from chopping spaced pilot names; added bidirectional suspected-dropper carry-forward and Chinese stripped-grade ship aliases. Gate: `PASSED 525 checks + XAML render`.
