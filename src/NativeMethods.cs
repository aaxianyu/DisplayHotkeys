using System;
using System.Runtime.InteropServices;

namespace DisplayHotkeys
{
    internal static class NativeMethods
    {
        public const string HiddenWindowTitle = "DisplayHotkeys.HiddenWindow.v1";
        public const string ShowMenuEventName = @"Local\DisplayHotkeys.ShowMenu";
        public const int WmHotkey = 0x0312;
        public const int WmDisplayChange = 0x007E;

        private const uint WmSysCommand = 0x0112;
        private const uint ScMonitorPower = 0xF170;
        private const int MonitorOff = 2;
        private const uint SmtoAbortIfHung = 0x0002;
        private static readonly IntPtr HwndBroadcast = new IntPtr(0xFFFF);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint virtualKey);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern uint RegisterWindowMessage(string message);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int virtualKey);

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO lastInputInfo);

        public static bool IsKeyDown(int virtualKey)
        {
            return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
        }

        public static bool IsWinKeyDown()
        {
            return IsKeyDown(0x5B) || IsKeyDown(0x5C);
        }

        public static TimeSpan GetIdleTime()
        {
            LASTINPUTINFO info = new LASTINPUTINFO();
            info.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
            if (!GetLastInputInfo(ref info))
            {
                return TimeSpan.Zero;
            }

            uint idleMilliseconds = (uint)Environment.TickCount - info.dwTime;
            return TimeSpan.FromMilliseconds(idleMilliseconds);
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint message,
            UIntPtr wParam,
            IntPtr lParam,
            uint flags,
            uint timeout,
            out UIntPtr result);

        [DllImport("powrprof.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetSuspendState(
            [MarshalAs(UnmanagedType.Bool)] bool hibernate,
            [MarshalAs(UnmanagedType.Bool)] bool forceCritical,
            [MarshalAs(UnmanagedType.Bool)] bool disableWakeEvent);

        public static bool Suspend(bool hibernate, out int error)
        {
            bool suspended = SetSuspendState(hibernate, true, false);
            error = suspended ? 0 : Marshal.GetLastWin32Error();
            return suspended;
        }

        public static bool TurnOffMonitors()
        {
            UIntPtr result;
            IntPtr sent = SendMessageTimeout(
                HwndBroadcast,
                WmSysCommand,
                new UIntPtr(ScMonitorPower),
                new IntPtr(MonitorOff),
                SmtoAbortIfHung,
                1000,
                out result);

            return sent != IntPtr.Zero;
        }
    }
}
