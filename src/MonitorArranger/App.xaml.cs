// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using MonitorArranger.Helpers;
using MonitorArranger.Models;
using MonitorArranger.ViewModels;
using MonitorArranger.Views;

namespace MonitorArranger;

/// <summary>
/// Interaction logic for App.xaml.
/// Manages the application lifecycle, global hotkey, and multi-monitor window management.
/// </summary>
public partial class App : Application, IDisposable
{
    private HotkeyManager? _hotkeyManager;
    private Window? _hiddenWindow;
    private static readonly List<MonitorArrangerWindow> _activeWindows = new();
    private static MonitorArrangerViewModel? _primaryViewModel;
    private bool _isShowingPopup;

    /// <summary>
    /// Notifies all active windows to refresh their monitor box rendering.
    /// All windows share the same ViewModel, so just re-render visuals.
    /// </summary>
    public static void NotifyAllWindowsRefresh()
    {
        foreach (var window in _activeWindows)
        {
            window.RenderMonitorBoxes();
        }
    }

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        // Create a hidden window for hotkey registration
        _hiddenWindow = new Window
        {
            Width = 0,
            Height = 0,
            WindowStyle = WindowStyle.None,
            ShowInTaskbar = false,
            ShowActivated = false,
            Visibility = Visibility.Hidden,
        };

        _hiddenWindow.Show();
        _hiddenWindow.Hide();

        var hwnd = new WindowInteropHelper(_hiddenWindow).Handle;

        _hotkeyManager = new HotkeyManager();
        _hotkeyManager.HotkeyPressed += OnHotkeyPressed;

        if (!_hotkeyManager.Register(hwnd))
        {
            MessageBox.Show(
                "Failed to register hotkey Win+Alt+P.\n" +
                "Another application may already be using this hotkey.",
                "Monitor Arranger",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void OnHotkeyPressed(object? sender, EventArgs e)
    {
        if (_isShowingPopup)
        {
            CloseAllPopups();
        }
        else
        {
            ShowPopupOnAllMonitors();
        }
    }

    /// <summary>
    /// Shows a Monitor Arranger popup window on every connected monitor.
    /// All windows share the same ViewModel so drag/orientation changes
    /// are reflected everywhere.
    /// </summary>
    private void ShowPopupOnAllMonitors()
    {
        _isShowingPopup = true;
        var monitors = MonitorHelper.GetMonitors();
        int currentMonitor = MonitorHelper.GetCurrentMonitorNumber(monitors);

        // Single shared ViewModel — all windows read from the same MonitorBoxes
        _primaryViewModel = new MonitorArrangerViewModel();
        _primaryViewModel.LoadMonitors(currentMonitor);

        foreach (var monitor in monitors)
        {
            var window = new MonitorArrangerWindow(_primaryViewModel, monitor.MonitorNumber)
            {
                Tag = _primaryViewModel,
            };

            _primaryViewModel.CloseRequested += (_, _) => CloseAllPopups();

            // Position window centered on its target monitor
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            double windowWidth = 720;
            double windowHeight = 520;

            window.Left = monitor.X + ((monitor.Width - windowWidth) / 2);
            window.Top = monitor.Y + ((monitor.Height - windowHeight) / 2);

            _activeWindows.Add(window);
            window.Show();
        }

        // Bring the window on current monitor to front
        _activeWindows.LastOrDefault()?.Activate();
        var currentWindow = _activeWindows.FirstOrDefault(w =>
        {
            // Find by position overlap with the current monitor
            var mon = monitors.FirstOrDefault(m => m.MonitorNumber == currentMonitor);
            return mon != null && w.Left >= mon.X && w.Left < mon.X + mon.Width;
        });

        currentWindow?.Activate();
    }

    /// <summary>
    /// Closes all popup windows.
    /// </summary>
    private void CloseAllPopups()
    {
        foreach (var window in _activeWindows.ToList())
        {
            window.Close();
        }

        _activeWindows.Clear();
        _primaryViewModel = null;
        _isShowingPopup = false;
    }

    private void Application_Exit(object sender, ExitEventArgs e)
    {
        Dispose();
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);

        CloseAllPopups();

        if (_hotkeyManager != null && _hiddenWindow != null)
        {
            var hwnd = new WindowInteropHelper(_hiddenWindow).Handle;
            _hotkeyManager.Unregister(hwnd);
            _hotkeyManager.Dispose();
            _hotkeyManager = null;
        }

        _hiddenWindow?.Close();
    }
}
