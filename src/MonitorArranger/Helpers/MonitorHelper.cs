// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using MonitorArranger.Models;
using static MonitorArranger.Helpers.NativeMethods;

namespace MonitorArranger.Helpers;

/// <summary>
/// Helper class for enumerating monitors and general display utilities.
/// Does NOT contain position or orientation change logic — those live in
/// <see cref="Services.MonitorPositionService"/> and
/// <see cref="Services.MonitorOrientationService"/> respectively.
/// </summary>
public static class MonitorHelper
{
    /// <summary>
    /// Enumerates all currently active monitors and returns their info.
    /// </summary>
    public static List<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        int index = 1;

        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData) =>
        {
            var monitorInfoEx = new MONITORINFOEX();
            monitorInfoEx.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(MONITORINFOEX));

            if (GetMonitorInfo(hMonitor, ref monitorInfoEx))
            {
                var devMode = new DEVMODE();
                devMode.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf(typeof(DEVMODE));

                bool hasSettings = EnumDisplaySettings(monitorInfoEx.szDevice, ENUM_CURRENT_SETTINGS, ref devMode);

                string friendlyName = GetFriendlyName(monitorInfoEx.szDevice);

                var info = new MonitorInfo
                {
                    MonitorNumber = index++,
                    DeviceName = monitorInfoEx.szDevice,
                    FriendlyName = friendlyName,
                    X = monitorInfoEx.rcMonitor.Left,
                    Y = monitorInfoEx.rcMonitor.Top,
                    Width = monitorInfoEx.rcMonitor.Right - monitorInfoEx.rcMonitor.Left,
                    Height = monitorInfoEx.rcMonitor.Bottom - monitorInfoEx.rcMonitor.Top,
                    Orientation = hasSettings ? (DisplayOrientation)devMode.dmDisplayOrientation : DisplayOrientation.Landscape,
                    IsPrimary = (monitorInfoEx.dwFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0,
                    Handle = hMonitor,
                };

                monitors.Add(info);
            }

            return true;
        }, IntPtr.Zero);

        // Sort by position (left to right, top to bottom) and re-number
        monitors = monitors
            .OrderBy(m => m.X)
            .ThenBy(m => m.Y)
            .ToList();

        for (int i = 0; i < monitors.Count; i++)
        {
            monitors[i].MonitorNumber = i + 1;
        }

        return monitors;
    }

    /// <summary>
    /// Gets the friendly name for a display device.
    /// </summary>
    private static string GetFriendlyName(string deviceName)
    {
        var device = new DISPLAY_DEVICE();
        device.cb = System.Runtime.InteropServices.Marshal.SizeOf(typeof(DISPLAY_DEVICE));

        if (EnumDisplayDevices(deviceName, 0, ref device, 0))
        {
            return string.IsNullOrWhiteSpace(device.DeviceString) ? deviceName : device.DeviceString;
        }

        return deviceName;
    }

    /// <summary>
    /// Determines which monitor the cursor is currently on.
    /// Returns the MonitorNumber of that monitor, or -1 if not found.
    /// </summary>
    public static int GetCurrentMonitorNumber(List<MonitorInfo> monitors)
    {
        GetCursorPos(out POINT cursorPos);
        IntPtr hMonitor = MonitorFromPoint(cursorPos, MONITOR_DEFAULTTONEAREST);

        var match = monitors.FirstOrDefault(m => m.Handle == hMonitor);
        return match?.MonitorNumber ?? -1;
    }

    /// <summary>
    /// Opens the Windows Display Settings page.
    /// </summary>
    public static void OpenDisplaySettings()
    {
        ShellExecute(IntPtr.Zero, "open", "ms-settings:display", null, null, SW_SHOWNORMAL);
    }

    /// <summary>
    /// Gets the monitor that contains the specified screen point.
    /// </summary>
    public static MonitorInfo? GetMonitorAt(List<MonitorInfo> monitors, double screenX, double screenY)
    {
        return monitors.FirstOrDefault(m =>
            screenX >= m.X && screenX < m.X + m.Width &&
            screenY >= m.Y && screenY < m.Y + m.Height);
    }
}
