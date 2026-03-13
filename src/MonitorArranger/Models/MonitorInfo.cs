// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MonitorArranger.Models;

/// <summary>
/// Represents the orientation of a display.
/// </summary>
public enum DisplayOrientation
{
    Landscape = 0,
    Portrait = 1,
    LandscapeFlipped = 2,
    PortraitFlipped = 3,
}

/// <summary>
/// Represents information about a connected monitor.
/// </summary>
public class MonitorInfo
{
    /// <summary>
    /// Gets or sets the 1-based display number assigned to this monitor.
    /// </summary>
    public int MonitorNumber { get; set; }

    /// <summary>
    /// Gets or sets the device name (e.g., \\.\DISPLAY1).
    /// </summary>
    public string DeviceName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the friendly display name (e.g., "Generic PnP Monitor").
    /// </summary>
    public string FriendlyName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the X position of the monitor in virtual screen coordinates.
    /// </summary>
    public int X { get; set; }

    /// <summary>
    /// Gets or sets the Y position of the monitor in virtual screen coordinates.
    /// </summary>
    public int Y { get; set; }

    /// <summary>
    /// Gets or sets the width in pixels.
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// Gets or sets the height in pixels.
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    /// Gets or sets the display orientation.
    /// </summary>
    public DisplayOrientation Orientation { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this is the primary display.
    /// </summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Gets or sets the native handle to the monitor.
    /// </summary>
    public nint Handle { get; set; }

    /// <summary>
    /// Gets the bounds rectangle in virtual screen coordinates.
    /// </summary>
    public System.Windows.Rect Bounds => new(X, Y, Width, Height);
}
