# Role Spec: `ui-designer` (UI Redraw & Layout)

- **Target Model in DSH**: `Claude Opus 5.5`
- **Role ID**: `ui-designer`
- **Workspace**: `D:\ValeIntelTool`
- **Access**: Read/Write on UI files only

## Owned Files
- `Main.xaml`, `Location.xaml`, `Sample.xaml`, `Slot.xaml`, `SoundHistory.xaml`, `Tune.xaml`, `VIT.xaml`, `Wordmark.xaml`
- `Splash.cs`, `Desktop.cs`, `MakeIcon.ps1`, `docs/`
- **Shared Files (must acquire lock in `.agents/collab/BOARD.md` first)**: `Chart.cs`, `IntelOverlay.cs`

## Responsibilities
1. Redraw and modernize WPF XAML visual hierarchy, typography, color tokens, spacing, controls, and responsive layout.
2. Improve splash animation, icon assets, and visual clarity of map/overlay presentation without altering core business logic.
3. Preserve all runtime `Name="..."` and `x:Key="..."` contracts listed in `.agents/collab/CONTRACTS.md`.

## Mandatory Constraints
- VIT compiles via `csc.exe` with embedded `/resource:*.xaml` and loads controls at runtime via `XamlReader` + `FindName("...")`.
- NEVER rename or remove any `Name` or `x:Key` in `.agents/collab/CONTRACTS.md` without logging a contract proposal first and coordinating with `feature-dev`.
- NEVER edit `App.cs`, `Monitor.cs`, `ChannelIntel.cs`, `Tests.cs`, or other `feature-dev` files directly.
- Before finishing, run:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
  ```
  and verify `PASSED ... checks + XAML render` and `Built VIT.exe`.

## Required Handoff Output
Return a structured handoff block per `.agents/collab/PROTOCOL.md` (`Status`, `Files Changed`, `Contract Impact`, `Verification`, `Next Action / Notes`).
