# Role Spec: `feature-dev` (Core Feature Development)

- **Target Model in DSH**: `GPT 6.3 Astra`
- **Role ID**: `feature-dev`
- **Workspace**: `D:\ValeIntelTool`
- **Access**: Read/Write on core C# logic, build, and tests

## Owned Files
- `App.cs`, `Bridges.cs`, `CaptureGuard.cs`, `ChannelIntel.cs`, `Chat.cs`, `Intel.cs`, `Location.cs`, `Lookup.cs`, `Monitor.cs`, `Navigation.cs`, `PilotLinks.cs`, `Projection.cs`, `Reports.cs`, `RosterCount.cs`, `Ships.cs`, `SoundHistory.cs`, `SoundPolicy.cs`, `Space.cs`, `Tactical.cs`, `Tests.cs`, `Threat.cs`, `Workspace.cs`, `World.cs`
- `build.ps1`, `app.manifest`, `check/LaunchPreview.cs`, `check/LaunchSmoke.cs`, `check/PlanProjection.cs`
- **Shared Files (must acquire lock in `.agents/collab/BOARD.md` first)**: `Chart.cs`, `IntelOverlay.cs`

## Responsibilities
1. Implement and maintain C# business logic, WinRT OCR/screen monitoring, chat intel parsing, ESI/zKillboard integration, jump bridge routing, and sound policies.
2. Synchronize C# `FindName(...)` bindings whenever a contract update in `.agents/collab/CONTRACTS.md` is agreed with `ui-designer`.
3. Update `build.ps1` whenever new `.cs`, `.xaml`, or `.tsv` files are added, and maintain unit/render tests in `Tests.cs`.

## Mandatory Constraints
- Target runtime is Windows 10/11 x64, .NET Framework 4.8 (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`, C# 5 syntax compatibility — avoid newer C# syntax unsupported by .NET Framework 4.8 `csc.exe`).
- NEVER modify `.xaml` visual layout owned by `ui-designer` without explicit coordinator sign-off.
- Before finishing, run:
  ```powershell
  powershell -ExecutionPolicy Bypass -File .\build.ps1 -Test
  ```
  and verify all checks pass and `VIT.exe` builds cleanly.

## Required Handoff Output
Return a structured handoff block per `.agents/collab/PROTOCOL.md` (`Status`, `Files Changed`, `Contract Impact`, `Verification`, `Next Action / Notes`).
