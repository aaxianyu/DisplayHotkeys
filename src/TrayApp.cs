using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DisplayHotkeys
{
    internal sealed partial class TrayApp : ApplicationContext
    {
        private const int HotkeyIdInternal = 1;
        private const int HotkeyIdExternal = 2;
        private const int HotkeyIdExtend = 3;
        private const int HotkeyIdClone = 4;
        private const int HotkeyIdMonitorOff = 5;
        private const int HotkeyIdTimer = 6;

        private static readonly int[] HotkeyIds = new int[]
        {
            HotkeyIdInternal,
            HotkeyIdExternal,
            HotkeyIdExtend,
            HotkeyIdClone,
            HotkeyIdMonitorOff,
            HotkeyIdTimer
        };

        private readonly Queue<Action> uiQueue = new Queue<Action>();
        private readonly object uiQueueLock = new object();
        private readonly NotifyIcon notifyIcon;
        private readonly ContextMenuStrip menu;
        private readonly HotkeyWindow hotkeyWindow;
        private readonly EventWaitHandle showMenuEvent;
        private readonly Thread showMenuThread;
        private readonly System.Windows.Forms.Timer uiTimer;
        private readonly Icon trayIcon;
        private readonly Font headerFont;
        private ToolStripMenuItem headerItem;
        private readonly Dictionary<DisplayMode, ToolStripMenuItem> modeItems =
            new Dictionary<DisplayMode, ToolStripMenuItem>();
        private ToolStripMenuItem monitorOffItem;
        private ToolStripMenuItem timerStartItem;
        private ToolStripMenuItem timerCancelItem;
        private ToolStripMenuItem timerActionMonitorOffItem;
        private ToolStripMenuItem timerActionExternalOnlyItem;
        private ToolStripMenuItem idleIgnoreMouseItem;
        private ToolStripMenuItem stage2EnabledItem;
        private ToolStripMenuItem stage2SleepItem;
        private ToolStripMenuItem stage2HibernateItem;
        private ToolStripMenuItem restoreScreenItem;
        private ToolStripMenuItem autoStartItem;
        private readonly KeyboardIdleTracker keyboardIdleTracker;

        private AppSettings settings;
        private DisplayStatus displayStatus;
        private bool idleWatchEnabled;
        private DateTime idleBaseline;
        private bool idleActionExecuted;
        private TimerActionType activeTimerAction;
        private DateTime? displayRefreshAt;
        private bool idleWarnedOneMinute;
        private bool stage2ActionExecuted;
        private bool stage2WarnedOneMinute;
        private bool powerResumed;
        private bool switching;
        private bool settingsOpen;
        private volatile bool shuttingDown;
        private int uiTickCount;
        private int registeredHotkeyCount;
        private readonly List<string> hotkeyErrors = new List<string>();

        public TrayApp()
        {
            settings = AppSettings.Load();
            AppLog.Info("Starting DisplayHotkeys " + Application.ProductVersion +
                        " (config: " + AppSettings.ConfigPath + ")");

            Font baseFont = SystemFonts.MenuFont;
            if (baseFont == null)
            {
                baseFont = SystemFonts.DefaultFont;
            }

            headerFont = new Font(baseFont, FontStyle.Bold);
            trayIcon = LoadTrayIcon();
            menu = new ContextMenuStrip();
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            BuildMenu();

            notifyIcon = new NotifyIcon();
            notifyIcon.Icon = trayIcon;
            notifyIcon.Text = "DisplayHotkeys";
            notifyIcon.ContextMenuStrip = menu;
            notifyIcon.MouseClick += OnTrayMouseClick;
            notifyIcon.Visible = true;

            keyboardIdleTracker = new KeyboardIdleTracker();

            hotkeyWindow = new HotkeyWindow();
            hotkeyWindow.HotkeyPressed += OnHotkeyPressed;
            hotkeyWindow.DisplayChanged += OnDisplayChanged;
            hotkeyWindow.TaskbarCreated += OnTaskbarCreated;

            bool createdEvent;
            showMenuEvent = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                NativeMethods.ShowMenuEventName,
                out createdEvent);
            showMenuThread = new Thread(ShowMenuWaitLoop);
            showMenuThread.IsBackground = true;
            showMenuThread.Name = "DisplayHotkeys.ShowMenu";
            showMenuThread.Start();

            RegisterHotkeys();
            RefreshAutoStartUi();
            RefreshStatus();
            UpdateUi();

            if (settings.IdleWatchEnabled)
            {
                EnableIdleWatch(settings.TimerMinutes, settings.TimerAction, true);
                AppLog.Info("Idle watch restored at startup");
            }

            uiTimer = new System.Windows.Forms.Timer();
            uiTimer.Interval = 250;
            uiTimer.Tick += OnUiTimerTick;
            uiTimer.Start();

            SystemEvents.PowerModeChanged += OnPowerModeChanged;

            if (!settings.StartupTipShown)
            {
                settings.StartupTipShown = true;
                settings.Save();
                ShowBalloon(
                    "DisplayHotkeys 已启动",
                    "Alt+1/2/3/4 切换显示模式；Alt+5 启用空闲息屏。左/右键托盘图标查看更多。",
                    ToolTipIcon.Info);
            }

            if (hotkeyErrors.Count > 0)
            {
                ShowBalloon(
                    "部分快捷键未注册",
                    string.Join("；", hotkeyErrors.ToArray()) + "。可在配置文件中修改。",
                    ToolTipIcon.Warning);
            }
        }

        private static Icon LoadTrayIcon()
        {
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null)
                {
                    return icon;
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Load tray icon failed", ex);
            }

            return (Icon)SystemIcons.Application.Clone();
        }

        private void BuildMenu()
        {
            headerItem = new ToolStripMenuItem("当前模式：未知");
            headerItem.Enabled = false;
            headerItem.Font = headerFont;
            menu.Items.Add(headerItem);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add(CreateModeItem("仅电脑屏幕", DisplayMode.Internal, settings.HotkeyInternal));
            menu.Items.Add(CreateModeItem("仅第二屏幕", DisplayMode.External, settings.HotkeyExternal));
            menu.Items.Add(CreateModeItem("扩展", DisplayMode.Extend, settings.HotkeyExtend));
            menu.Items.Add(CreateModeItem("复制", DisplayMode.Clone, settings.HotkeyClone));
            menu.Items.Add(new ToolStripSeparator());

            monitorOffItem = new ToolStripMenuItem("立即关闭显示器");
            monitorOffItem.ShortcutKeyDisplayString = settings.HotkeyMonitorOff.ToString();
            monitorOffItem.Click += delegate { TurnOffMonitors(false); };
            menu.Items.Add(monitorOffItem);

            menu.Items.Add(BuildTimerMenu());
            menu.Items.Add(CreateMenuItem("设置…", ShowSettings));
            menu.Items.Add(new ToolStripSeparator());

            autoStartItem = new ToolStripMenuItem("开机自动启动");
            autoStartItem.Click += delegate { ToggleAutoStart(); };
            menu.Items.Add(autoStartItem);

            ToolStripMenuItem moreMenu = new ToolStripMenuItem("更多");
            moreMenu.DropDownItems.Add(CreateMenuItem("使用说明", ShowHelp));
            moreMenu.DropDownItems.Add(new ToolStripSeparator());
            moreMenu.DropDownItems.Add(CreateMenuItem("打开配置文件", OpenConfig));
            moreMenu.DropDownItems.Add(CreateMenuItem("重新加载配置", ReloadSettings));
            moreMenu.DropDownItems.Add(CreateMenuItem("打开日志", OpenLog));
            moreMenu.DropDownItems.Add(CreateMenuItem("诊断信息", ShowDiagnostics));
            moreMenu.DropDownItems.Add(new ToolStripSeparator());
            moreMenu.DropDownItems.Add(CreateMenuItem("关于", ShowAbout));
            menu.Items.Add(moreMenu);

            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出");
            exitItem.Click += delegate { Shutdown(); };
            menu.Items.Add(exitItem);

            menu.Opening += delegate
            {
                RefreshStatus();
                RefreshAutoStartUi();
                UpdateUi();
            };
        }

        private ToolStripMenuItem BuildTimerMenu()
        {
            ToolStripMenuItem timerMenu = new ToolStripMenuItem("空闲息屏");

            timerStartItem = new ToolStripMenuItem("启用空闲息屏");
            timerStartItem.Click += delegate
            {
                EnableIdleWatch(settings.TimerMinutes, settings.TimerAction);
            };
            timerMenu.DropDownItems.Add(timerStartItem);
            timerMenu.DropDownItems.Add(new ToolStripSeparator());

            int[] durations = new int[] { 15, 30, 60, 120 };
            foreach (int duration in durations)
            {
                int minutes = duration;
                ToolStripMenuItem item = new ToolStripMenuItem("无操作 " + minutes + " 分钟");
                item.Click += delegate
                {
                    EnableIdleWatch(minutes, settings.TimerAction);
                };
                timerMenu.DropDownItems.Add(item);
            }

            ToolStripMenuItem customItem = new ToolStripMenuItem("自定义时长…");
            customItem.Click += delegate { ShowCustomTimerDialog(); };
            timerMenu.DropDownItems.Add(customItem);
            timerMenu.DropDownItems.Add(new ToolStripSeparator());

            timerActionMonitorOffItem = new ToolStripMenuItem("动作：关闭所有显示器");
            timerActionMonitorOffItem.Click += delegate
            {
                SetTimerAction(TimerActionType.MonitorOff);
            };
            timerActionExternalOnlyItem = new ToolStripMenuItem("动作：仅关笔记本屏幕");
            timerActionExternalOnlyItem.Click += delegate
            {
                SetTimerAction(TimerActionType.ExternalOnly);
            };
            timerMenu.DropDownItems.Add(timerActionMonitorOffItem);
            timerMenu.DropDownItems.Add(timerActionExternalOnlyItem);
            timerMenu.DropDownItems.Add(new ToolStripSeparator());

            idleIgnoreMouseItem = new ToolStripMenuItem("忽略鼠标操作（仅键盘重置）");
            idleIgnoreMouseItem.Click += delegate
            {
                SetIdleIgnoreMouse(!settings.IdleIgnoreMouse);
            };
            timerMenu.DropDownItems.Add(idleIgnoreMouseItem);
            timerMenu.DropDownItems.Add(new ToolStripSeparator());

            stage2EnabledItem = new ToolStripMenuItem("启用自动睡眠/休眠（第二阶段）");
            stage2EnabledItem.Click += delegate
            {
                SetStage2Enabled(!settings.IdleStage2Enabled);
            };
            timerMenu.DropDownItems.Add(stage2EnabledItem);

            stage2SleepItem = new ToolStripMenuItem("第二阶段动作：睡眠");
            stage2SleepItem.Click += delegate
            {
                SetStage2Action(SuspendActionType.Sleep);
            };
            stage2HibernateItem = new ToolStripMenuItem("第二阶段动作：休眠");
            stage2HibernateItem.Click += delegate
            {
                SetStage2Action(SuspendActionType.Hibernate);
            };
            timerMenu.DropDownItems.Add(stage2SleepItem);
            timerMenu.DropDownItems.Add(stage2HibernateItem);

            restoreScreenItem = new ToolStripMenuItem("睡眠/休眠前切回电脑屏幕");
            restoreScreenItem.Click += delegate
            {
                SetRestoreScreenBeforeSuspend(!settings.RestoreScreenBeforeSuspend);
            };
            timerMenu.DropDownItems.Add(restoreScreenItem);

            int[] stage2Durations = new int[] { 60, 120, 240, 480 };
            foreach (int duration in stage2Durations)
            {
                int minutes = duration;
                ToolStripMenuItem item = new ToolStripMenuItem("第二阶段无操作 " + minutes + " 分钟");
                item.Click += delegate
                {
                    SetStage2Minutes(minutes);
                };
                timerMenu.DropDownItems.Add(item);
            }
            timerMenu.DropDownItems.Add(new ToolStripSeparator());

            timerCancelItem = new ToolStripMenuItem("停用空闲息屏");
            timerCancelItem.Enabled = false;
            timerCancelItem.Click += delegate { StopIdleWatch(true, null); };
            timerMenu.DropDownItems.Add(timerCancelItem);

            return timerMenu;
        }

        private ToolStripMenuItem CreateModeItem(string text, DisplayMode mode, Hotkey hotkey)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.ShortcutKeyDisplayString = hotkey.ToString();
            item.Tag = mode;
            item.Click += delegate { BeginSwitch(mode); };
            modeItems[mode] = item;
            return item;
        }

        private static ToolStripMenuItem CreateMenuItem(string text, Action action)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Click += delegate { action(); };
            return item;
        }

        private void RegisterHotkeys()
        {
            hotkeyErrors.Clear();
            registeredHotkeyCount = 0;
            RegisterHotkey(HotkeyIdInternal, settings.HotkeyInternal, "仅电脑屏幕");
            RegisterHotkey(HotkeyIdExternal, settings.HotkeyExternal, "仅第二屏幕");
            RegisterHotkey(HotkeyIdExtend, settings.HotkeyExtend, "扩展");
            RegisterHotkey(HotkeyIdClone, settings.HotkeyClone, "复制");
            RegisterHotkey(HotkeyIdMonitorOff, settings.HotkeyMonitorOff, "关闭显示器");
            RegisterHotkey(HotkeyIdTimer, settings.HotkeyTimer, "空闲息屏");
        }

        private void RegisterHotkey(int id, Hotkey hotkey, string label)
        {
            if (hotkey == null || hotkey.IsEmpty)
            {
                return;
            }

            bool registered = NativeMethods.RegisterHotKey(
                hotkeyWindow.Handle,
                id,
                hotkey.RegistrationModifiers,
                (uint)hotkey.Key);

            if (registered)
            {
                registeredHotkeyCount++;
                AppLog.Info("Registered hotkey " + hotkey + " for " + label);
                return;
            }

            int error = Marshal.GetLastWin32Error();
            hotkeyErrors.Add(hotkey + "（" + label + "）");
            AppLog.Info("RegisterHotKey failed: " + hotkey + " (" + label + "), error=" + error);
        }

        private void UnregisterHotkeys()
        {
            foreach (int id in HotkeyIds)
            {
                NativeMethods.UnregisterHotKey(hotkeyWindow.Handle, id);
            }

            registeredHotkeyCount = 0;
        }

        private void OnHotkeyPressed(object sender, HotkeyEventArgs e)
        {
            switch (e.Id)
            {
                case HotkeyIdInternal:
                    BeginSwitch(DisplayMode.Internal);
                    break;
                case HotkeyIdExternal:
                    BeginSwitch(DisplayMode.External);
                    break;
                case HotkeyIdExtend:
                    BeginSwitch(DisplayMode.Extend);
                    break;
                case HotkeyIdClone:
                    BeginSwitch(DisplayMode.Clone);
                    break;
                case HotkeyIdMonitorOff:
                    TurnOffMonitors(false, settings.HotkeyMonitorOff);
                    break;
                case HotkeyIdTimer:
                    ToggleIdleWatch();
                    break;
            }
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ShowTrayMenu();
            }
        }

        private void ShowMenuWaitLoop()
        {
            while (!shuttingDown)
            {
                if (showMenuEvent.WaitOne(500))
                {
                    if (!shuttingDown)
                    {
                        PostUi(ShowTrayMenu);
                    }
                }
            }
        }

        private void ShowTrayMenu()
        {
            if (shuttingDown)
            {
                return;
            }

            RefreshStatus();
            RefreshAutoStartUi();
            UpdateUi();
            try
            {
                menu.Show(Cursor.Position);
            }
            catch (Exception ex)
            {
                AppLog.Error("Show tray menu failed", ex);
            }
        }

        private void OnDisplayChanged(object sender, EventArgs e)
        {
            displayRefreshAt = DateTime.Now.AddMilliseconds(700);
        }

        private void OnTaskbarCreated(object sender, EventArgs e)
        {
            try
            {
                notifyIcon.Visible = true;
            }
            catch (Exception ex)
            {
                AppLog.Error("Restore tray icon failed", ex);
            }
        }

        private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume)
            {
                powerResumed = true;
            }
        }

        private void OnUiTimerTick(object sender, EventArgs e)
        {
            PumpUiQueue();

            if (shuttingDown)
            {
                return;
            }

            if (powerResumed)
            {
                powerResumed = false;
                if (idleWatchEnabled)
                {
                    idleBaseline = DateTime.Now;
                    idleActionExecuted = false;
                    stage2ActionExecuted = false;
                    stage2WarnedOneMinute = false;
                    idleWarnedOneMinute = false;
                    AppLog.Info("System resumed; idle watch timer reset");
                    ShowBalloon("系统已唤醒", "空闲息屏计时已重置。", ToolTipIcon.Info);
                }
            }

            if (displayRefreshAt.HasValue && DateTime.Now >= displayRefreshAt.Value)
            {
                displayRefreshAt = null;
                RefreshStatus();
                UpdateUi();
            }

            if (idleWatchEnabled)
            {
                TimeSpan idleTime = GetEffectiveIdleTime();
                TimeSpan threshold = TimeSpan.FromMinutes(settings.TimerMinutes);
                bool stage2Due = settings.IdleStage2Enabled &&
                                 idleTime >= TimeSpan.FromMinutes(settings.Stage2Minutes);

                if (stage2Due)
                {
                    if (!stage2ActionExecuted)
                    {
                        stage2ActionExecuted = true;
                        idleActionExecuted = true;
                        ExecuteStage2Action();
                    }
                }
                else
                {
                    stage2ActionExecuted = false;
                    if (settings.IdleStage2Enabled)
                    {
                        TimeSpan stage2Remaining = TimeSpan.FromMinutes(settings.Stage2Minutes) - idleTime;
                        if (stage2Remaining <= TimeSpan.FromMinutes(1))
                        {
                            if (!stage2WarnedOneMinute)
                            {
                                stage2WarnedOneMinute = true;
                                ShowBalloon(
                                    "空闲息屏",
                                    "还有 1 分钟无操作将" + GetSuspendActionText(settings.Stage2Action) + "。",
                                    ToolTipIcon.Info);
                            }
                        }
                        else
                        {
                            stage2WarnedOneMinute = false;
                        }
                    }

                    if (idleTime >= threshold)
                    {
                        if (!idleActionExecuted)
                        {
                            idleActionExecuted = true;
                            ExecuteIdleAction();
                        }
                    }
                    else
                    {
                        idleActionExecuted = false;
                        TimeSpan remaining = threshold - idleTime;
                        if (remaining <= TimeSpan.FromMinutes(1))
                        {
                            if (!idleWarnedOneMinute)
                            {
                                idleWarnedOneMinute = true;
                                ShowBalloon(
                                    "空闲息屏",
                                    "还有 1 分钟无操作将" + GetTimerActionText(activeTimerAction) + "。",
                                    ToolTipIcon.Info);
                            }
                        }
                        else
                        {
                            idleWarnedOneMinute = false;
                        }
                    }
                }
            }

            uiTickCount++;
            if (idleWatchEnabled && uiTickCount % 4 == 0)
            {
                UpdateUi();
            }

            if (uiTickCount % 8 == 0)
            {
                RefreshStatus();
                UpdateUi();
            }
        }

        private void PostUi(Action action)
        {
            lock (uiQueueLock)
            {
                uiQueue.Enqueue(action);
            }
        }

        private void PumpUiQueue()
        {
            while (true)
            {
                Action action = null;
                lock (uiQueueLock)
                {
                    if (uiQueue.Count == 0)
                    {
                        break;
                    }

                    action = uiQueue.Dequeue();
                }

                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    AppLog.Error("UI queued action failed", ex);
                }
            }
        }

        private void RefreshStatus()
        {
            displayStatus = DisplayConfig.GetStatus();
        }

        private void UpdateUi()
        {
            if (displayStatus == null)
            {
                displayStatus = new DisplayStatus();
            }

            string modeName = DisplayConfig.GetModeName(displayStatus.Mode);
            TimeSpan shownRemaining = GetRemainingIdleTime();
            if (settings.IdleStage2Enabled && idleActionExecuted)
            {
                shownRemaining = GetRemainingStage2Time();
            }

            string idleText = idleWatchEnabled
                ? FormatRemaining(shownRemaining)
                : null;

            headerItem.Text = "当前模式：" + modeName +
                              (idleText != null ? "　无操作 " + idleText : "");
            foreach (KeyValuePair<DisplayMode, ToolStripMenuItem> pair in modeItems)
            {
                pair.Value.Checked = pair.Key == displayStatus.Mode;
            }

            notifyIcon.Text = Truncate(
                "DisplayHotkeys · " + modeName +
                (idleText != null ? " · 无操作 " + idleText : ""),
                63);

            timerStartItem.Text = (idleWatchEnabled ? "重新开始空闲计时（" : "启用空闲息屏（") +
                                  settings.TimerMinutes + " 分钟）";
            timerStartItem.ShortcutKeyDisplayString = settings.HotkeyTimer.ToString();
            timerCancelItem.Enabled = idleWatchEnabled;
            timerCancelItem.Text = idleWatchEnabled
                ? "停用空闲息屏（剩余 " + idleText + "）"
                : "停用空闲息屏";
            idleIgnoreMouseItem.Checked = settings.IdleIgnoreMouse;
            stage2EnabledItem.Checked = settings.IdleStage2Enabled;
            stage2SleepItem.Checked = settings.Stage2Action == SuspendActionType.Sleep;
            stage2HibernateItem.Checked = settings.Stage2Action == SuspendActionType.Hibernate;
            restoreScreenItem.Checked = settings.RestoreScreenBeforeSuspend;

            TimerActionType displayedAction = idleWatchEnabled
                ? activeTimerAction
                : settings.TimerAction;
            timerActionMonitorOffItem.Checked = displayedAction == TimerActionType.MonitorOff;
            timerActionExternalOnlyItem.Checked = displayedAction == TimerActionType.ExternalOnly;
        }

        private TimeSpan GetEffectiveIdleTime()
        {
            TimeSpan idle = settings.IdleIgnoreMouse && keyboardIdleTracker.IsInstalled
                ? keyboardIdleTracker.GetIdleTime()
                : NativeMethods.GetIdleTime();

            TimeSpan sinceBaseline = DateTime.Now - idleBaseline;
            if (sinceBaseline < TimeSpan.Zero)
            {
                sinceBaseline = TimeSpan.Zero;
            }

            return idle < sinceBaseline ? idle : sinceBaseline;
        }

        private TimeSpan GetRemainingIdleTime()
        {
            TimeSpan remaining = TimeSpan.FromMinutes(settings.TimerMinutes) - GetEffectiveIdleTime();
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        private TimeSpan GetRemainingStage2Time()
        {
            TimeSpan remaining = TimeSpan.FromMinutes(settings.Stage2Minutes) - GetEffectiveIdleTime();
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }

        private void RefreshAutoStartUi()
        {
            autoStartItem.Checked = IsAutoStartEnabled();
        }

        private static string FormatRemaining(TimeSpan remaining)
        {
            if (remaining < TimeSpan.Zero)
            {
                remaining = TimeSpan.Zero;
            }

            if (remaining.TotalHours >= 1)
            {
                return ((int)remaining.TotalHours).ToString("00") + ":" +
                       remaining.Minutes.ToString("00") + ":" +
                       remaining.Seconds.ToString("00");
            }

            return remaining.Minutes.ToString("00") + ":" +
                   remaining.Seconds.ToString("00");
        }

        private static string Truncate(string text, int maxLength)
        {
            if (text == null)
            {
                return string.Empty;
            }

            return text.Length <= maxLength ? text : text.Substring(0, maxLength);
        }

        private void ShowBalloon(string title, string text, ToolTipIcon icon)
        {
            try
            {
                notifyIcon.BalloonTipTitle = title;
                notifyIcon.BalloonTipText = text;
                notifyIcon.BalloonTipIcon = icon;
                notifyIcon.ShowBalloonTip(4000);
            }
            catch (Exception ex)
            {
                AppLog.Error("Show balloon failed", ex);
            }
        }

        private void Shutdown()
        {
            if (shuttingDown)
            {
                return;
            }

            shuttingDown = true;
            AppLog.Info("Exit");
            try
            {
                UnregisterHotkeys();
            }
            catch (Exception ex)
            {
                AppLog.Error("Unregister hotkeys failed", ex);
            }

            try
            {
                uiTimer.Stop();
                uiTimer.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("Stop UI timer failed", ex);
            }

            try
            {
                showMenuEvent.Set();
                if (showMenuThread.Join(1000))
                {
                    showMenuEvent.Dispose();
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Stop show-menu thread failed", ex);
            }

            try
            {
                SystemEvents.PowerModeChanged -= OnPowerModeChanged;
            }
            catch (Exception ex)
            {
                AppLog.Error("Unsubscribe power event failed", ex);
            }

            try
            {
                notifyIcon.Visible = false;
                notifyIcon.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("Dispose tray icon failed", ex);
            }

            try
            {
                keyboardIdleTracker.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("Dispose keyboard idle tracker failed", ex);
            }

            try
            {
                hotkeyWindow.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("Dispose hotkey window failed", ex);
            }

            try
            {
                menu.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("Dispose menu failed", ex);
            }

            try
            {
                trayIcon.Dispose();
                headerFont.Dispose();
            }
            catch (Exception ex)
            {
                AppLog.Error("Dispose resources failed", ex);
            }

            ExitThread();
        }
    }
}
