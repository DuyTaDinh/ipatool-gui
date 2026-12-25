using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Forms = System.Windows.Forms;

namespace IpaToolGui.Services
{
    /// <summary>A Windows notification plus a flashing taskbar button, for work that ends while the user is in another window.</summary>
    public sealed class Notifier : IDisposable
    {
        private readonly Window _window;
        private Forms.NotifyIcon _icon;

        public Notifier(Window window) => _window = window;

        /// <summary>Tests run the window without popping up notifications on the developer's desktop.</summary>
        internal static bool Muted { get; set; }

        public void Show(string text)
        {
            if (_window.IsActive || Muted) return;

            if (_icon == null)
            {
                _icon = new Forms.NotifyIcon { Icon = AppIcon(), Text = "IPA Tool GUI" };
                _icon.BalloonTipClicked += (s, e) => { Activate(); _icon.Visible = false; };
                _icon.BalloonTipClosed += (s, e) => _icon.Visible = false;
                _icon.Click += (s, e) => Activate();
            }
            _icon.Visible = true;
            _icon.ShowBalloonTip(6000, "IPA Tool GUI", text, Forms.ToolTipIcon.None);

            var info = new FlashInfo { Size = (uint)Marshal.SizeOf(typeof(FlashInfo)), Window = new WindowInteropHelper(_window).Handle, Flags = 2 | 12, Count = 3 };
            FlashWindowEx(ref info); // 2 = taskbar button, 12 = until the window comes to the front
        }

        private static Icon AppIcon()
        {
            try { return Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); }
            catch (ArgumentException) { return SystemIcons.Application; } // the exe runs from a network path
        }

        private void Activate()
        {
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        public void Dispose() => _icon?.Dispose();

        [StructLayout(LayoutKind.Sequential)]
        private struct FlashInfo
        {
            public uint Size;
            public IntPtr Window;
            public uint Flags;
            public uint Count;
            public uint Timeout;
        }

        [DllImport("user32.dll")]
        private static extern bool FlashWindowEx(ref FlashInfo info);
    }
}
