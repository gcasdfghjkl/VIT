# VIT UI ↔ Code-Behind Interface Contracts

3.0.1-beta.1: lead adds Main.xaml `SituationStrip` (StackPanel), `ChannelTools` (StackPanel), `ReviewPanel` (Border) containing `ReviewBody` (StackPanel), `ReviewSettings` (Button). Move existing `AutoCovertReview` checkbox into ReviewBody; retain old names/keys. SetupReviewPanel / ShowReviewPanel / RefreshReviewPanel, SetupChannelFilters / FilterChannelRows and SetupSituation / RefreshSituation in Tactical partials. Keep six map tabs first, live situation second, no mode tabs.

2.11.3 proposal: add Main.xaml CheckBox `AutoCovertReview` in OptionsBar, bound to `Settings.AutoCovertReview` (default false). Clicking persists the setting and refreshes Tactical.UpdateOverlay(). Existing XAML names and keys remain unchanged.

2.10.8 removal requested by user: Location.xaml removes Portal, Callback, Client, Connect, Pilot and Forget together with Reports.cs bindings and SSO implementation. Retain Heading, Manual, Note, Select, Box, ClearBox, Save and Cancel. Public unauthenticated ESI lookups remain. Lead owns this synchronized change.

2.10.8 additional: Main.xaml ScreenFieldsButton (Button below ScreenLogButton), ScreenFieldsPanel (Border), ScreenFields (TextBlock) for on-demand in-memory matched fields via Tactical.cs. No screenshots saved; no previous names removed.

2.10.8: Main.xaml LocalMonitorPanel (StackPanel around monitoring only, excludes quick alert) toggled by Dashboard.UpdatePreviewControls; JumpDistanceHud (Border overlay at bottom left of Plot) used by StarChart to reserve actual displayed bounds. Keep TimeMode/Clock accessible when off. No removals or key changes. SoundHistory.xaml keeps HistoryRows and detail actions; link per system bound in row template without new IDs.

2.10.1: Main.xaml retains UpdateBadge as single visible caption button (group + update). String Content set by RenderUpdate and includes 1134050509. No new XAML IDs. PilotWatch.Level, Whaler, Firepower, Tags and Confirmed drive IntelOverlay.cs and PilotRows.cs. Lead registers all additional sources and tests.

2.9.2: RISK-001, Welcome.xaml StackPanel RiskNoticeBody filled by RiskNotice.Populate(StackPanel). About.xaml and Changes.xaml Button OpenRiskNotice opens RiskNotice.Show(Window). Existing IDs, confirmation flow and keys remain. Source: embedded risk-notice.md from .agents/collab/risk-notice.md, no duplicate copy.

2.9.1: lead adds Main.xaml TextBlock BattleProgress in the zKB footer, controlled by Tactical, independent from connection and tab updates.

2.9.1: lead adds Main.xaml Button LookupFavorite to each Pilots row, handled by Dashboard. events291 may add HistoryDetail, HistoryBody, HistoryLocate, HistoryBack, HistoryPrimary, HistoryBackup in SoundHistory.xaml for event drill-down, retaining HistoryRows, Grip, all previous names and resource keys. Keep SelectHistory as map navigation helper.

2.9.0: lead adds Main.xaml Button EditFavorites; Dashboard opens WatchEditor. No XAML IDs in programmatic editor. Keep pilot tags separate.

2.9.0: lead adds About.xaml Button UpdateAction for check/retry/install and binds App.cs. Reuse AboutUpdate, OpenReleases and Main.xaml UpdateBadge. No removals or key changes.

2.8.0.7: lead adds Main.xaml CheckBox ShowOutbound for optional bridge-assisted outgoing alert distance; App.cs binds Settings.ShowOutbound. Existing identifiers unchanged.

2.8.0.1 supersedes 2.7.2. Lead adds CheckBox LocalPreview in Main.xaml settings and retains OpenManual. Old AutoMonitor ID unchanged.

2.7.2: lead adds Main.xaml Button OpenManual for embedded HELP.md; keep existing keys, tutorial and rules controls.

2.7.1.2: lead adds About.xaml Button OpenChanges, Main.xaml resource SupportMessage and Changes.xaml Button CloseChanges. Changes.xaml Window.Tag must match the assembly release. Keep all prior names and keys. No agent edits XAML.

2.7.1.1: lead adds Main.xaml Button EdgeTiming opening a code-built duration page. Preserve all other names and keys including event history Grip StackPanel. Channel list gets compact source and region badges. No changes to chart controls.

2.6.1-beta.6: lead owns new Main.xaml ComboBox EdgeScreen and Button UniverseFit, retains Nearby, all existing names and keys. KM actions and bridge checks in code. No UI-agent model substitution.

2.6.1-beta.5: lead keeps TestLocal, TestSpike and all existing keys. Add CheckBox DScanEnabled in Main.xaml for selected-channel dscan.info reads. Lead binds it and verifies. West previews do not change shipped map data.

2.6.1-beta.4: Main.xaml adds CheckBox EdgeLeft and Button TestWormhole; lead owns controls, bindings, code-built risk prompts and tests. Preserve existing keys and names.

2.6.1-beta.3: lead adds Main.xaml CheckBox EdgeAlerts (default enabled) and BigLossAlerts (opt-in), Button TestLocal and TestLoss; App.cs owns binding, Tests.cs verifies. No changed keys. Edge cards created in code.

2.6.1-beta.1: preserve IDs. Move UmbrellaIslands (UmbrellaLabel) to third tab for the full Vale group (RegionCluster 3), Nearby becomes a contextual universe action. Projection is ring-only. No new keys.

> **CRITICAL**: VIT compiles via `csc.exe` with XAML files embedded as `/resource:*.xaml` and loaded at runtime via `XamlReader` + `FindName("...")`. Renaming or removing any `Name` or `x:Key` below without a synchronized C# update in `App.cs` / `Tactical.cs` / `Splash.cs` / `SoundHistory.cs` / `Tests.cs` will cause runtime `NullReferenceException` failures.

## 1. Resource Keys (`Main.xaml`)
- `x:Key`: `Dim`, `Accent`, `Hint`, `Heading`, `Card`, `Well`, `FocusRing`, `Primary`, `Ghost`, `Rail`, `Seg`, `Compact`, `OnWideMap`, `ResizeX`, `ResizeY`

## 2. Embedded XAML Control `Name` Contracts

### `Main.xaml` (Main Window)
- **Activity rail**: `ScreenLogButton` (Button) and channel feedback `ScreenStatus` (TextBlock); other rail actions keep their existing names and types. Preserve icon content when updating tooltips or active state.
- **Templates / Chrome**: `Face`, `Mark`, `Check`, `PART_Track`, `Item`, `Bar`, `WindowArea`, `Viewport`, `Workspace`
- **Top Bar & Navigation**: `Logo`, `Wordmark`, `MyStar`, `Source`, `Origin`, `Locate`, `TimeMode`, `Clock`, `SystemSearch`, `Find`, `HistoryToggle`, `Mute`, `SettingsBar`, `ResetLayout`, `Pin`, `Help`
- **Layout Splitters**: `Modules`, `SideSize`, `RosterSize`, `FeedSize`, `LookupSize`
- **Local Monitor & Zone Management**: `IntelPanel`, `Lamp`, `State`, `ManageZones`, `Toggle`, `ZoneManager`, `ZoneTools`, `AddZones`, `DeleteZones`, `AutoMonitor`, `DeletePanel`, `DeleteSummary`, `CancelDelete`, `ConfirmDelete`, `NoZones`, `ZoneScroll`, `ZoneList`, `ZoneCount`, `Demo`, `MonitorControls`
- **Roster & Group Switching**: `Prev`, `Next`, `GroupStrip`, `NoAreas`, `Population`, `Total`, `Hostiles`, `Others`, `RosterHint`, `Roster`, `RosterEmpty`, `CopyNames`, `UseNames`, `LookupTab`
- **zKillboard Feed**: `Led`, `Count`, `Pvp`, `Pause`, `FeedRegion`, `LinkState`, `Battles`, `NoKills`
- **Channel Intelligence**: `Intelligence`, `Records`, `Filter`, `ClearLog`, `Channels`, `Logs`, `Extra`, `Browse`, `ChannelLog`, `NoLog`, `History`, `Log`
- **Star Chart & Projection Controls**: `Fit`, `Dotlan`, `Projection`, `Nearby`, `All`, `Minus`, `Plus`, `Region`, `SystemCount`, `SystemKB`, `Selected`, `Nearest`, `UseBridges`, `Bridges`, `RangeTools`, `SetRally`, `TitanRange`, `BlopsRange`, `Range`, `ProjectionTools`, `InnerCount`, `OuterCount`, `EdgeCount`, `UmbrellaIslands`, `FocusLabels`, `ShowBubbles`, `CenterUmbrella`, `Plot`, `CopyRoute`, `RouteLine`, `RangeLegend`, `Watchlist`, `Hover`
- **Drawer & Character Lookup**: `Drawer`, `KeysHelp`, `CloseDrawer`, `LookupPanel`, `ClearNames`, `Input`, `Paste`, `Search`, `Analyze`, `LookupState`, `Pilots`, `Empty`, `CopyAll`
- **Alert Composer**: `Local`, `SystemName`, `Message`, `ResetMessage`, `CopyAlert`, `Feedback`
- **Sound & Alert Settings Drawer**: `OptionsBar`, `Vol`, `VolLabel`, `TestWhite`, `TestOrange`, `TestRed`, `TestDetails`, `TestSuspect`, `TestConfirmed`, `TestLocal`, `TestLoss`, `EdgeAlerts`, `BigLossAlerts`, `Less`, `Delay`, `More`, `RedOnly`, `ChannelSound`, `UrgentLess`, `UrgentLimit`, `UrgentMore`, `MediumLess`, `MediumLimit`, `MediumMore`, `SoundLess`, `SoundLimit`, `SoundMore`, `DefaultRange`, `RangeInfo`

### `Location.xaml` (Location Dialog — 8 named elements)
`Cancel`, `Save`, `Heading`, `Select`, `Box`, `ClearBox`, `Manual`, `Note`. The 2.10.8 removal proposal above supersedes the older 14-name inventory by removing `Portal`, `Callback`, `Client`, `Connect`, `Pilot`, and `Forget` together with their Reports.cs bindings and SSO implementation.

### `Sample.xaml` (Demo Roster Window — 10 named elements)
`WithHeader`, `Roster`, `Tag`, `Symbol`, `Good`, `White`, `Missing`, `Yellow`, `Orange`, `Red`

### `Slot.xaml` (Monitor Zone Card — 14 named elements)
`Frame`, `MarkDelete`, `Number`, `Enable`, `Device`, `Title`, `Info`, `Actions`, `Shot`, `Select`, `Tune`, `Place`, `Remove`, `DeleteDetails`

### `SoundHistory.xaml` (Sound Alert History Popup — 7 named elements)
`HideHistory`, `ClearHistory`, `Grip`, `Count`, `HistoryRows`, `HistoryEmpty`, `HistoryTime`

### `Tune.xaml` (Zone Calibration Dialog — 17 named elements)
`Preview`, `NumberRect`, `Cancel`, `Done`, `Caption`, `CountHint`, `PickNumber`, `AutoNumber`, `NoNumber`, `SplitLabel`, `Split`, `LightLabel`, `Light`, `Summary`, `Unknown`, `ResetSelf`, `Note`

### `About.xaml` (About & Credits Dialog — 10 named elements)
`AboutLogo`, `AboutVersion`, `AboutAuthor`, `AboutGameId`, `AboutInspiration`, `OpenSmt`, `AboutUpdate`, `OpenReleases`, `OpenWelcome`, `CloseAbout`

### `Welcome.xaml` (First-Run Tutorial, Account Risk & Privacy Notice Dialog — 7 named elements)
`WelcomeLogo`, `WelcomeVersion`, `WelcomeAuthor`, `WelcomeGameId`, `WelcomeSmtLink`, `WelcomePolicyLink`, `AcceptWelcome`

### `VIT.xaml` & `Wordmark.xaml` (Vector Brand Assets)
- No named controls; loaded as vector artwork resources for icons, splash, and top-bar branding.

## 3. Contract Change Log
| Date | Change ID | Proposed By | Affected XAML / C# | Status |
| :--- | :--- | :--- | :--- | :--- |
| 2026-12-16 | CTR-000 | Coordinator | Baseline inventory extracted from commit `f400f5c` | Active |
| 2026-12-16 | CTR-001 | Coordinator | Added `UmbrellaIslands` toggle button in `Main.xaml` (`ProjectionTools`) & wired in `Navigation.cs` for 4-H Scheme B DOTLAN regional islands view | Active |
| 2026-12-16 | CTR-002 | Astra / lead | `Main.xaml`: add `ScreenLogButton` Button, `ScreenStatus` TextBlock (Tactical), `Rail` Button style. Move existing controls, preserve all lookup names, keys and types, including template-local Sheen (inert). Keep Modules and MonitorControls indices. | Active |
| 2026-12-16 | CTR-003 | Lead | `About.xaml` added (`AboutLogo`, `AboutVersion`, `AboutAuthor`, `AboutGameId`, `CloseAbout`); `Main.xaml`: added dark `ContextMenu`/`MenuItem`/`Separator` styles, fixed `Pin` Rail template & `Watchlist` palette, added `About`, `SetPlace`, `KbTabCore`/`KbTabNorth`/`KbTabWest`, `KbDotNorth`/`KbDotWest`, `DotlanLabel`, `UmbrellaLabel`, `TestClear`, `TestBurst`; moved `Dotlan` into `RangeTools` as icon toggle. | Active |
| 2026-12-16 | CTR-004 | Lead | Added `Themes.cs` (5 live themes via `DynamicResource` brush tokens `CanvasBg`/`RailBg`/`CardBg`/`RaisedBg`/`ActiveBg`/`WellBg`/`LineBrush`/`SubtleLine`/`DividerBrush`/`TextBrush`/`SubText`/`AccentSoft`/`PrimaryBg`/`PrimaryFg`), `ThemeButton` in left rail, and mass-entry spike/excluded-systems controls (`TestSpike`, `SpikeAlert`, `SpikeLess`, `SpikeLimit`, `SpikeMore`, `ManageExcluded`, `ExcludedPreview`) in `OptionsBar`. | Active |
| 2026-12-17 | CTR-005 | Coordinator | Added `Welcome.xaml` (`WelcomeLogo`, `WelcomeVersion`, `WelcomeAuthor`, `WelcomeGameId`, `WelcomeSmtLink`, `WelcomePolicyLink`, `AcceptWelcome`) for first-run tutorial, account-risk warning, local-memory-only capture & DPAPI privacy notice, and author/SMT credits; expanded `About.xaml` with `AboutInspiration`, `OpenSmt`, `OpenWelcome` and bumped version strings to `2.5.1`. | Active |
| 2026-12-22 | CTR-006 | Coordinator | Authorized VIT-REDRAW S0/S2. Preserve every current XAML `Name`, type, `x:Key`, and indexed `Modules` layout contract. Semantic theme tokens are runtime entries in `Main.Resources`, not new XAML `x:Key` contracts. `Themes.cs` owns token values; XAML consumes them through `DynamicResource`. Preserve all existing persisted palette IDs while adding Midnight Cyan, Carbon Amber, Arctic Blue, Deep Space Violet, and High Contrast. Sample OCR fixture, Tune calibration canvas, and fixed brand vectors remain outside global recoloring. | Active |
