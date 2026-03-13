// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Windows.Interop;
using static MonitorArranger.Helpers.NativeMethods;

namespace MonitorArranger.Helpers;

/// <summary>
/// Manages global hotkey registration and fires an event when the hotkey is pressed.
/// </summary>
public sealed class HotkeyManager : IDisposable
{
    private const int HOTKEY_ID = 9000;
    private HwndSource? _hwndSource;
    private bool _registered;

    /// <summary>
    /// Fired when the registered hotkey is pressed.
    /// </summary>
    public event EventHandler? HotkeyPressed;

    /// <summary>
    /// Registers the global hotkey Win+Alt+P using the specified window handle.
    /// </summary>
    public bool Register(IntPtr hwnd)
    {
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);

        // Win + Alt + P
        _registered = RegisterHotKey(
            hwnd,
            HOTKEY_ID,
            MOD_WIN | MOD_ALT | MOD_NOREPEAT,
            (uint)System.Windows.Forms.Keys.P);

        return _registered;
    }

    /// <summary>
    /// Unregisters the global hotkey.
    /// </summary>
    public void Unregister(IntPtr hwnd)
    {
        if (_registered)
        {
            UnregisterHotKey(hwnd, HOTKEY_ID);
            _registered = false;
        }

        _hwndSource?.RemoveHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
        {
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
            handled = true;
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_hwndSource != null)
        {
            Unregister(_hwndSource.Handle);
            _hwndSource = null;
        }
    }
}
