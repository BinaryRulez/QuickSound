using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace QuickSound.Tray
{
    /// <summary>
    /// The mouse wheel over the icon. Windows does not tell a program about it, so the mouse is watched,
    /// but only while the pointer is on the icon.
    /// </summary>
    internal sealed class WheelWatcher : IDisposable
    {
        private readonly NotifyIcon _tray;
        private readonly Action<int> _turned;
        private readonly HookProc _proc; // kept here: Windows holds a pointer to it
        private IntPtr _hook;
        private Rectangle _icon;
        private int _rest;

        /// <param name="turned">Called with the number of notches, positive away from the user.</param>
        public WheelWatcher(NotifyIcon tray, Action<int> turned)
        {
            _tray = tray;
            _turned = turned;
            _proc = OnMouse;
            _tray.MouseMove += (s, e) => Start();
        }

        /// <summary>To be called regularly: stops when the pointer has left.</summary>
        public void Tick()
        {
            if (_hook != IntPtr.Zero && !_icon.Contains(Cursor.Position)) Stop();
        }

        internal void Start()
        {
            _icon = FindIcon() ?? Rectangle.Inflate(new Rectangle(Cursor.Position, Size.Empty), 12, 12);
            if (_hook != IntPtr.Zero) return;
            const int LowLevelMouse = 14;
            _rest = 0;
            _hook = SetWindowsHookEx(LowLevelMouse, _proc, GetModuleHandle(null), 0);
        }

        private void Stop()
        {
            if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        public void Dispose() => Stop();

        private IntPtr OnMouse(int code, IntPtr message, IntPtr data)
        {
            const int Wheel = 0x020A;
            if (code == 0 && (int)message == Wheel && _icon.Contains(Cursor.Position))
            {
                _rest += Marshal.ReadInt32(data, 8) >> 16; // MSLLHOOKSTRUCT.mouseData, high word
                int notches = Notches(ref _rest);
                if (notches != 0) _turned(notches);
                return (IntPtr)1; // for the icon only, not for the window behind
            }
            return CallNextHookEx(_hook, code, message, data);
        }

        /// <summary>Touchpads send small fractions of a notch.</summary>
        internal static int Notches(ref int rest)
        {
            int notches = rest / 120;
            rest -= notches * 120;
            return notches;
        }

        internal Rectangle? FindIcon()
        {
            const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            if (!(typeof(NotifyIcon).GetField("window", Hidden)?.GetValue(_tray) is NativeWindow window) ||
                !(typeof(NotifyIcon).GetField("id", Hidden)?.GetValue(_tray) is int id)) return null;
            var icon = new NotifyIconIdentifier { Size = Marshal.SizeOf(typeof(NotifyIconIdentifier)), Window = window.Handle, Id = id };
            return Shell_NotifyIconGetRect(ref icon, out var r) == 0 ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : (Rectangle?)null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NotifyIconIdentifier
        {
            public int Size;
            public IntPtr Window;
            public int Id;
            public Guid Guid;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        private delegate IntPtr HookProc(int code, IntPtr message, IntPtr data);

        [DllImport("shell32.dll")] private static extern int Shell_NotifyIconGetRect(ref NotifyIconIdentifier icon, out Rect area);
        [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookEx(int type, HookProc proc, IntPtr module, int thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr message, IntPtr data);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string name);
    }
}
