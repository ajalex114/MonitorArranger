// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using MonitorArranger.Models;
using static MonitorArranger.Helpers.NativeMethods;

namespace MonitorArranger.Services;

/// <summary>
/// Responsible solely for applying monitor orientation changes.
/// Each change is applied immediately to a single monitor without
/// affecting position or any other display setting.
/// </summary>
public static class MonitorOrientationService
{
    /// <summary>
    /// Applies an orientation change to a single monitor immediately.
    /// Handles the width/height swap required when crossing between
    /// landscape and portrait orientations.
    /// </summary>
    /// <param name="deviceName">The device name (e.g. \\.\DISPLAY1).</param>
    /// <param name="newOrientation">The desired orientation.</param>
    /// <returns>Error message string, or null on success.</returns>
    public static string? ApplyOrientationChange(string deviceName, DisplayOrientation newOrientation)
    {
        var devMode = new DEVMODE();
        devMode.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf(typeof(DEVMODE));

        if (!EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref devMode))
        {
            return $"{deviceName}: could not read current settings";
        }

        int currentOrientation = devMode.dmDisplayOrientation;
        if (currentOrientation == (int)newOrientation)
        {
            return null; // Already at this orientation
        }

        bool wasPortrait = currentOrientation == DMDO_90 || currentOrientation == DMDO_270;
        bool willBePortrait = newOrientation == DisplayOrientation.Portrait
                           || newOrientation == DisplayOrientation.PortraitFlipped;

        int fieldsToChange = DM_DISPLAYORIENTATION;

        if (wasPortrait != willBePortrait)
        {
            // Crossing between landscape and portrait requires swapping dimensions.
            (devMode.dmPelsWidth, devMode.dmPelsHeight) = (devMode.dmPelsHeight, devMode.dmPelsWidth);
            fieldsToChange |= DM_PELSWIDTH | DM_PELSHEIGHT;
        }

        devMode.dmDisplayOrientation = (int)newOrientation;
        devMode.dmFields = fieldsToChange;

        // Apply immediately (no CDS_NORESET) — single monitor, no batch.
        int result = ChangeDisplaySettingsEx(
            deviceName,
            ref devMode,
            IntPtr.Zero,
            CDS_UPDATEREGISTRY,
            IntPtr.Zero);

        if (result != DISP_CHANGE_SUCCESSFUL)
        {
            return $"{deviceName}: {DescribeError(result)}";
        }

        return null;
    }

    private static string DescribeError(int result) => result switch
    {
        -1 => "driver rejected the change",
        -2 => "unsupported display mode",
        -3 => "failed to write to registry",
        -4 => "invalid parameter",
        1 => "restart required",
        _ => $"error code {result}",
    };
}
