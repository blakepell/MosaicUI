/*
 * Mosaic UI for WPF
 *
 * @project lead      : Blake Pell
 * @website           : https://www.blakepell.com
 * @website           : https://www.apexgate.net
 * @copyright         : Copyright (c), 2023-2026 All rights reserved.
 * @license           : MIT - https://opensource.org/license/mit/
 */

using System.Windows.Interop;
using Mosaic.UI.Wpf.Common;

namespace Mosaic.UI.Wpf.Controls
{
    /// <summary>
    /// The topmost desktop window that hosts <see cref="ToastQuadrant.SystemTray"/> toasts above the
    /// system tray of the primary monitor.  It is shared by every <see cref="ToastManager"/> on the
    /// UI thread so their toasts stack instead of overlapping, and only exists while a toast is open.
    /// <para>
    /// This is a raw <see cref="HwndSource"/> rather than a <see cref="Window"/> so that it never
    /// appears in <see cref="Application.Windows"/>, where it could become the main window or keep
    /// the application from shutting down.  It has no owner, so toasts stay visible when the
    /// application is minimized.  Fully transparent areas pass mouse input to whatever is beneath.
    /// </para>
    /// </summary>
    internal sealed class ToastTrayHost
    {
        /// <summary>
        /// The width of the window: the maximum toast width plus the margin on both sides.
        /// </summary>
        private const double HostWidth = 412;

        private const int WS_POPUP = unchecked((int)0x80000000);
        private const int WS_EX_TOPMOST = 0x00000008;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint MONITOR_DEFAULTTOPRIMARY = 1;
        private const int WM_SETTINGCHANGE = 0x001A;
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int WM_DISPLAYCHANGE = 0x007E;
        private const int WM_DPICHANGED = 0x02E0;
        private const int MA_NOACTIVATE = 3;
        private static readonly IntPtr HWND_TOPMOST = new(-1);

        [ThreadStatic]
        private static ToastTrayHost? _current;

        private readonly HwndSource _source;
        private readonly StackPanel _panel;

        private ToastTrayHost()
        {
            _panel = new StackPanel
            {
                Margin = new Thickness(16),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Bottom
            };

            var workArea = GetPrimaryWorkArea();

            // Created on the primary monitor so the window starts out with that monitor's DPI.
            _source = new HwndSource(new HwndSourceParameters("MosaicToastTrayHost")
            {
                WindowStyle = WS_POPUP,
                ExtendedWindowStyle = WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
                UsesPerPixelTransparency = true,
                PositionX = workArea.Left,
                PositionY = workArea.Top,
                Width = 1,
                Height = 1
            })
            {
                SizeToContent = SizeToContent.Manual,
                RootVisual = new Grid { Children = { _panel } }
            };

            _source.AddHook(this.WndProc);
        }

        /// <summary>
        /// Adds a toast to the bottom of the stack, creating the window if it is not open.
        /// </summary>
        /// <param name="toast">The toast to display.</param>
        public static void Add(ToastMessage toast)
        {
            if (_current == null || _current._source.IsDisposed)
            {
                _current = new ToastTrayHost();
            }

            // Focusing a button would take keyboard focus away from the active window.
            toast.closeButton.Focusable = false;
            toast.actionButton.Focusable = false;

            _current._panel.Children.Add(toast);
            _current.UpdatePosition();
        }

        /// <summary>
        /// Closes the window if it no longer contains any toasts.
        /// </summary>
        public static void CloseIfEmpty()
        {
            if (_current is { _panel.Children.Count: 0 } host)
            {
                _current = null;
                host._source.Dispose();
            }
        }

        /// <summary>
        /// Places the window along the right side of the primary monitor's work area, which excludes
        /// the taskbar, and brings it back to the top of the topmost windows.
        /// </summary>
        private void UpdatePosition()
        {
            if (_source.IsDisposed || _source.CompositionTarget == null)
            {
                return;
            }

            var workArea = GetPrimaryWorkArea();
            int width = (int)Math.Ceiling(HostWidth * _source.CompositionTarget.TransformToDevice.M11);

            SetWindowPos(_source.Handle, HWND_TOPMOST, workArea.Right - width, workArea.Top, width,
                workArea.Bottom - workArea.Top, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        /// <summary>
        /// Keeps the window from activating when clicked and follows taskbar, resolution and DPI changes.
        /// </summary>
        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            switch (msg)
            {
                case WM_MOUSEACTIVATE:
                    handled = true;
                    return new IntPtr(MA_NOACTIVATE);
                case WM_SETTINGCHANGE:
                case WM_DISPLAYCHANGE:
                case WM_DPICHANGED:
                    // Deferred so that WPF has applied any new DPI first.
                    _source.Dispatcher.BeginInvoke(this.UpdatePosition);
                    break;
            }

            return IntPtr.Zero;
        }

        /// <summary>
        /// Gets the work area of the primary monitor in physical pixels.
        /// </summary>
        internal static Win32.RECT GetPrimaryWorkArea()
        {
            // The primary monitor always contains the origin of the virtual screen.
            var monitor = MonitorFromPoint(default, MONITOR_DEFAULTTOPRIMARY);
            var info = new Win32.MONITORINFO { cbSize = Marshal.SizeOf<Win32.MONITORINFO>() };

            if (!Win32.GetMonitorInfo(monitor, ref info))
            {
                throw new InvalidOperationException("The work area of the primary monitor could not be determined.");
            }

            return info.rcWork;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(Win32.POINT pt, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);
    }
}
