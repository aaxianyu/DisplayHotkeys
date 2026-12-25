using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DisplayHotkeys
{
    internal enum TimerActionType
    {
        MonitorOff = 0,
        ExternalOnly = 1
    }

    internal enum SuspendActionType
    {
        Sleep = 0,
        Hibernate = 1
    }

    internal sealed class AppSettings
    {
        public Hotkey HotkeyInternal;
        public Hotkey HotkeyExternal;
        public Hotkey HotkeyExtend;
        public Hotkey HotkeyClone;
        public Hotkey HotkeyMonitorOff;
        public Hotkey HotkeyTimer;
        public int TimerMinutes;
        public TimerActionType TimerAction;
        public bool IdleIgnoreMouse;
        public bool IdleWatchEnabled;
        public bool IdleStage2Enabled;
        public int Stage2Minutes;
        public SuspendActionType Stage2Action;
        public bool RestoreScreenBeforeSuspend;
        public bool StartupTipShown;

        public static string ConfigPath
        {
            get { return Path.Combine(AppLog.DataFolder, "settings.ini"); }
        }

        public AppSettings()
        {
            HotkeyInternal = Hotkey.Parse("Alt+1");
            HotkeyExternal = Hotkey.Parse("Alt+2");
            HotkeyExtend = Hotkey.Parse("Alt+3");
            HotkeyClone = Hotkey.Parse("Alt+4");
            HotkeyMonitorOff = Hotkey.Parse("Alt+0");
            HotkeyTimer = Hotkey.Parse("Alt+5");
            TimerMinutes = 30;
            TimerAction = TimerActionType.MonitorOff;
            IdleIgnoreMouse = false;
            IdleWatchEnabled = false;
            IdleStage2Enabled = false;
            Stage2Minutes = 120;
            Stage2Action = SuspendActionType.Sleep;
            RestoreScreenBeforeSuspend = true;
            StartupTipShown = false;
        }

        public AppSettings Clone()
        {
            AppSettings copy = new AppSettings();
            copy.HotkeyInternal = CloneHotkey(HotkeyInternal);
            copy.HotkeyExternal = CloneHotkey(HotkeyExternal);
            copy.HotkeyExtend = CloneHotkey(HotkeyExtend);
            copy.HotkeyClone = CloneHotkey(HotkeyClone);
            copy.HotkeyMonitorOff = CloneHotkey(HotkeyMonitorOff);
            copy.HotkeyTimer = CloneHotkey(HotkeyTimer);
            copy.TimerMinutes = TimerMinutes;
            copy.TimerAction = TimerAction;
            copy.IdleIgnoreMouse = IdleIgnoreMouse;
            copy.IdleWatchEnabled = IdleWatchEnabled;
            copy.IdleStage2Enabled = IdleStage2Enabled;
            copy.Stage2Minutes = Stage2Minutes;
            copy.Stage2Action = Stage2Action;
            copy.RestoreScreenBeforeSuspend = RestoreScreenBeforeSuspend;
            copy.StartupTipShown = StartupTipShown;
            return copy;
        }

        private static Hotkey CloneHotkey(Hotkey hotkey)
        {
            if (hotkey == null || hotkey.IsEmpty)
            {
                return new Hotkey();
            }

            return new Hotkey(hotkey.Modifiers, hotkey.Key);
        }

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            if (!File.Exists(ConfigPath))
            {
                settings.Save();
                return settings;
            }

            Dictionary<string, string> values;
            try
            {
                values = ReadValues(ConfigPath);
            }
            catch (Exception ex)
            {
                AppLog.Error("Read settings failed", ex);
                return settings;
            }

            string value;
            if (values.TryGetValue("HotkeyInternal", out value))
            {
                settings.HotkeyInternal = ParseHotkey(value, settings.HotkeyInternal);
            }

            if (values.TryGetValue("HotkeyExternal", out value))
            {
                settings.HotkeyExternal = ParseHotkey(value, settings.HotkeyExternal);
            }

            if (values.TryGetValue("HotkeyExtend", out value))
            {
                settings.HotkeyExtend = ParseHotkey(value, settings.HotkeyExtend);
            }

            if (values.TryGetValue("HotkeyClone", out value))
            {
                settings.HotkeyClone = ParseHotkey(value, settings.HotkeyClone);
            }

            if (values.TryGetValue("HotkeyMonitorOff", out value))
            {
                settings.HotkeyMonitorOff = ParseHotkey(value, settings.HotkeyMonitorOff);
            }

            if (values.TryGetValue("HotkeyTimer", out value))
            {
                settings.HotkeyTimer = ParseHotkey(value, settings.HotkeyTimer);
            }

            if (values.TryGetValue("TimerMinutes", out value))
            {
                int minutes;
                if (int.TryParse(value, out minutes) && minutes >= 1 && minutes <= 720)
                {
                    settings.TimerMinutes = minutes;
                }
                else
                {
                    AppLog.Info("Invalid TimerMinutes: " + value);
                }
            }

            if (values.TryGetValue("TimerAction", out value))
            {
                if (string.Equals(value, "ExternalOnly", StringComparison.OrdinalIgnoreCase))
                {
                    settings.TimerAction = TimerActionType.ExternalOnly;
                }
                else if (string.Equals(value, "MonitorOff", StringComparison.OrdinalIgnoreCase))
                {
                    settings.TimerAction = TimerActionType.MonitorOff;
                }
                else
                {
                    AppLog.Info("Invalid TimerAction: " + value);
                }
            }

            if (values.TryGetValue("IdleIgnoreMouse", out value))
            {
                bool ignoreMouse;
                if (bool.TryParse(value, out ignoreMouse))
                {
                    settings.IdleIgnoreMouse = ignoreMouse;
                }
            }

            if (values.TryGetValue("IdleWatchEnabled", out value))
            {
                bool enabled;
                if (bool.TryParse(value, out enabled))
                {
                    settings.IdleWatchEnabled = enabled;
                }
            }

            if (values.TryGetValue("IdleStage2Enabled", out value))
            {
                bool stage2Enabled;
                if (bool.TryParse(value, out stage2Enabled))
                {
                    settings.IdleStage2Enabled = stage2Enabled;
                }
            }

            if (values.TryGetValue("Stage2Minutes", out value))
            {
                int stage2Minutes;
                if (int.TryParse(value, out stage2Minutes) && stage2Minutes >= 1 && stage2Minutes <= 720)
                {
                    settings.Stage2Minutes = stage2Minutes;
                }
                else
                {
                    AppLog.Info("Invalid Stage2Minutes: " + value);
                }
            }

            if (values.TryGetValue("Stage2Action", out value))
            {
                if (string.Equals(value, "Hibernate", StringComparison.OrdinalIgnoreCase))
                {
                    settings.Stage2Action = SuspendActionType.Hibernate;
                }
                else if (string.Equals(value, "Sleep", StringComparison.OrdinalIgnoreCase))
                {
                    settings.Stage2Action = SuspendActionType.Sleep;
                }
                else
                {
                    AppLog.Info("Invalid Stage2Action: " + value);
                }
            }

            if (values.TryGetValue("RestoreScreenBeforeSuspend", out value))
            {
                bool restoreBeforeSuspend;
                if (bool.TryParse(value, out restoreBeforeSuspend))
                {
                    settings.RestoreScreenBeforeSuspend = restoreBeforeSuspend;
                }
            }

            if (values.TryGetValue("StartupTipShown", out value))
            {
                bool shown;
                if (bool.TryParse(value, out shown))
                {
                    settings.StartupTipShown = shown;
                }
            }

            return settings;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(AppLog.DataFolder);
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("; DisplayHotkeys 配置文件");
                builder.AppendLine("; 修改后可在托盘菜单选择“重新加载配置”，无需重启程序。");
                builder.AppendLine("; 快捷键格式示例：Alt+1、Ctrl+Shift+F2、Win+Alt+E");
                builder.AppendLine("; 留空表示禁用该快捷键。");
                builder.AppendLine();
                builder.AppendLine("ConfigVersion=1");
                builder.AppendLine("HotkeyInternal=" + HotkeyInternal);
                builder.AppendLine("HotkeyExternal=" + HotkeyExternal);
                builder.AppendLine("HotkeyExtend=" + HotkeyExtend);
                builder.AppendLine("HotkeyClone=" + HotkeyClone);
                builder.AppendLine("HotkeyMonitorOff=" + HotkeyMonitorOff);
                builder.AppendLine("HotkeyTimer=" + HotkeyTimer);
                builder.AppendLine();
                builder.AppendLine("; 空闲息屏：连续无操作多少分钟后执行，单位分钟，范围 1-720。");
                builder.AppendLine("TimerMinutes=" + TimerMinutes);
                builder.AppendLine();
                builder.AppendLine("; 无操作达到时长后的动作：MonitorOff=关闭所有显示器；ExternalOnly=仅关笔记本屏幕。");
                builder.AppendLine("TimerAction=" + TimerAction);
                builder.AppendLine();
                builder.AppendLine("; 是否忽略鼠标操作：True=只有键盘输入会重置计时；False=鼠标和键盘都会重置。");
                builder.AppendLine("IdleIgnoreMouse=" + (IdleIgnoreMouse ? "True" : "False"));
                builder.AppendLine();
                builder.AppendLine("; 空闲息屏启用状态：True=程序启动时自动启用；False=启动时保持关闭。由程序维护。");
                builder.AppendLine("IdleWatchEnabled=" + (IdleWatchEnabled ? "True" : "False"));
                builder.AppendLine();
                builder.AppendLine("; 第二阶段：连续无操作达到 Stage2Minutes 分钟后进入睡眠/休眠（必须大于 TimerMinutes）。");
                builder.AppendLine("IdleStage2Enabled=" + (IdleStage2Enabled ? "True" : "False"));
                builder.AppendLine("Stage2Minutes=" + Stage2Minutes);
                builder.AppendLine();
                builder.AppendLine("; 第二阶段动作：Sleep=睡眠；Hibernate=休眠。");
                builder.AppendLine("Stage2Action=" + Stage2Action);
                builder.AppendLine();
                builder.AppendLine("; 睡眠/休眠前是否先切回仅电脑屏幕（避免唤醒后在外接屏上看不到登录界面）：True=先切回。");
                builder.AppendLine("RestoreScreenBeforeSuspend=" + (RestoreScreenBeforeSuspend ? "True" : "False"));
                builder.AppendLine();
                builder.AppendLine("; 首次启动提示是否已显示，由程序维护。");
                builder.AppendLine("StartupTipShown=" + (StartupTipShown ? "True" : "False"));
                File.WriteAllText(ConfigPath, builder.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex)
            {
                AppLog.Error("Save settings failed", ex);
            }
        }

        private static Hotkey ParseHotkey(string value, Hotkey fallback)
        {
            string text = (value ?? string.Empty).Trim();
            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
            {
                text = text.Substring(1, text.Length - 2).Trim();
            }

            if (text.Length == 0)
            {
                return new Hotkey();
            }

            return Hotkey.ParseOrDefault(text, fallback);
        }

        private static Dictionary<string, string> ReadValues(string path)
        {
            Dictionary<string, string> values =
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] lines = File.ReadAllLines(path);
            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#' || line[0] == '[')
                {
                    continue;
                }

                int separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                string key = line.Substring(0, separator).Trim();
                string value = line.Substring(separator + 1).Trim();
                if (key.Length > 0)
                {
                    values[key] = value;
                }
            }

            return values;
        }
    }
}
