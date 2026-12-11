using System;
using System.Windows.Forms;

namespace DisplayHotkeys
{
    internal sealed class HotkeyEventArgs : EventArgs
    {
        public int Id;

        public HotkeyEventArgs(int id)
        {
            Id = id;
        }
    }

    internal sealed class HotkeyWindow : NativeWindow, IDisposable
    {
        private readonly uint taskbarCreatedMessage;
        private bool disposed;

        public event EventHandler<HotkeyEventArgs> HotkeyPressed;
        public event EventHandler DisplayChanged;
        public event EventHandler TaskbarCreated;

        public HotkeyWindow()
        {
            CreateParams createParams = new CreateParams();
            createParams.Caption = NativeMethods.HiddenWindowTitle;
            createParams.X = 0;
            createParams.Y = 0;
            createParams.Width = 0;
            createParams.Height = 0;
            createParams.Style = 0;
            createParams.ExStyle = 0;
            CreateHandle(createParams);
            taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmHotkey)
            {
                EventHandler<HotkeyEventArgs> handler = HotkeyPressed;
                if (handler != null)
                {
                    handler(this, new HotkeyEventArgs(message.WParam.ToInt32()));
                }

                return;
            }

            if (message.Msg == NativeMethods.WmDisplayChange)
            {
                EventHandler handler = DisplayChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }

            if (taskbarCreatedMessage != 0 && message.Msg == (int)taskbarCreatedMessage)
            {
                EventHandler handler = TaskbarCreated;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }

                return;
            }

            base.WndProc(ref message);
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }
}
