// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;

namespace MonitorArranger.Services;

/// <summary>
/// Corrects monitor positions after a drag to resolve overlaps and
/// disconnections while preserving the user's intended direction of movement.
/// </summary>
public static class SnapCorrector
{
    /// <summary>
    /// Represents a monitor rectangle with a mutable position.
    /// </summary>
    public class MonitorRect
    {
        public int Index { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
    }

    /// <summary>
    /// Corrects the position of the moved monitor so it doesn't overlap
    /// any other monitor AND stays connected to the group.
    /// Call this after a drag completes.
    /// </summary>
    public static void CorrectPosition(int movedIndex, List<MonitorRect> monitors)
    {
        if (monitors.Count <= 1)
        {
            return;
        }

        CorrectOverlaps(movedIndex, monitors);
        CorrectDisconnection(movedIndex, monitors);
    }

    /// <summary>
    /// Resolves overlaps by snapping the moved monitor to the nearest
    /// non-overlapping edge with minimum displacement.
    /// </summary>
    private static void CorrectOverlaps(int movedIndex, List<MonitorRect> monitors)
    {
        var moved = monitors[movedIndex];

        var corrections = new List<(double dx, double dy, double distance)>();

        for (int i = 0; i < monitors.Count; i++)
        {
            if (i == movedIndex)
            {
                continue;
            }

            var other = monitors[i];

            if (!Overlaps(moved, other))
            {
                continue;
            }

            double snapLeftDx = (other.X - moved.Width) - moved.X;
            double snapRightDx = (other.X + other.Width) - moved.X;
            double snapUpDy = (other.Y - moved.Height) - moved.Y;
            double snapDownDy = (other.Y + other.Height) - moved.Y;

            corrections.Add((snapLeftDx, 0, Math.Abs(snapLeftDx)));
            corrections.Add((snapRightDx, 0, Math.Abs(snapRightDx)));
            corrections.Add((0, snapUpDy, Math.Abs(snapUpDy)));
            corrections.Add((0, snapDownDy, Math.Abs(snapDownDy)));
        }

        if (corrections.Count == 0)
        {
            return;
        }

        // Pick the smallest correction that resolves ALL overlaps.
        var validCorrections = new List<(double dx, double dy, double distance)>();

        foreach (var (dx, dy, distance) in corrections)
        {
            double testX = moved.X + dx;
            double testY = moved.Y + dy;

            bool stillOverlaps = false;
            for (int i = 0; i < monitors.Count; i++)
            {
                if (i == movedIndex)
                {
                    continue;
                }

                if (RectsOverlap(testX, testY, moved.Width, moved.Height,
                                 monitors[i].X, monitors[i].Y, monitors[i].Width, monitors[i].Height))
                {
                    stillOverlaps = true;
                    break;
                }
            }

            if (!stillOverlaps)
            {
                validCorrections.Add((dx, dy, distance));
            }
        }

        if (validCorrections.Count > 0)
        {
            var best = validCorrections.OrderBy(c => c.distance).First();
            moved.X += best.dx;
            moved.Y += best.dy;
        }
        else
        {
            // Fallback: resolve iteratively.
            for (int i = 0; i < monitors.Count; i++)
            {
                if (i == movedIndex || !Overlaps(moved, monitors[i]))
                {
                    continue;
                }

                var other = monitors[i];
                double snapLeftDx = Math.Abs((other.X - moved.Width) - moved.X);
                double snapRightDx = Math.Abs((other.X + other.Width) - moved.X);
                double snapUpDy = Math.Abs((other.Y - moved.Height) - moved.Y);
                double snapDownDy = Math.Abs((other.Y + other.Height) - moved.Y);

                double min = Math.Min(Math.Min(snapLeftDx, snapRightDx),
                                      Math.Min(snapUpDy, snapDownDy));

                if (min == snapLeftDx)
                {
                    moved.X = other.X - moved.Width;
                }
                else if (min == snapRightDx)
                {
                    moved.X = other.X + other.Width;
                }
                else if (min == snapUpDy)
                {
                    moved.Y = other.Y - moved.Height;
                }
                else
                {
                    moved.Y = other.Y + other.Height;
                }
            }
        }
    }

    /// <summary>
    /// If any monitors are disconnected from the group containing the moved
    /// monitor, snaps them to the nearest edge of the connected group.
    /// Iterates until all monitors are connected (handles cascading isolation).
    /// </summary>
    private static void CorrectDisconnection(int movedIndex, List<MonitorRect> monitors)
    {
        if (monitors.Count <= 1)
        {
            return;
        }

        // Iteratively snap isolated monitors until the entire layout is connected.
        for (int iteration = 0; iteration < monitors.Count; iteration++)
        {
            // BFS from the moved monitor to find the main connected component.
            var mainGroup = new HashSet<int> { movedIndex };
            var queue = new Queue<int>();
            queue.Enqueue(movedIndex);

            while (queue.Count > 0)
            {
                int current = queue.Dequeue();
                for (int i = 0; i < monitors.Count; i++)
                {
                    if (!mainGroup.Contains(i) && AreAdjacent(monitors[current], monitors[i]))
                    {
                        mainGroup.Add(i);
                        queue.Enqueue(i);
                    }
                }
            }

            if (mainGroup.Count == monitors.Count)
            {
                return; // All connected.
            }

            // Find the isolated monitor nearest to the main group and snap it.
            double bestDist = double.MaxValue;
            int bestIdx = -1;
            double bestX = 0;
            double bestY = 0;

            for (int i = 0; i < monitors.Count; i++)
            {
                if (mainGroup.Contains(i))
                {
                    continue;
                }

                var isolated = monitors[i];

                // Try snapping to each monitor in the main group.
                foreach (int g in mainGroup)
                {
                    var target = monitors[g];

                    var candidates = new (double x, double y)[]
                    {
                        (target.X + target.Width,
                         ClampToEdge(isolated.Y, isolated.Height, target.Y, target.Height)),
                        (target.X - isolated.Width,
                         ClampToEdge(isolated.Y, isolated.Height, target.Y, target.Height)),
                        (ClampToEdge(isolated.X, isolated.Width, target.X, target.Width),
                         target.Y + target.Height),
                        (ClampToEdge(isolated.X, isolated.Width, target.X, target.Width),
                         target.Y - isolated.Height),
                    };

                    foreach (var (cx, cy) in candidates)
                    {
                        bool overlapsAny = false;
                        for (int j = 0; j < monitors.Count; j++)
                        {
                            if (j == i)
                            {
                                continue;
                            }

                            if (RectsOverlap(cx, cy, isolated.Width, isolated.Height,
                                             monitors[j].X, monitors[j].Y, monitors[j].Width, monitors[j].Height))
                            {
                                overlapsAny = true;
                                break;
                            }
                        }

                        if (!overlapsAny)
                        {
                            double dist = Math.Sqrt(
                                Math.Pow(cx - isolated.X, 2) + Math.Pow(cy - isolated.Y, 2));
                            if (dist < bestDist)
                            {
                                bestDist = dist;
                                bestIdx = i;
                                bestX = cx;
                                bestY = cy;
                            }
                        }
                    }
                }
            }

            if (bestIdx >= 0)
            {
                monitors[bestIdx].X = bestX;
                monitors[bestIdx].Y = bestY;
            }
            else
            {
                break; // Cannot resolve — stop.
            }
        }
    }

    /// <summary>
    /// Clamps the moved monitor's position along one axis so that it overlaps
    /// the other monitor's edge by at least 1 pixel (ensuring adjacency),
    /// while staying as close to the current position as possible.
    /// </summary>
    private static double ClampToEdge(double movedPos, double movedSize,
                                       double otherPos, double otherSize)
    {
        // The moved monitor must overlap the other along this axis.
        // Valid range: movedPos in [otherPos - movedSize + 1, otherPos + otherSize - 1]
        double minPos = otherPos - movedSize + 1;
        double maxPos = otherPos + otherSize - 1;

        return Math.Max(minPos, Math.Min(movedPos, maxPos));
    }

    /// <summary>
    /// Two monitors are adjacent if they share an edge segment
    /// (touching along a horizontal or vertical line with overlapping extent).
    /// </summary>
    private static bool AreAdjacent(MonitorRect a, MonitorRect b)
    {
        // Vertical edge (left/right touching).
        if (Math.Abs((a.X + a.Width) - b.X) < 1 || Math.Abs((b.X + b.Width) - a.X) < 1)
        {
            double overlapStart = Math.Max(a.Y, b.Y);
            double overlapEnd = Math.Min(a.Y + a.Height, b.Y + b.Height);
            if (overlapEnd > overlapStart)
            {
                return true;
            }
        }

        // Horizontal edge (top/bottom touching).
        if (Math.Abs((a.Y + a.Height) - b.Y) < 1 || Math.Abs((b.Y + b.Height) - a.Y) < 1)
        {
            double overlapStart = Math.Max(a.X, b.X);
            double overlapEnd = Math.Min(a.X + a.Width, b.X + b.Width);
            if (overlapEnd > overlapStart)
            {
                return true;
            }
        }

        return false;
    }

    private static bool Overlaps(MonitorRect a, MonitorRect b)
    {
        return RectsOverlap(a.X, a.Y, a.Width, a.Height, b.X, b.Y, b.Width, b.Height);
    }

    private static bool RectsOverlap(double ax, double ay, double aw, double ah,
                                      double bx, double by, double bw, double bh)
    {
        return ax < bx + bw && ax + aw > bx &&
               ay < by + bh && ay + ah > by;
    }
}
