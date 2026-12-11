using System;
using System.Threading;
using System.Windows.Forms;

namespace DisplayHotkeys
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(
                true,
                @"Local\DisplayHotkeys.SingleInstance",
                out createdNew))
            {
                if (!createdNew)
                {
                    if (!NotifyExistingInstance())
                    {
                        MessageBox.Show(
                            "DisplayHotkeys 已在运行，请在系统托盘查看。",
                            "DisplayHotkeys",
                            MessageBoxButtons.OK,
                            MessageBoxIcon.Information);
                    }

                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += OnThreadException;
                AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                try
                {
                    Application.Run(new TrayApp());
                }
                catch (Exception ex)
                {
                    AppLog.Error("Fatal startup error", ex);
                    MessageBox.Show(
                        "DisplayHotkeys 启动失败：\n" + ex.Message +
                        "\n\n日志：" + AppLog.LogPath,
                        "DisplayHotkeys",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }

                GC.KeepAlive(mutex);
            }
        }

        private static bool NotifyExistingInstance()
        {
            for (int attempt = 0; attempt < 10; attempt++)
            {
                try
                {
                    using (EventWaitHandle eventHandle =
                        EventWaitHandle.OpenExisting(NativeMethods.ShowMenuEventName))
                    {
                        eventHandle.Set();
                        return true;
                    }
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                    Thread.Sleep(100);
                }
                catch (UnauthorizedAccessException)
                {
                    Thread.Sleep(100);
                }
            }

            return false;
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            AppLog.Error("UI thread exception", e.Exception);
            MessageBox.Show(
                "程序发生错误：\n" + e.Exception.Message +
                "\n\n详情已写入日志：\n" + AppLog.LogPath,
                "DisplayHotkeys",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Exception exception = e.ExceptionObject as Exception;
            AppLog.Error("Unhandled exception", exception);
        }
    }
}
