// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;

namespace MonitorArranger.Services;

/// <summary>
/// Validates monitor arrangements before applying them.
/// Checks for overlapping monitors and disconnected (isolated) monitors.
/// </summary>
public static class LayoutValidator
{
    /// <summary>
    /// Represents a monitor rectangle for validation purposes.
    /// </summary>
    public readonly record struct MonitorRect(string DeviceName, int X, int Y, int Width, int Height);

    /// <summary>
    /// Validates the proposed layout. Returns null if valid,
    /// or a user-friendly error message describing the problem.
    /// </summary>
    public static string? Validate(List<MonitorRect> monitors)
    {
        if (monitors.Count <= 1)
        {
            return null;
        }

        // Check 1: No overlaps
        string? overlapError = CheckOverlaps(monitors);
        if (overlapError != null)
        {
            return overlapError;
        }

        // Check 2: All monitors are connected (contiguous layout)
        string? isolationError = CheckConnectivity(monitors);
        if (isolationError != null)
        {
            return isolationError;
        }

        return null;
    }

    /// <summary>
    /// Checks whether any two monitors overlap.
    /// Two rectangles overlap if they share interior area (touching edges is OK).
    /// </summary>
    private static string? CheckOverlaps(List<MonitorRect> monitors)
    {
        for (int i = 0; i < monitors.Count; i++)
        {
            for (int j = i + 1; j < monitors.Count; j++)
            {
                var a = monitors[i];
                var b = monitors[j];

                // Two rects overlap if none of the non-overlap conditions is true.
                // They DON'T overlap if one is entirely left/right/above/below the other.
                bool noOverlap = a.X >= b.X + b.Width
                              || b.X >= a.X + a.Width
                              || a.Y >= b.Y + b.Height
                              || b.Y >= a.Y + a.Height;

                if (!noOverlap)
                {
                    return $"Monitors overlap: {a.DeviceName} and {b.DeviceName}. " +
                           "Please arrange them so they don't overlap.";
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Checks that all monitors form a connected group — every monitor must
    /// touch or share an edge with at least one other monitor.
    /// Uses flood-fill: start from the first monitor, find all reachable
    /// monitors via edge adjacency, verify all are reached.
    /// </summary>
    private static string? CheckConnectivity(List<MonitorRect> monitors)
    {
        // Two monitors are adjacent if they share an edge segment
        // (i.e. they touch along a horizontal or vertical edge, not just a corner).
        bool AreAdjacent(MonitorRect a, MonitorRect b)
        {
            // Touching on a vertical edge (left/right):
            // One's right edge == other's left edge, and they overlap vertically.
            if (a.X + a.Width == b.X || b.X + b.Width == a.X)
            {
                int overlapStart = Math.Max(a.Y, b.Y);
                int overlapEnd = Math.Min(a.Y + a.Height, b.Y + b.Height);
                if (overlapEnd > overlapStart)
                {
                    return true;
                }
            }

            // Touching on a horizontal edge (top/bottom):
            // One's bottom edge == other's top edge, and they overlap horizontally.
            if (a.Y + a.Height == b.Y || b.Y + b.Height == a.Y)
            {
                int overlapStart = Math.Max(a.X, b.X);
                int overlapEnd = Math.Min(a.X + a.Width, b.X + b.Width);
                if (overlapEnd > overlapStart)
                {
                    return true;
                }
            }

            return false;
        }

        // Flood fill from monitor 0.
        var visited = new HashSet<int> { 0 };
        var queue = new Queue<int>();
        queue.Enqueue(0);

        while (queue.Count > 0)
        {
            int current = queue.Dequeue();

            for (int i = 0; i < monitors.Count; i++)
            {
                if (!visited.Contains(i) && AreAdjacent(monitors[current], monitors[i]))
                {
                    visited.Add(i);
                    queue.Enqueue(i);
                }
            }
        }

        if (visited.Count < monitors.Count)
        {
            var isolated = Enumerable.Range(0, monitors.Count)
                .Where(i => !visited.Contains(i))
                .Select(i => monitors[i].DeviceName);

            return $"Disconnected monitors: {string.Join(", ", isolated)}. " +
                   "All monitors must touch at least one other monitor.";
        }

        return null;
    }
}
