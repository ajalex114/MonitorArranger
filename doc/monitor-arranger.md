# Monitor Arranger - PowerToys Module

A PowerToys utility that provides a visual popup to rearrange your multi-monitor setup with drag-and-drop, triggered by a global hotkey.

## Features

- **Global Hotkey** (`Win+Alt+P`): Toggle the monitor arrangement popup
- **Multi-Monitor Popup**: Shows on all connected monitors simultaneously
- **Visual Arrangement**: Displays monitors as proportionally-sized boxes matching your current OS arrangement
- **Monitor Identification**: Each monitor is numbered; the monitor you're currently viewing from is highlighted in blue
- **Drag-and-Drop**: Rearrange monitors by dragging the boxes to new positions
- **Orientation Control**: Change any monitor's orientation (Landscape, Portrait, Landscape Flipped, Portrait Flipped) via dropdown
- **Real-time Sync**: Changes made on any monitor's popup are instantly reflected on all other monitors' popups
- **Display Settings Link**: Quick link to open Windows Display Settings
- **Apply/Cancel**: Apply your changes to the OS or cancel to discard

## Architecture

```
MonitorArranger/
├── MonitorArranger.sln              # Solution file
├── src/
│   ├── MonitorArranger/             # C# WPF Application (standalone-buildable)
│   │   ├── MonitorArranger.csproj
│   │   ├── App.xaml(.cs)            # Entry point, hotkey mgmt, multi-window mgmt
│   │   ├── Views/
│   │   │   └── MonitorArrangerWindow.xaml(.cs)  # Main popup UI with canvas
│   │   ├── Models/
│   │   │   └── MonitorInfo.cs       # Monitor data model
│   │   ├── ViewModels/
│   │   │   └── MonitorArrangerViewModel.cs  # Canvas logic, drag, apply
│   │   ├── Helpers/
│   │   │   ├── NativeMethods.cs     # Win32 P/Invoke declarations
│   │   │   ├── MonitorHelper.cs     # Monitor enumeration & config changes
│   │   │   └── HotkeyManager.cs     # Global hotkey registration
│   │   └── Converters/
│   │       └── BooleanToBrushConverter.cs
│   └── MonitorArrangerModuleInterface/  # C++ Module Interface (PowerToys integration)
│       ├── dllmain.cpp              # PowertoyModuleIface implementation
│       ├── MonitorArrangerConstants.h
│       ├── trace.h / trace.cpp      # ETW telemetry
│       ├── pch.h / pch.cpp          # Precompiled headers
│       ├── resource.base.h          # Resource IDs
│       └── MonitorArranger.base.rc  # String resources
└── doc/
    └── monitor-arranger.md          # This file
```

## Building (Standalone)

### Prerequisites
- .NET 8 SDK
- Windows 10 (1803) or later

### Build and Run
```powershell
cd MonitorArranger
dotnet build src\MonitorArranger\MonitorArranger.csproj
dotnet run --project src\MonitorArranger\MonitorArranger.csproj
```

The app will start minimized. Press **Win+Alt+P** to toggle the popup.

## Integrating with PowerToys

To integrate this module into the PowerToys source tree:

### 1. Copy files
```
Copy: src/MonitorArranger/ → PowerToys/src/modules/MonitorArranger/MonitorArranger/
Copy: src/MonitorArrangerModuleInterface/ → PowerToys/src/modules/MonitorArranger/MonitorArrangerModuleInterface/
```

### 2. Update the C# project
- Add project references to `Common.UI`, `PowerToys.Interop`, `GPOWrapperProjection`, and `Settings.UI.Library`
- Import `Common.Dotnet.CsWinRT.props` and `Common.SelfContained.props`
- Update `App.xaml.cs` to use `NativeEventWaiter` for the invoke/terminate events instead of the standalone `HotkeyManager`

### 3. Register with the Runner
Add module references to:
- `src/runner/modules.h`
- `src/runner/modules.cpp`
- `src/runner/resource.h`

### 4. Settings UI
Create:
- `Settings.UI.Library/MonitorArrangerProperties.cs`
- `Settings.UI.Library/MonitorArrangerSettings.cs`
- `Settings.UI/ViewModels/MonitorArrangerViewModel.cs`
- `Settings.UI/SettingsXAML/Views/MonitorArrangerPage.xaml`

### 5. GPO
Add `getConfiguredMonitorArrangerEnabledValue()` to `powertoys_gpo`.

### 6. Installer
Add `MonitorArranger.wxs` to `installer/PowerToysInstallerVNext/`.

### 7. Shared Constants
Add event names to `src/common/interop/shared_constants.h`:
```cpp
inline const wchar_t SHOW_MONITOR_ARRANGER_SHARED_EVENT[] = L"PowerToys_MonitorArranger_ShowEvent";
inline const wchar_t TERMINATE_MONITOR_ARRANGER_SHARED_EVENT[] = L"PowerToys_MonitorArranger_TerminateEvent";
```

## Key Win32 APIs Used

| API | Purpose |
|-----|---------|
| `EnumDisplayMonitors` | Enumerate connected monitors |
| `GetMonitorInfo` | Get monitor position and size |
| `EnumDisplaySettings` | Get current display mode (resolution, orientation) |
| `ChangeDisplaySettingsEx` | Apply position and orientation changes |
| `RegisterHotKey` / `UnregisterHotKey` | Global hotkey (Win+Alt+P) |
| `MonitorFromPoint` | Determine which monitor the cursor is on |

## Debugging Tips

- If the hotkey doesn't register, another app may already claim Win+Alt+P
- Monitor position changes require appropriate permissions (usually standard user is sufficient)
- Check `%LOCALAPPDATA%\Microsoft\PowerToys\MonitorArranger\` for settings and logs when integrated with PowerToys
- Use `ms-settings:display` to verify changes were applied correctly
