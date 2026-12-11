using System;
using System.Runtime.InteropServices;

namespace DisplayHotkeys
{
    internal sealed class KeyboardIdleTracker : IDisposable
    {
        private const int WhKeyboardLl = 13;
        private const int WmKeyDown = 0x0100;
        private const int WmKeyUp = 0x0101;
        private const int WmSysKeyDown = 0x0104;
        private const int WmSysKeyUp = 0x0105;

        private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(
            int idHook,
            LowLevelKeyboardProc callback,
            IntPtr moduleHandle,
            uint threadId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnhookWindowsHookEx(IntPtr hookHandle);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(
            IntPtr hookHandle,
            int nCode,
            IntPtr wParam,
            IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr GetModuleHandle(string moduleName);

        private IntPtr hookHandle;
        private LowLevelKeyboardProc hookProc;
        private uint lastKeyboardTick;
        private bool disposed;

        public bool IsInstalled
        {
            get { return hookHandle != IntPtr.Zero; }
        }

        public bool Install()
        {
            if (hookHandle != IntPtr.Zero)
            {
                lastKeyboardTick = (uint)Environment.TickCount;
                return true;
            }

            hookProc = HookCallback;
            hookHandle = SetWindowsHookEx(
                WhKeyboardLl,
                hookProc,
                GetModuleHandle(null),
                0);

            if (hookHandle == IntPtr.Zero)
            {
                hookProc = null;
                return false;
            }

            lastKeyboardTick = (uint)Environment.TickCount;
            return true;
        }

        public void Uninstall()
        {
            if (hookHandle != IntPtr.Zero)
            {
                UnhookWindowsHookEx(hookHandle);
                hookHandle = IntPtr.Zero;
            }

            hookProc = null;
        }

        public TimeSpan GetIdleTime()
        {
            if (hookHandle == IntPtr.Zero)
            {
                return TimeSpan.Zero;
            }

            uint idleMilliseconds = (uint)Environment.TickCount - lastKeyboardTick;
            return TimeSpan.FromMilliseconds(idleMilliseconds);
        }

        private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int message = wParam.ToInt32();
                if (message == WmKeyDown ||
                    message == WmKeyUp ||
                    message == WmSysKeyDown ||
                    message == WmSysKeyUp)
                {
                    lastKeyboardTick = (uint)Environment.TickCount;
                }
            }

            return CallNextHookEx(hookHandle, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            Uninstall();
        }
    }
}
