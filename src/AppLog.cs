using System;
using System.IO;
using System.Text;

namespace DisplayHotkeys
{
    internal static class AppLog
    {
        private static readonly object Sync = new object();
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "DisplayHotkeys");
        private static readonly string FilePath = Path.Combine(Folder, "app.log");

        public static string DataFolder
        {
            get { return Folder; }
        }

        public static string LogPath
        {
            get { return FilePath; }
        }

        public static void Info(string message)
        {
            Write("INFO", message);
        }

        public static void Error(string message, Exception ex)
        {
            Write("ERROR", ex == null ? message : message + Environment.NewLine + ex);
        }

        private static void Write(string level, string message)
        {
            lock (Sync)
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    RotateIfNeeded();
                    string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") +
                                  " [" + level + "] " + message + Environment.NewLine;
                    File.AppendAllText(FilePath, line, new UTF8Encoding(false));
                }
                catch
                {
                    // 日志失败不能影响主功能。
                }
            }
        }

        private static void RotateIfNeeded()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return;
                }

                FileInfo info = new FileInfo(FilePath);
                if (info.Length < 256 * 1024)
                {
                    return;
                }

                string oldPath = FilePath + ".old";
                if (File.Exists(oldPath))
                {
                    File.Delete(oldPath);
                }

                File.Move(FilePath, oldPath);
            }
            catch
            {
                // 轮转失败时继续尝试写当前日志。
            }
        }
    }
}
