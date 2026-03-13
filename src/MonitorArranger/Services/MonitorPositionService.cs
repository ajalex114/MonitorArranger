// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using MonitorArranger.Models;
using static MonitorArranger.Helpers.NativeMethods;

namespace MonitorArranger.Services;

/// <summary>
/// Responsible solely for applying monitor position (arrangement) changes.
/// Only touches DM_POSITION — orientation is handled entirely by
/// <see cref="MonitorOrientationService"/>.
/// </summary>
public static class MonitorPositionService
{
    /// <summary>
    /// Applies new positions to the specified monitors.
    /// Only modifies position fields. Preserves the full DEVMODE (orientation,
    /// resolution, refresh rate, etc.) by keeping all dmFields from the current
    /// settings and only changing the position values.
    /// </summary>
    public static string? ApplyPositionChanges(
        List<(string DeviceName, int NewX, int NewY)> monitorChanges)
    {
        // Phase 1: Read ALL monitors' current settings up-front.
        // Doing this before any writes avoids stale reads from interleaving.
        var snapshots = new List<(string DeviceName, int NewX, int NewY, DEVMODE DevMode)>();

        foreach (var (deviceName, newX, newY) in monitorChanges)
        {
            var devMode = new DEVMODE();
            devMode.dmSize = (short)System.Runtime.InteropServices.Marshal.SizeOf(typeof(DEVMODE));

            if (!EnumDisplaySettings(deviceName, ENUM_CURRENT_SETTINGS, ref devMode))
            {
                return $"{deviceName}: could not read current settings";
            }

            snapshots.Add((deviceName, newX, newY, devMode));
        }

        // Phase 2: Write only monitors whose position actually changed.
        // Preserve ALL dmFields from EnumDisplaySettings so the driver keeps
        // orientation, resolution, refresh rate, etc. intact.
        bool anyChanged = false;

        foreach (var (deviceName, newX, newY, originalDevMode) in snapshots)
        {
            if (originalDevMode.dmPositionX == newX && originalDevMode.dmPositionY == newY)
            {
                continue; // Position unchanged — don't touch this monitor.
            }

            var devMode = originalDevMode; // struct copy — keeps all current values
            devMode.dmPositionX = newX;
            devMode.dmPositionY = newY;
            devMode.dmFields |= DM_POSITION; // Ensure DM_POSITION is set, keep everything else

            // CDS_NORESET: write to registry only, do not apply yet.
            // Ignore the return value — intermediate states may be invalid.
            ChangeDisplaySettingsEx(
                deviceName,
                ref devMode,
                IntPtr.Zero,
                CDS_UPDATEREGISTRY | CDS_NORESET,
                IntPtr.Zero);

            anyChanged = true;
        }

        if (!anyChanged)
        {
            return null; // Nothing changed — no commit needed.
        }

        // Phase 3: Commit all changes atomically. This is where the driver
        // validates the complete layout and either applies everything or rejects it.
        int commitResult = ChangeDisplaySettingsEx(
            null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero);

        if (commitResult != DISP_CHANGE_SUCCESSFUL)
        {
            return $"Display driver rejected the arrangement: {DescribeError(commitResult)}";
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
