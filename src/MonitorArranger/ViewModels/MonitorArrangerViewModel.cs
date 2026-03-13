// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MonitorArranger.Helpers;
using MonitorArranger.Models;
using MonitorArranger.Services;

namespace MonitorArranger.ViewModels;

/// <summary>
/// Represents a single monitor box in the arrangement canvas.
/// </summary>
public partial class MonitorBoxViewModel : ObservableObject
{
    [ObservableProperty]
    private int monitorNumber;

    [ObservableProperty]
    private string deviceName = string.Empty;

    [ObservableProperty]
    private string friendlyName = string.Empty;

    [ObservableProperty]
    private double canvasLeft;

    [ObservableProperty]
    private double canvasTop;

    [ObservableProperty]
    private double boxWidth;

    [ObservableProperty]
    private double boxHeight;

    [ObservableProperty]
    private bool isCurrentMonitor;

    [ObservableProperty]
    private DisplayOrientation orientation;

    // Authoritative screen coordinates (source of truth).
    // Updated directly when user drags; canvas positions are derived from these.
    public int OriginalX { get; set; }

    public int OriginalY { get; set; }

    public int OriginalWidth { get; set; }

    public int OriginalHeight { get; set; }
}

/// <summary>
/// ViewModel for the Monitor Arranger popup window.
/// Manages monitor boxes, drag operations, and applying changes.
/// </summary>
public partial class MonitorArrangerViewModel : ObservableObject
{
    private const double CanvasWidth = 600;
    private const double CanvasHeight = 350;
    private const double Padding = 40;

    private double _scale;
    private double _offsetX;
    private double _offsetY;

    /// <summary>
    /// Gets the collection of monitor boxes to display on the canvas.
    /// </summary>
    public ObservableCollection<MonitorBoxViewModel> MonitorBoxes { get; } = new();

    /// <summary>
    /// Gets or sets the monitor number of the monitor this window is displayed on.
    /// </summary>
    public int HostMonitorNumber { get; set; }

    [ObservableProperty]
    private string statusText = string.Empty;

    /// <summary>
    /// Raised when the arrangement has changed and other windows should refresh.
    /// </summary>
    public static event EventHandler? ArrangementChanged;

    /// <summary>
    /// Raised when the popup should close.
    /// </summary>
    public event EventHandler? CloseRequested;

    /// <summary>
    /// Available orientation options for the dropdown.
    /// </summary>
    public static IReadOnlyList<DisplayOrientation> OrientationOptions { get; } = new[]
    {
        DisplayOrientation.Landscape,
        DisplayOrientation.Portrait,
        DisplayOrientation.LandscapeFlipped,
        DisplayOrientation.PortraitFlipped,
    };

    /// <summary>
    /// Loads monitor data and populates the canvas boxes.
    /// </summary>
    public void LoadMonitors(int currentMonitorNumber)
    {
        HostMonitorNumber = currentMonitorNumber;
        var monitors = MonitorHelper.GetMonitors();
        PopulateBoxes(monitors, currentMonitorNumber);
        StatusText = $"{monitors.Count} monitor(s) detected";
    }

    /// <summary>
    /// Refreshes the layout without reloading monitor data from OS.
    /// Called when another window signals an arrangement change.
    /// </summary>
    public void RefreshFromBoxes(IEnumerable<MonitorBoxViewModel> sharedBoxes, int currentMonitorNumber)
    {
        MonitorBoxes.Clear();
        foreach (var box in sharedBoxes)
        {
            MonitorBoxes.Add(new MonitorBoxViewModel
            {
                MonitorNumber = box.MonitorNumber,
                DeviceName = box.DeviceName,
                FriendlyName = box.FriendlyName,
                CanvasLeft = box.CanvasLeft,
                CanvasTop = box.CanvasTop,
                BoxWidth = box.BoxWidth,
                BoxHeight = box.BoxHeight,
                IsCurrentMonitor = box.MonitorNumber == currentMonitorNumber,
                Orientation = box.Orientation,
                OriginalX = box.OriginalX,
                OriginalY = box.OriginalY,
                OriginalWidth = box.OriginalWidth,
                OriginalHeight = box.OriginalHeight,
            });
        }
    }

    private void PopulateBoxes(List<MonitorInfo> monitors, int currentMonitorNumber)
    {
        MonitorBoxes.Clear();

        if (monitors.Count == 0)
        {
            return;
        }

        foreach (var monitor in monitors)
        {
            MonitorBoxes.Add(new MonitorBoxViewModel
            {
                MonitorNumber = monitor.MonitorNumber,
                DeviceName = monitor.DeviceName,
                FriendlyName = monitor.FriendlyName,
                IsCurrentMonitor = monitor.MonitorNumber == currentMonitorNumber,
                Orientation = monitor.Orientation,
                OriginalX = monitor.X,
                OriginalY = monitor.Y,
                OriginalWidth = monitor.Width,
                OriginalHeight = monitor.Height,
            });
        }

        RefitCanvas();
    }

    /// <summary>
    /// Called when a monitor box has been dragged to a new position.
    /// Converts canvas delta to screen delta, updates OriginalX/Y,
    /// runs snap correction on screen coordinates, then refits canvas.
    /// </summary>
    /// <param name="movedBox">The box that was dragged.</param>
    /// <param name="preDragCanvasLeft">Canvas left before the drag started.</param>
    /// <param name="preDragCanvasTop">Canvas top before the drag started.</param>
    public void OnBoxMoved(MonitorBoxViewModel movedBox, double preDragCanvasLeft, double preDragCanvasTop)
    {
        if (_scale <= 0)
        {
            return;
        }

        // Convert canvas drag delta to screen pixel delta.
        double canvasDeltaX = movedBox.CanvasLeft - preDragCanvasLeft;
        double canvasDeltaY = movedBox.CanvasTop - preDragCanvasTop;

        movedBox.OriginalX += (int)Math.Round(canvasDeltaX / _scale);
        movedBox.OriginalY += (int)Math.Round(canvasDeltaY / _scale);

        // Run snap correction in screen coordinates.
        var rects = MonitorBoxes.Select((b, i) => new SnapCorrector.MonitorRect
        {
            Index = i,
            X = b.OriginalX,
            Y = b.OriginalY,
            Width = b.OriginalWidth,
            Height = b.OriginalHeight,
        }).ToList();

        int movedIndex = MonitorBoxes.IndexOf(movedBox);
        if (movedIndex >= 0)
        {
            SnapCorrector.CorrectPosition(movedIndex, rects);

            // Apply corrected screen positions back.
            for (int i = 0; i < rects.Count; i++)
            {
                MonitorBoxes[i].OriginalX = (int)Math.Round(rects[i].X);
                MonitorBoxes[i].OriginalY = (int)Math.Round(rects[i].Y);
            }
        }

        // Refit canvas from screen coordinates — everything stays centered and visible.
        RefitCanvas();
        NotifyArrangementChanged();
    }

    /// <summary>
    /// Recomputes canvas layout from current screen coordinates.
    /// Calculates scale and offset to center all monitors within the
    /// canvas with padding, then updates CanvasLeft/Top and BoxWidth/BoxHeight.
    /// </summary>
    private void RefitCanvas()
    {
        if (MonitorBoxes.Count == 0)
        {
            return;
        }

        int minX = MonitorBoxes.Min(b => b.OriginalX);
        int minY = MonitorBoxes.Min(b => b.OriginalY);
        int maxX = MonitorBoxes.Max(b => b.OriginalX + b.OriginalWidth);
        int maxY = MonitorBoxes.Max(b => b.OriginalY + b.OriginalHeight);

        int totalWidth = maxX - minX;
        int totalHeight = maxY - minY;

        if (totalWidth <= 0 || totalHeight <= 0)
        {
            return;
        }

        double availableWidth = CanvasWidth - (2 * Padding);
        double availableHeight = CanvasHeight - (2 * Padding);

        double scaleX = availableWidth / totalWidth;
        double scaleY = availableHeight / totalHeight;
        _scale = Math.Min(scaleX, scaleY);

        double scaledWidth = totalWidth * _scale;
        double scaledHeight = totalHeight * _scale;
        _offsetX = (CanvasWidth - scaledWidth) / 2;
        _offsetY = (CanvasHeight - scaledHeight) / 2;

        foreach (var box in MonitorBoxes)
        {
            box.CanvasLeft = ((box.OriginalX - minX) * _scale) + _offsetX;
            box.CanvasTop = ((box.OriginalY - minY) * _scale) + _offsetY;
            box.BoxWidth = Math.Max(box.OriginalWidth * _scale, 60);
            box.BoxHeight = Math.Max(box.OriginalHeight * _scale, 40);
        }
    }

    /// <summary>
    /// Notifies all other windows that the arrangement has changed.
    /// </summary>
    private static void NotifyArrangementChanged()
    {
        ArrangementChanged?.Invoke(null, EventArgs.Empty);
    }

    /// <summary>
    /// Applies the current arrangement (positions only) to the OS display settings.
    /// Delegates to <see cref="MonitorPositionService"/>.
    /// Orientation is managed independently by <see cref="MonitorOrientationService"/>.
    /// </summary>
    [RelayCommand]
    private void Apply()
    {
        // OriginalX/Y are the authoritative screen positions — no recalculation needed.
        var rects = MonitorBoxes.Select(b => new LayoutValidator.MonitorRect(
            b.DeviceName, b.OriginalX, b.OriginalY, b.OriginalWidth, b.OriginalHeight)).ToList();

        string? validationError = LayoutValidator.Validate(rects);
        if (validationError != null)
        {
            StatusText = validationError;
            return;
        }

        var changes = MonitorBoxes.Select(b => (
            b.DeviceName,
            b.OriginalX,
            b.OriginalY)).ToList();

        string? error = MonitorPositionService.ApplyPositionChanges(changes);

        if (error == null)
        {
            StatusText = "Display arrangement applied successfully!";
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            StatusText = $"Failed: {error}";
        }
    }

    /// <summary>
    /// Opens the Windows Display Settings.
    /// </summary>
    [RelayCommand]
    private void OpenDisplaySettings()
    {
        MonitorHelper.OpenDisplaySettings();
    }

    /// <summary>
    /// Cancels and closes the popup.
    /// </summary>
    [RelayCommand]
    private void Cancel()
    {
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Called when the orientation of a monitor box is changed via dropdown.
    /// Delegates to <see cref="MonitorOrientationService"/> for immediate application.
    /// </summary>
    /// <returns>Error message or null on success.</returns>
    public string? OnOrientationChanged(MonitorBoxViewModel box, DisplayOrientation newOrientation)
    {
        string? error = MonitorOrientationService.ApplyOrientationChange(box.DeviceName, newOrientation);

        if (error == null)
        {
            box.Orientation = newOrientation;
            StatusText = $"Monitor {box.MonitorNumber} orientation changed.";
        }
        else
        {
            StatusText = $"Orientation failed: {error}";
        }

        return error;
    }
}
