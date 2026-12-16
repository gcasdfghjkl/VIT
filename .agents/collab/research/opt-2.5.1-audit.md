# VIT 2.5.1 Codebase Optimization & Privacy/Security Audit (`RES-251`)

- **Author**: `intel-researcher` (Gemini 4 Neon)
- **Date**: 2026-12-17
- **Scope**: Read-only full audit of all runtime C# source files (`*.cs`, excluding `Tests.cs`) and `app.manifest` in `D:\ValeIntelTool` (baseline `2.4.10`, target runtime `.NET Framework 4.8` pre-installed on Windows 10/11 x64).
- **Contract Impact**: **None** — all recommended optimizations are internal to C# / `app.manifest` and preserve 100% of XAML `Name` / `x:Key` contracts in `.agents/collab/CONTRACTS.md` and behavioral compatibility with all 559+ checks in `Tests.cs`.

---

## Executive Summary & Prioritized Optimization Roadmap

| Priority | Slice | Target Files & Lines | Impact | Risk |
| :--- | :--- | :--- | :--- | :--- |
| **P0** | Freeze & cache `UI.Ink(string hex)` globally via `ConcurrentDictionary<string, Brush>` | `App.cs:42`, `Themes.cs:168-173`, `Chart.cs:41,68-72`, `Splash.cs:20,70-75` | Eliminates hundreds of unfrozen `SolidColorBrush` allocations + `ColorConverter` parses per 550ms/1s tick & hover | Very Low (verified 0 brush mutations across entire repo) |
| **P0** | Freeze & cache `Pen` + `DashStyle` in `StarChart` (`PenOf` helper) + fix `textCache` leak on font switch + single DPI lookup per `OnRender` | `Chart.cs:31-35,42,45-61,84,249-275,319-333`, `Projection.cs:311,373-377,405,443-475,493-506`, `Navigation.cs:355-362`, `IntelOverlay.cs:34,42-69,102-114,251,262`, `PilotLinks.cs:129-149`, `World.cs:100-104,118-129`, `Themes.cs:79-89` | Cuts Gen0/WPF `DrawingContext` overhead drastically during pan/zoom/1s intel ticks; fixes stale-font bug after `ApplyFontStyle` | Very Low |
| **P0** | Hoist ~35 inline `Regex.*` calls to `static readonly Regex` (`Compiled`) & replace dynamic `Regex.IsMatch` in loops with zero-alloc word-boundary check | `ChannelIntel.cs:11-24,26,104,111,113,229-245,282,290,313,323,358,458,528,548-554,612-639,667`, `ScreenLog.cs:102,107,153`, `Navigation.cs:26-27`, `Bridges.cs:72-73`, `Chat.cs:110`, `Intel.cs:175-176`, `Location.cs:31-32,91,159`, `Lookup.cs:36`, `RosterCount.cs:103`, `Threat.cs:32`, `Desktop.cs:41` | Eliminates .NET 4.8 static `Regex.CacheSize` (default 15) thrashing and dynamic regex compilation per pilot name | Very Low |
| **P0** | Optimize 1s/5s timer hot paths: O(N²) → O(N) in `IntelFrame.Build`, skip redundant `Battles.ItemsSource` resets in `PaintFeed` | `ChannelIntel.cs:718-729`, `Tactical.cs:233,237,355-396,718-762` | Stops 5s full `ListBox` visual-tree tear-down when kill feed is unchanged; removes O(N²) scan every 1s | Low (keep exact `force` & `Hits`/`Losses` diff checks) |
| **P1** | Centralize TLS 1.2 + TLS 1.3 setup (with Win10 fallback) + add `GZip|Deflate` decompression across all `HttpClient`s | `App.cs:1201`, `Space.cs:154-156`, `Location.cs:52,59`, `Lookup.cs:24-25`, `Desktop.cs:22-23`, `Bridges.cs:18-19`, `Threat.cs:18-20` | Enables TLS 1.3 on Win11 without breaking Win10; covers previously unconfigured `BridgeSource` & `Threat` clients; reduces JSON bandwidth | Very Low |
| **P1** | Add Windows 10/11 `<compatibility><supportedOS>` GUID (+ `longPathAware`) to `app.manifest` | `app.manifest:1-9` | Removes legacy Windows 8 version-lie/PCA shims while staying 100% on pre-installed `.NET Framework 4.8` | Very Low |
| **P1** | Hardware/OS resource & OCR polish: reuse `SHA256` per scan frame, event-driven WinRT OCR wait (`ManualResetEventSlim`), cache `OcrEngine`, short-TTL PID cache in `WindowGuard`, thread-safe `Lookup`/`EsiLocation` caches | `Monitor.cs:311`, `Intel.cs:59,81-89`, `ScreenLog.cs:48,216-217`, `CaptureGuard.cs:29,39-51`, `Lookup.cs:26,65`, `Location.cs:53` | Removes per-row crypto handle churn, cuts up to 10ms latency/OCR call, stops opening `exefile` process handles 2×/zone/550ms | Low |
| **P2** | Minor GC & startup polish: pre-size `Universe` dicts, fast-path `Universe.Find`, single-pass `drop`/`probes` in `Ships.Read`, guard empty `LogBook.Update` dir scan, cache `SplashArt` static pens/brushes | `Space.cs:41-42,101`, `Ships.cs:107-108`, `Chat.cs:165-167`, `Splash.cs:104-122,229-409`, `Projection.cs:284-296` | Faster cold start, zero 500ms disk scan when Chatlogs has no matching channels, smoother splash | Very Low |

---

## 1. WPF & Rendering Performance Audit

### 1.1 Uncached, Unfrozen `UI.Ink(string hex)` (`App.cs:42`)
- **Finding**: `App.cs:42` implements `public static Brush Ink(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); }`. Every call parses the hex string and allocates an **unfrozen** `SolidColorBrush`.
- **Hot Callers**:
  - Every 550ms poll (`Dashboard.Poll` → `RefreshReport`): `App.cs:198-199` (`RegionView.Info`), `App.cs:1018` (`SetState`), `Reports.cs:182-186` (group strip), `Reports.cs:255-257` (`SetPlace` unconditionally reassigns 3 new brushes every 550ms).
  - Mouse hover & every 5s `PaintFeed`: `Navigation.cs:314,337` (`ShowRoute`), `Tactical.cs:665` (`SetStatus` on every killmail), `Navigation.cs:163-274`.
- **Verification**: Full codebase scan confirmed **zero** mutations of `.Opacity` or `.Color` on any `Brush` returned by `UI.Ink`.
- **Fix**: Cache frozen `SolidColorBrush` instances in `UI.Ink` via `ConcurrentDictionary<string, Brush>(StringComparer.OrdinalIgnoreCase)`. `Themes.cs:168-173` (`BrushOf`), `Chart.cs:68-72` (`StarChart.Ink`), and `Splash.cs:70-75` (`SplashArt.Ink`) can share `UI.Ink`.

### 1.2 Uncached, Unfrozen `Pen` & `DashStyle` Inside `StarChart.OnRender`
- `Chart.cs:42`: Instance fields `line`, `dim`, `near` are never frozen (`.Freeze()`).
- Per-frame `new Pen(...)` (and per-frame `new DashStyle(new double[]{...}, 0)`) inside `OnRender` loops:
  - `Chart.cs:35` (`LocalCount`), `Chart.cs:84` (`DrawTriglavian`), `Chart.cs:249-251` (`DrawRegion` 3 pens), `Chart.cs:265,268,273,275` (per-star inside `foreach (var a in cluster)`), `Chart.cs:319,321,330,333` (world `foreach (var a in ordered)`).
  - `Projection.cs:311` (`DrawProjectionNames` per Triglavian star), `Projection.cs:373-377` (`ProjectionGates`: 5 pens + 2 new `DashStyle`s/frame), `Projection.cs:405` (`DrawIslandCard`), `Projection.cs:443,447-450,458,475` (`DrawBands`: 6 pens + 3 new `DashStyle`s/frame), `Projection.cs:493-494,506` (`DrawReach`).
  - `Navigation.cs:355-362` (`DrawNavigation`: 6 pens/frame).
  - `IntelOverlay.cs:34` (`DrawMissing`), `IntelOverlay.cs:42,47-48,51,60,69` (`Warning`: includes `new DashStyle(new double[]{3,2},0)` per ESS alert), `IntelOverlay.cs:102,112,114` (`Trail`: plus `new LinearGradientBrush` at line 113), `IntelOverlay.cs:251,262` (`DrawIntel` per bubble).
  - `PilotLinks.cs:129,132,149` (`DrawPilot`: 3 pens per pilot row per bubble per frame).
  - `World.cs:100,102-103` (`DrawGraph`: 1 pen per tint batch per frame when `zoom >= 9`, with rounded caps).
- **Fix**: Add a frozen pen cache helper on `StarChart` (e.g., `PenOf(string hex, double thickness, DashStyle dash = null, bool round = false)` with frozen static `DashStyle` constants) and freeze `line`, `dim`, `near`.

### 1.3 `FormattedText` / `Typeface` Caching & Font-Switch Bug
- **Bug in `Chart.cs:45-61` (`ApplyTheme`) + `World.cs:118-129` (`ChartText`)**: `ApplyTheme` updates `font = Themes.ActiveMapTypeface; uiFont = Themes.ActiveUiTypeface;` without clearing `textCache` (`World.cs:14`), and `ChartText`'s key (`color+"|"+size+"|"+dpi+"|"+value`) omits `Themes.FontId`. Switching fonts leaves stale `FormattedText` entries cached. **Fix**: call `textCache.Clear()` inside `ApplyTheme` (and clear any cached `Note` texts).
- **Repeated `VisualTreeHelper.GetDpi(this).PixelsPerDip`**: Called per star in `World.cs:120`, per badge in `Chart.cs:31`, and per text run in `IntelOverlay.cs:93`. **Fix**: Sample `renderDpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;` once at the top of `OnRender` (`Chart.cs:300`).
- **Redundant `FormattedText` allocations**:
  - `Chart.cs:31` (`LocalCount`) creates `new FormattedText` every frame → reuse `ChartText(n.ToString(), 12, "#FFFAFA")`.
  - `PilotLinks.cs:139` creates 4 `FormattedText` objects for static tag labels (`投子`/`单浪`/`小队`/`无威胁`) per pilot per bubble every frame → cache in a bounded `noteCache` cleared on `ApplyTheme`.
- **`Themes.cs:79-89`**: `ActiveMapTypeface` and `ActiveUiTypeface` construct `new Typeface(...)` on every read → cache per `FontId`.

### 1.4 Timer & `OnRender` Structural Hotspots
- **`Tactical.cs:237, 718-762` (`PaintFeed`)**: Runs unconditionally every 5 seconds (`tick % 5 == 0`) even with zero killmail changes, calling `ShowRoute(pointer)` (which triggers `Chart.InvalidateVisual()` at `Navigation.cs:339`) and reassigning `box.ItemsSource = list` (`Tactical.cs:756`), forcing WPF `ListBox` to rebuild up to 200 visual containers every 5s. **Fix**: Diff `Chart.Hits`, `losses`, and the rendered `KillRow` sequence (e.g., stamp of `Id`/`Ship`/`Alliance`/`Jumps`/`TimeMode`) and skip `box.ItemsSource = list` and redundant `InvalidateVisual()` when nothing changed (unless `force == true`).
- **`Projection.cs:284-296` (`DrawProjectionNames`)**: Calls `LabelRank(a)` twice per star (sort + body), and calls `Route.Contains(a)` (`List<Star>.Contains` linear scan) inside the loop. Use a `HashSet<int> routeIds` (or reuse `emphasized`/precompute ranks).
- **`IntelOverlay.cs:57-60, 119-123` (Advisory — Medium complexity)**: `Warning` and `Trail` create new `DoubleAnimation`/`PointAnimation` + `.CreateClock()` inside `OnRender` on every render pass. During 60fps pan/zoom with active watches or tracks, this churns WPF `AnimationClock`s. Keep in mind for a future phase or replace with lightweight deterministic phase opacity/position when clocks are already driven by 1s ticks (defer unless tested carefully with `Tests.cs` render tests).
- **`Splash.cs:104-122, 229-409`**: Allocates `RectangleGeometry`, `LinearGradientBrush`, `Typeface`, `StreamGeometry` arcs, and per-character `FormattedText` (`Tracked("V 2.4.10", ...)`) at 60fps for 1.25s. Caching static clip/pens/brushes and version text is safe and low-effort (P2).

---

## 2. Regex, Parsing & Memory Hot Paths Audit

### 2.1 Static `Regex.CacheSize` (Default 15) Thrashing & Missing `Compiled`
In .NET Framework 4.8, static `Regex.IsMatch`/`Match`/`Matches`/`Replace`/`Split` methods share a process-wide LRU cache of only **15** patterns (`Regex.CacheSize`). VIT currently executes **35+ distinct inline static `Regex.*` patterns** across runtime files, causing continuous cache eviction and regex recompilation:

1. **`ChannelIntel.cs`** (15 static `Regex` fields at lines `12-24,27,36-37,39-41` lack `RegexOptions.Compiled`; plus **28 inline static `Regex.*` calls**):
   - Line `26` (`CleanLinkedPilot`), `104` (`PrecededBySingleSpaceWord`), `111` & `113` (`Extract`), `229-235` (`FormatBankText`, 7 calls), `241-245` (`Tags`, 5 calls), `282` & `667` (duplicate `nv` regex), `290` (`clear`), `313` (`pureHull`), `323` (`casualOnly`), `528` (`envelope`), `548` (`query`), `551` & `554` (`counted`), `612` (`hasUnparsedText`), `618` (`segments`), `620` (whitespace collapse), `622` (2 checks/segment), `639` (ambiguous segment).
   - **Dynamic Regex inside loops (`ChannelIntel.cs:358` & `458`)**: `Regex.IsMatch(text, @"(?<![a-z0-9])" + Regex.Escape(t) + @"(?![a-z0-9])", Flags)` compiles a brand-new regex for every unique pilot name/word and evicts static patterns! **Fix**: Replace with a 10-line zero-allocation `ContainsAsciiToken(string text, string term)` helper using `IndexOf(..., StringComparison.OrdinalIgnoreCase)` + ASCII `[a-z0-9]` boundary checks — 100% semantically identical.
2. **`ScreenLog.cs`**:
   - Lines `102, 107`: Inline `Regex.IsMatch(body.Substring(...), @"\*|\s{2,}|[,，;；/|:：()（）]")` runs **inside the per-character loop** (`for (int i = 0; i <= body.Length; i++)`)! Hoist to `static readonly Regex` (or inline char scan avoiding `Substring`).
   - Line `153`: Two inline `Regex.IsMatch` calls inside `Classify` loop.
   - Line `48`: `Key(e.Text)` is computed **twice** per `recent` entry (`Body = Key(e.Text), Fuzzy = FuzzyKey(Key(e.Text))`). Compute once.
3. **`Navigation.cs:26-27`** (`Routes.Parse`): Two inline `Regex.Split` calls executed per line of bridge input.
4. **`Bridges.cs:72-73`** (`ParseFeed`), **`Chat.cs:110`** (`Listener` header), **`Intel.cs:175-176`** (`NameCache.Clean`), **`Location.cs:31-32,91,159`**, **`Lookup.cs:36`** (runs per line up to 5,000 names!), **`RosterCount.cs:103`**, **`Threat.cs:32`**, **`Desktop.cs:41`**.
- **Fix**: Hoist all fixed patterns to `static readonly Regex` with `RegexOptions.Compiled` (matching `Ships.cs:15`), and replace `ChannelIntel.cs:358,458` with `ContainsAsciiToken`.

### 2.2 O(N²) History Reconciliation in `IntelFrame.Build` (`ChannelIntel.cs:718-729`)
- Runs **every 1 second** (`Tactical.cs:233` → `UpdateOverlay()` → `IntelFrame.Build(reports, ...)`).
- For each of up to 400 signals in `history`, line `721` linearly scans `seenChrono.Any(...)`, line `723` scans `seenChrono.FindLastIndex(...)`, and line `725` (`ReconcileWithHistory`) scans `seenChrono` backwards again.
- **Fix**: Maintain `Dictionary<string, int> lastDangerBySysChan` (keyed by `item.At.Id + "|" + item.Channel`, cleared/invalidated on `Kind == "安全"`) while building `seenChrono` so line 721–724 becomes O(1) lookup, and `ReconcileWithHistory` still receives `seenChrono` identically only when a prior within-150s danger exists.

### 2.3 `Chat.cs` (`LogBook`), `Ships.cs`, `Space.cs`
- **`Chat.cs:165-167` (`LogBook.Update`)**: When `sessions.Count == 0` (e.g., `Chatlogs` exists but no configured intel channels have files yet), `sessions.Count > 0` is false so `dir.EnumerateFiles("*.txt")` runs **every 500ms** instead of respecting `scanAfter` (+4s) & `directoryTime`. **Fix**: Allow the 4s `scanAfter && directoryTime == dir.LastWriteTimeUtc` fast-return even when `sessions.Count == 0` (after the first scan sets `directoryTime`).
- **`Ships.cs:107-108`**: Runs `drop.IsMatch` + `drop.Replace` and `probes.IsMatch` + `probes.Replace` (each regex twice per line). Using a `MatchEvaluator` (`m => { flagged = true; return "|"; }`) halves those passes with identical output.
- **`Space.cs:41-42, 101`**: Pre-size `Universe.Stars` (`9000`) and `Universe.Index` (`18000`) to avoid ~12 startup rehashes; fast-path `Universe.Find` to skip double `.Trim()` when no leading/trailing whitespace or `*` is present.
- **`Chat.cs:26` (`Signal.BubbleKey`)**: Note that `Signal.Kind` and `Signal.At` are mutated during `ChannelIntel.Context`/`Clone`, so do **not** blindly cache `BubbleKey` without tracking mutation; leave as-is unless guarded by `(Kind, At)`.

---

## 3. GDI / WinRT OCR / Networking / Threading & Resource Safety

### 3.1 GDI+ & Audio Resource Disposal — Clean, with Minor Hardening
- **Bitmaps & Graphics**: All `Reader.Capture` callers (`App.cs:586,1070`, `Reports.cs:364`, `Location.cs:283-284`, `ScreenLog.cs:193`), `Calibration` (`App.cs:90,97`), `NameOcr.Recognize` (`Intel.cs:33-55`), `Reader.Annotate` (`Monitor.cs:319-347`), `RosterCount` (`RosterCount.cs:123,152-153`), and `Picker.OnPaint` (`Monitor.cs:572-609`) properly dispose `Bitmap`/`Graphics`/`Pen`/`Brush`/`Font`/`ImageAttributes`.
- **Tray & Audio**: `Desktop.cs:156-161` disposes `NotifyIcon`/`ContextMenuStrip`/`Icon`; `Monitor.cs:426-430` (`Chime.Dispose`) stops and disposes `SoundPlayer` + `MemoryStream`.
- **Hardening**:
  - `Monitor.cs:311` (`Reader.Scan`): Allocates/disposes `SHA256.Create()` **inside the per-row loop** for every non-friendly pilot every 550ms! Move `using (var sha = SHA256.Create())` once outside the row loop (or lazy-create once per `Scan` call) — zero semantic change, eliminates N-1 crypto allocations/frame.
  - `Intel.cs:152` (`NameCache`): Add `Dispose()` (called on `Main.Closed`) to dispose any queued `Bitmap`s if the app exits before `Submit()`.

### 3.2 WinRT OCR & `WindowGuard` Hotspots
- **Busy-sleep wait in `Intel.cs:81-89` (`NameOcr.RecognizeImage`)**: Polls `operation.Status == AsyncStatus.Started` with `Thread.Sleep(10)` up to 6000ms. **Fix**: Use `using (var done = new ManualResetEventSlim(false))` + `operation.Completed = (op, st) => done.Set();` + `if (!done.Wait(6000)) { operation.Cancel(); throw new TimeoutException("OCR 超时"); }` — wakes immediately on completion with exact same 6000ms timeout and cancellation semantics.
- **Repeated `OcrEngine` creation (`Intel.cs:59`, `ScreenLog.cs:216-217`)**: Calls `OcrEngine.TryCreateFromLanguage(new Language("en-US"))` (and `zh-Hans-CN`) on every OCR invocation. **Fix**: Cache resolved `OcrEngine` instances per language tag (thread-safe lazy/locked cache; note `OcrEngine` is WinRT `Threading(Both)`/`Agile`, and `RecognizeAsync` is safe to reuse).
- **Repeated `Process.GetProcessById` in `CaptureGuard.cs:39-51`**: `WindowGuard.IsClient` opens a kernel process handle via `Process.GetProcessById((int)pid)` **twice per enabled zone every 550ms** (`App.cs:1063,1072`) to check `p.ProcessName == "exefile"`. **Fix**: Add a short-TTL cache (e.g., 4 seconds, keyed by `(IntPtr root, uint pid)`) inside `WindowGuard`, and reuse a field `StringBuilder(100)` in `Switching()` (`CaptureGuard.cs:29`) instead of allocating per call.

### 3.3 Networking, TLS 1.2/1.3 & Threading Safety
- **All 6 `HttpClient`s are properly static singletons** (`Space.cs:154`, `Location.cs:52`, `Lookup.cs:25`, `Desktop.cs:22`, `Bridges.cs:18`, `Threat.cs:18`), and all `HttpRequestMessage` / `HttpResponseMessage` instances are properly disposed via `using`.
- **TLS 1.2 / 1.3 Configuration Flaw**:
  - `Space.cs:156`, `Location.cs:59`, `Lookup.cs:24`, and `Desktop.cs:23` each overwrite `ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;`, which **explicitly disables TLS 1.3** on Windows 11!
  - Meanwhile `Bridges.cs` (`BridgeSource`) and `Threat.cs` (`Threat`) do **not** configure `ServicePointManager.SecurityProtocol` at all.
  - **Fix**: Centralize a helper (called once in `Program.Main` at `App.cs:1201` AND in static constructors as safety net):
    ```csharp
    // Enable TLS 1.2 + TLS 1.3 (0x3000) where Windows Schannel supports it; fall back to TLS 1.2 on older Win10 builds.
    try { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288; }
    catch (NotSupportedException) { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; }
    ```
- **HTTP Compression & Buffer Limits**: Add `AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate` to `Lookup.cs:25`, `Desktop.cs:22`, `Threat.cs:18`, `Location.cs:52` (matching `Space.cs:155`), and cap `MaxResponseContentBufferSize` on `Lookup.cs` / `Desktop.cs` (e.g., `2 * 1024 * 1024`).
- **Thread-Safety & O(N²) Batch Lookup**:
  - `Lookup.cs:26` (`cache`) and `Location.cs:53` (`systems`): Convert `Dictionary` → `ConcurrentDictionary` so concurrent callers cannot race.
  - `Lookup.cs:65`: `pending.Skip(i).Take(500).Contains(pilot.Name, ...)` does a linear scan per returned pilot (up to 500×500 = 250k comparisons per batch). Pre-build a `HashSet<string>(batch, StringComparer.OrdinalIgnoreCase)` once per chunk.

### 3.4 `app.manifest` Compatibility Modernization (Zero Runtime Download)
- Current `app.manifest` (`lines 1-9`) declares `asInvoker` and `PerMonitorV2` DPI awareness, but **omits `<compatibility>`**.
- Without `<supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/>` (Windows 10 & Windows 11), Windows applies legacy Windows 8 compatibility shims/version-lie to `VIT.exe`.
- **Safe Addition** (zero dependency change; stays on pre-installed Windows 10/11 `.NET Framework 4.8`):
  ```xml
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <!-- Windows 10 and Windows 11 -->
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/>
    </application>
  </compatibility>
  ```
  Plus `<longPathAware xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">true</longPathAware>` inside `<windowsSettings>`.

---

## 4. Privacy & Security Statement Verification (100% Code Audit)

| Statement | Verdict | Exact Code Evidence | Nuances / Transparency Notes |
| :--- | :---: | :--- | :--- |
| **(a) Zone/screen captures processed strictly in memory; NEVER saved to disk or uploaded** | **VERIFIED** | `Reader.Capture` (`Monitor.cs:208-219`) only creates in-memory `Bitmap`s. All 5 call sites (`App.cs:586,1070`, `Reports.cs:364`, `Location.cs:283`, `ScreenLog.cs:193`) pass pixels only to in-memory `Reader.Scan`, local WinRT `OcrEngine` (`Intel.cs:57-90`, `ScreenLog.cs:216-245`), or in-memory WPF `BitmapSource` (`App.cs:43-53`), then `Dispose()`. Zero `Bitmap.Save`, zero image disk writes, zero image HTTP uploads. Only runtime disk writes are `settings.json` (`Monitor.cs:162-164`) and `r2z2.lock`/`r2z2.position` (`Space.cs:182,190`). | Windows OCR (`Windows.Media.Ocr.OcrEngine`) executes 100% locally offline. |
| **(b) Character lookup & threat analysis only submit listed names or character IDs** | **VERIFIED** | `Lookup.Resolve` (`Lookup.cs:55-60`) POSTs only `string[]` character names to `esi.evetech.net/universe/ids`. `Threat.Submit` (`Threat.cs:75-79`) POSTs only `\n`-joined ESI-matched character names (max 50) to `api.localthreat.xyz/v1/reports` on explicit click. `Threat.Load`/`CheckBlops` (`Threat.cs:97-105`) GETs only `zkillboard.com/api/stats/characterID/{id}/kills/`. | Also disclose transparently: (1) `PilotLinks.cs:34-59` (`Tactical.cs:495`) auto-verifies suspected/marked dropper names via ESI+zKB (still only submits the reported hostile name/ID); (2) `Space.cs` reads public zKB R2Z2 stream & resolves killmail type/alliance IDs; (3) `Desktop.cs:19-93` checks GitHub Releases API once on startup with zero user data; (4) `Bridges.cs` only accesses ESI/HTTPS bridge feed if user explicitly opts in. |
| **(c) `settings.json` stores character name/ID, manual system name, capture coords, Client ID, and DPAPI CurrentUser-encrypted ESI refresh token** | **VERIFIED** | `Place` (`Location.cs:23-41`): `Manual`, `Pilot`, `Character`, `Client`, `Box`, and `ProtectedRefresh` encrypted via `ProtectedData.Protect(Encoding.UTF8.GetBytes(refresh), null, DataProtectionScope.CurrentUser)` (`Location.cs:36`). `Zone` (`Monitor.cs:17-24`): `X,Y,Width,Height,Device,NameStart,Light,SelfHash,Population,Location`. Access tokens (`EsiLocation.access`, `Location.cs:54`) stay RAM-only and are never written to disk. | `settings.json` (`Monitor.cs:44-87`) also persists `LogPath`, channel keywords (`ChannelKeys`/`IntelWords`), jump bridges (`Bridges`/`EsiBridges`/`FeedBridges`/`BridgeUrl`), `MarkedDroppers`/`PilotTags`, `Rally`, `ExcludedSystems`, and UI prefs — reinforcing the warning never to share `settings.json`. Note `EsiLocation.EsiTrackingDisabled = true` (`Location.cs:47`) currently disables ESI location binding while `BridgePilot` retains DPAPI protection. |
| **(d) NO game memory reading, cache scraping, automated keystrokes, or continuous clipboard monitoring** | **VERIFIED** | Exhaustive scan of all `DllImport`s (`App.cs:219-221,937`, `CaptureGuard.cs:14-19`, `Monitor.cs:477,551,559-560`): **zero** `ReadProcessMemory`/`OpenProcess`/`SendInput`/`keybd_event`/`mouse_event`/`AddClipboardFormatListener`/`SetClipboardViewer`/Registry APIs. `CaptureGuard.cs:46-47` uses `Process.GetProcessById(pid).ProcessName` strictly to confirm the foreground/capture window is `exefile`. Only reads plain-text EVE chatlogs (`Chat.cs:101`). All 4 `Clipboard` calls (`App.cs:1159,1166`, `Navigation.cs:121`, `Reports.cs:126`) are user-triggered. | Precision note for statement wording: `Clipboard.GetText()` (`App.cs:1166`) is triggered by clicking `粘贴名单` (`App.cs:1125`) **or** pressing the user-invoked global hotkey `Ctrl+Alt+L` (`App.cs:422`). There is zero background/continuous clipboard monitoring. |

---

## 5. Recommended Downstream Task Slices

1. **`feature-dev` (GPT 6.3 Astra)** — Core Optimization Slice (owned `*.cs`, `app.manifest`, `Tests.cs`):
   - **Slice A (WPF & Render Cache)**: Freeze/cache `UI.Ink` (`App.cs`, `Themes.cs`), add `PenOf` + frozen `DashStyle`s in `StarChart` (`Chart.cs`, `Projection.cs`, `Navigation.cs`, `IntelOverlay.cs`, `PilotLinks.cs`, `World.cs`), fix `textCache.Clear()` in `ApplyTheme`, sample DPI once per `OnRender`, diff-guard `PaintFeed` (`Tactical.cs`). *(Requires shared-file lock on `Chart.cs` and `IntelOverlay.cs` in `BOARD.md`.)*
   - **Slice B (Regex & Parsing Hot Paths)**: Hoist inline `Regex` patterns to `static readonly Regex` (`Compiled`) across `ChannelIntel.cs`, `ScreenLog.cs`, `Navigation.cs`, `Bridges.cs`, `Chat.cs`, `Intel.cs`, `Location.cs`, `Lookup.cs`, `RosterCount.cs`, `Threat.cs`, `Desktop.cs`; replace `ChannelIntel.cs:358,458` dynamic regexes with `ContainsAsciiToken`; make `IntelFrame.Build` reconciliation O(N); guard empty `LogBook.Update` scans; single-pass `Ships.Read`; pre-size `Universe` dicts & fast-path `Universe.Find`.
   - **Slice C (Resource, OCR, TLS & Manifest)**: Reuse `SHA256` per `Reader.Scan` frame (`Monitor.cs`), `ManualResetEventSlim` + cached `OcrEngine` (`Intel.cs`, `ScreenLog.cs`), short-TTL PID cache in `WindowGuard` (`CaptureGuard.cs`), centralized TLS 1.2/1.3 + GZip/Deflate + `ConcurrentDictionary` caches (`App.cs`, `Space.cs`, `Location.cs`, `Lookup.cs`, `Desktop.cs`, `Bridges.cs`, `Threat.cs`), add Win10/11 `supportedOS` + `longPathAware` to `app.manifest`.
   - **Slice D (Regression Tests)**: Add unit checks in `Tests.cs` for frozen/cached `UI.Ink`, `ContainsAsciiToken` parity, `IntelFrame.Build` reconciliation parity, TLS protocol floor, and font-switch `StarChart` cache invalidation; run `powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test`.
2. **`ui-designer` (Claude Opus 5.5)** *(Optional / if desired for 2.5.1)*:
   - `Splash.cs` static pen/brush/version-text caching (owned by `ui-designer`), and/or adding a concise Privacy & Security summary line in `About.xaml` (only if Coordinator approves and updates `CONTRACTS.md`).
3. **`fast-worker` (DeepSeek V4.1 Flash)**:
   - Sync `README.md` privacy/security section (noting `Ctrl+Alt+L` hotkey + `settings.json` extra fields + startup GitHub release check if desired), bump version to `2.5.1`, update `ReleaseNotes.md` / `BETA.txt` / `FEEDBACK.txt`, and package via `PackBeta.ps1`.
