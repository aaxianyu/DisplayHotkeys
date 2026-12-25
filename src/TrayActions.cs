using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DisplayHotkeys
{
    internal sealed partial class TrayApp
    {
        private const string AutoStartRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AutoStartValueName = "DisplayHotkeys";

        private void BeginSwitch(DisplayMode mode)
        {
            if (shuttingDown)
            {
                return;
            }

            if (switching)
            {
                ShowBalloon("正在切换显示模式", "请稍候…", ToolTipIcon.Info);
                return;
            }

            if (mode != DisplayMode.Internal)
            {
                int externalError;
                if (!DisplayConfig.HasConnectedExternalTarget(out externalError))
                {
                    ShowBalloon(
                        "无法切换",
                        externalError != 0
                            ? "读取显示配置失败：" + DisplayConfig.GetErrorText(externalError)
                            : "未检测到可用的第二屏幕（含投屏虚拟屏），已取消切换（避免黑屏）。",
                        ToolTipIcon.Warning);
                    return;
                }
            }

            switching = true;
            AppLog.Info("Switch requested: " + mode);
            ShowBalloon("正在切换显示模式", "目标：" + DisplayConfig.GetModeName(mode), ToolTipIcon.Info);

            ThreadPool.QueueUserWorkItem(delegate
            {
                SwitchResult result;
                try
                {
                    result = DisplayConfig.SwitchTo(mode);
                }
                catch (Exception ex)
                {
                    AppLog.Error("Switch display mode failed", ex);
                    result = new SwitchResult();
                    result.Target = mode;
                    result.Actual = DisplayMode.Unknown;
                    result.Message = "切换失败：" + ex.Message;
                }

                PostUi(delegate
                {
                    switching = false;
                    RefreshStatus();
                    UpdateUi();
                    if (result.Success)
                    {
                        ShowBalloon("显示模式已切换", result.Message, ToolTipIcon.Info);
                    }
                    else
                    {
                        ShowBalloon("切换未成功", result.Message, ToolTipIcon.Warning);
                    }
                });
            });
        }

        private void TurnOffMonitors(bool fromTimer)
        {
            TurnOffMonitors(fromTimer, null);
        }

        private void TurnOffMonitors(bool fromTimer, Hotkey triggerHotkey)
        {
            if (shuttingDown)
            {
                return;
            }

            AppLog.Info("Turn off monitors requested, fromTimer=" + fromTimer);
            ThreadPool.QueueUserWorkItem(delegate
            {
                if (!fromTimer && !WaitForInputToSettle(triggerHotkey))
                {
                    AppLog.Info("Monitor off cancelled: input did not settle");
                    return;
                }

                bool success = false;
                try
                {
                    success = NativeMethods.TurnOffMonitors();
                }
                catch (Exception ex)
                {
                    AppLog.Error("Turn off monitors failed", ex);
                }

                if (!success)
                {
                    PostUi(delegate
                    {
                        ShowBalloon("关闭显示器失败", "Windows 未接受息屏请求。", ToolTipIcon.Warning);
                    });
                }
            });
        }

        private static bool WaitForInputToSettle(Hotkey triggerHotkey)
        {
            TimeSpan quietTime = TimeSpan.FromMilliseconds(350);
            Stopwatch watch = Stopwatch.StartNew();
            while (watch.Elapsed < TimeSpan.FromSeconds(5))
            {
                bool modifierDown =
                    NativeMethods.IsKeyDown(0x12) ||
                    NativeMethods.IsKeyDown(0x11) ||
                    NativeMethods.IsKeyDown(0x10) ||
                    NativeMethods.IsWinKeyDown();
                bool triggerDown = triggerHotkey != null &&
                                   NativeMethods.IsKeyDown((int)triggerHotkey.Key);

                if (!modifierDown &&
                    !triggerDown &&
                    NativeMethods.GetIdleTime() >= quietTime)
                {
                    return true;
                }

                Thread.Sleep(40);
            }

            return false;
        }

        private void ToggleIdleWatch()
        {
            if (idleWatchEnabled)
            {
                StopIdleWatch(true, null);
            }
            else
            {
                EnableIdleWatch(settings.TimerMinutes, settings.TimerAction);
            }
        }

        private void EnableIdleWatch(int minutes, TimerActionType action)
        {
            EnableIdleWatch(minutes, action, false);
        }

        private void EnableIdleWatch(int minutes, TimerActionType action, bool silent)
        {
            if (minutes < 1)
            {
                minutes = 1;
            }

            if (minutes > 720)
            {
                minutes = 720;
            }

            bool wasEnabled = idleWatchEnabled;
            settings.TimerMinutes = minutes;
            settings.TimerAction = action;

            if (settings.IdleIgnoreMouse)
            {
                if (!keyboardIdleTracker.Install())
                {
                    settings.IdleIgnoreMouse = false;
                    AppLog.Info("Keyboard hook install failed; fallback to all input");
                    if (!silent)
                    {
                        ShowBalloon(
                            "无法忽略鼠标",
                            "系统未允许键盘监听，已改为鼠标和键盘都重置计时。",
                            ToolTipIcon.Warning);
                    }
                }
            }
            else
            {
                keyboardIdleTracker.Uninstall();
            }

            settings.IdleWatchEnabled = true;
            settings.Save();
            idleWatchEnabled = true;
            activeTimerAction = action;
            idleBaseline = DateTime.Now;
            idleActionExecuted = false;
            stage2ActionExecuted = false;
            stage2WarnedOneMinute = false;
            idleWarnedOneMinute = minutes <= 1;
            AppLog.Info("Idle watch enabled: " + minutes + " minute(s), action=" + action +
                        ", ignoreMouse=" + settings.IdleIgnoreMouse +
                        ", stage2=" + settings.IdleStage2Enabled +
                        "/" + settings.Stage2Action + "@" + settings.Stage2Minutes + "min" +
                        ", restoreScreen=" + settings.RestoreScreenBeforeSuspend);
            UpdateUi();

            if (silent)
            {
                return;
            }

            string cancelHint = settings.HotkeyTimer.IsEmpty
                ? "可在托盘菜单停用。"
                : "按 " + settings.HotkeyTimer + " 停用。";
            ShowBalloon(
                wasEnabled ? "空闲计时已重新开始" : "空闲息屏已启用",
                "连续 " + minutes + " 分钟无操作后将" + GetTimerActionText(action) + "。" +
                (settings.IdleIgnoreMouse
                    ? "鼠标操作不重置计时。"
                    : "任何鼠标/键盘操作都会重新计时。") +
                "此状态已保存，重启后自动生效。" +
                cancelHint,
                ToolTipIcon.Info);
        }

        private void StopIdleWatch(bool userInitiated, string reason)
        {
            bool wasEnabled = idleWatchEnabled;
            idleWatchEnabled = false;
            idleActionExecuted = false;
            stage2ActionExecuted = false;
            stage2WarnedOneMinute = false;
            idleWarnedOneMinute = false;
            keyboardIdleTracker.Uninstall();
            settings.IdleWatchEnabled = false;
            settings.Save();
            AppLog.Info("Idle watch stopped: " + (reason == null ? "user" : reason) +
                        ", wasEnabled=" + wasEnabled);
            UpdateUi();

            if (!wasEnabled)
            {
                return;
            }

            if (userInitiated)
            {
                ShowBalloon("空闲息屏已停用", "不会再自动息屏。", ToolTipIcon.Info);
            }
            else if (!string.IsNullOrEmpty(reason))
            {
                ShowBalloon("空闲息屏", reason, ToolTipIcon.Info);
            }
        }

        private void ExecuteIdleAction()
        {
            TimerActionType action = activeTimerAction;
            AppLog.Info("Idle watch triggered: action=" + action +
                        ", minutes=" + settings.TimerMinutes +
                        ", ignoreMouse=" + settings.IdleIgnoreMouse);
            UpdateUi();

            if (action == TimerActionType.MonitorOff)
            {
                TurnOffMonitors(true);
                return;
            }

            if (displayStatus != null && displayStatus.Mode == DisplayMode.External)
            {
                AppLog.Info("Idle watch ExternalOnly: already in external-only mode");
                return;
            }

            int externalError;
            if (!DisplayConfig.HasConnectedExternalTarget(out externalError))
            {
                ShowBalloon(
                    "未检测到第二屏幕（含投屏虚拟屏）",
                    "已改为关闭所有显示器。",
                    ToolTipIcon.Warning);
                TurnOffMonitors(true);
                return;
            }

            BeginSwitch(DisplayMode.External);
        }

        private void ExecuteStage2Action()
        {
            SuspendActionType action = settings.Stage2Action;
            bool restoreScreen = settings.RestoreScreenBeforeSuspend;
            AppLog.Info("Idle stage2 triggered: action=" + action +
                        ", stage2Minutes=" + settings.Stage2Minutes +
                        ", minutes=" + settings.TimerMinutes +
                        ", ignoreMouse=" + settings.IdleIgnoreMouse +
                        ", restoreScreen=" + restoreScreen);
            UpdateUi();

            if (restoreScreen)
            {
                switching = true;
                DisplayStatus beforeSuspend = DisplayConfig.GetStatus();
                AppLog.Info("Pre-suspend switch to Internal: current=" + beforeSuspend.Mode);
                if (beforeSuspend.Mode == DisplayMode.Internal)
                {
                    AppLog.Info("Pre-suspend switch skipped: already Internal");
                    switching = false;
                }
                else
                {
                    ThreadPool.QueueUserWorkItem(delegate
                    {
                        SwitchResult switchResult;
                        try
                        {
                            switchResult = DisplayConfig.SwitchTo(DisplayMode.Internal);
                        }
                        catch (Exception ex)
                        {
                            AppLog.Error("Pre-suspend switch to Internal failed", ex);
                            switchResult = new SwitchResult();
                            switchResult.Target = DisplayMode.Internal;
                            switchResult.Actual = DisplayMode.Unknown;
                            switchResult.Message = "切换失败：" + ex.Message;
                        }

                        AppLog.Info("Pre-suspend switch result: success=" + switchResult.Success +
                                    ", target=" + switchResult.Target + ", actual=" + switchResult.Actual +
                                    ", error=" + switchResult.ErrorCode + ", message=" + switchResult.Message);

                        if (!switchResult.Success)
                        {
                            PostUi(delegate
                            {
                                ShowBalloon(
                                    "无法在睡眠/休眠前切回电脑屏幕",
                                    "将按当前显示模式继续" + GetSuspendActionText(action) +
                                    "；唤醒后若看不到登录界面，可按投影键切回电脑屏幕。",
                                    ToolTipIcon.Warning);
                            });
                        }

                        // 先关屏再睡眠：即使切换过程中屏幕被点亮，睡眠请求发出前先关掉，避免闪亮。
                        try
                        {
                            bool offSent = NativeMethods.TurnOffMonitors();
                            AppLog.Info("Pre-suspend monitor off sent=" + offSent);
                        }
                        catch (Exception ex)
                        {
                            AppLog.Error("Pre-suspend monitor off failed", ex);
                        }

                        TrySuspend(action);
                        PostUi(delegate
                        {
                            switching = false;
                            RefreshStatus();
                            UpdateUi();
                        });
                    });
                    return;
                }
            }

            TrySuspend(action);
        }

        private bool TrySuspend(SuspendActionType action)
        {
            int error;
            bool suspended;
            try
            {
                suspended = NativeMethods.Suspend(action == SuspendActionType.Hibernate, out error);
            }
            catch (Exception ex)
            {
                AppLog.Error("Suspend failed", ex);
                suspended = false;
                error = -1;
            }

            if (suspended)
            {
                AppLog.Info("Suspend requested: action=" + action);
                return true;
            }

            AppLog.Info("Suspend rejected: action=" + action + ", error=" + error);
            ShowBalloon(
                "无法进入" + (action == SuspendActionType.Hibernate ? "休眠" : "睡眠"),
                "系统拒绝了本次操作（错误 " + error + "），已改为关闭显示器。" +
                (action == SuspendActionType.Hibernate
                    ? "如需休眠，请确认系统已启用休眠功能。"
                    : string.Empty),
                ToolTipIcon.Warning);
            TurnOffMonitors(true);
            return false;
        }

        private static string GetSuspendActionText(SuspendActionType action)
        {
            return action == SuspendActionType.Hibernate ? "进入休眠" : "进入睡眠";
        }

        private void SetStage2Enabled(bool enabled)
        {
            if (enabled && settings.Stage2Minutes <= settings.TimerMinutes)
            {
                ShowBalloon(
                    "第二阶段时长太短",
                    "第二阶段时长（" + settings.Stage2Minutes + " 分钟）必须大于息屏时长（" +
                    settings.TimerMinutes + " 分钟），请在设置中调整。",
                    ToolTipIcon.Warning);
                return;
            }

            settings.IdleStage2Enabled = enabled;
            stage2ActionExecuted = false;
            stage2WarnedOneMinute = false;
            settings.Save();
            UpdateUi();
            AppLog.Info("Idle stage2 set to " + enabled);

            if (!enabled)
            {
                ShowBalloon("第二阶段已停用", "无操作达到时长后不会自动睡眠/休眠。", ToolTipIcon.Info);
            }
            else if (idleWatchEnabled)
            {
                ShowBalloon(
                    "第二阶段已启用",
                    "连续无操作满 " + settings.Stage2Minutes + " 分钟将" +
                    GetSuspendActionText(settings.Stage2Action) + "。",
                    ToolTipIcon.Info);
            }
            else
            {
                ShowBalloon(
                    "第二阶段已保存",
                    "启用空闲息屏后才会生效；当前空闲息屏是停用状态。",
                    ToolTipIcon.Info);
            }
        }

        private void SetRestoreScreenBeforeSuspend(bool enabled)
        {
            settings.RestoreScreenBeforeSuspend = enabled;
            settings.Save();
            UpdateUi();
            AppLog.Info("Restore screen before suspend set to " + enabled);
            ShowBalloon(
                enabled ? "已开启睡眠/休眠前切回电脑屏幕" : "已关闭睡眠/休眠前切回电脑屏幕",
                enabled
                    ? "进入睡眠/休眠前会先切回仅电脑屏幕（过程保持关屏），唤醒后可在自带屏上看到登录界面。"
                    : "进入睡眠/休眠时保留当前显示模式；唤醒后登录界面可能只在外接屏上。",
                ToolTipIcon.Info);
        }

        private void SetStage2Action(SuspendActionType action)
        {
            settings.Stage2Action = action;
            settings.Save();
            UpdateUi();
            ShowBalloon(
                "第二阶段动作已设置",
                "无操作满 " + settings.Stage2Minutes + " 分钟将" + GetSuspendActionText(action) + "。",
                ToolTipIcon.Info);
        }

        private void SetStage2Minutes(int minutes)
        {
            if (minutes < 1)
            {
                minutes = 1;
            }

            if (minutes > 720)
            {
                minutes = 720;
            }

            if (settings.IdleStage2Enabled && minutes <= settings.TimerMinutes)
            {
                ShowBalloon(
                    "第二阶段时长太短",
                    "第二阶段时长必须大于息屏时长（" + settings.TimerMinutes +
                    " 分钟），已保持 " + settings.Stage2Minutes + " 分钟不变。",
                    ToolTipIcon.Warning);
                return;
            }

            settings.Stage2Minutes = minutes;
            stage2ActionExecuted = false;
            stage2WarnedOneMinute = false;
            settings.Save();
            UpdateUi();
            AppLog.Info("Stage2 minutes set to " + minutes);
            ShowBalloon(
                "第二阶段时长已设置",
                "连续无操作满 " + minutes + " 分钟将" +
                GetSuspendActionText(settings.Stage2Action) + "。",
                ToolTipIcon.Info);
        }

        private void SetTimerAction(TimerActionType action)
        {
            settings.TimerAction = action;
            if (idleWatchEnabled)
            {
                activeTimerAction = action;
            }

            settings.Save();
            UpdateUi();
            ShowBalloon(
                "空闲息屏动作已设置",
                GetTimerActionText(action) +
                (idleWatchEnabled ? "（当前空闲计时已更新）。" : "。"),
                ToolTipIcon.Info);
        }

        private void SetIdleIgnoreMouse(bool ignoreMouse)
        {
            settings.IdleIgnoreMouse = ignoreMouse;

            bool installed = true;
            if (ignoreMouse && idleWatchEnabled)
            {
                installed = keyboardIdleTracker.Install();
                if (!installed)
                {
                    settings.IdleIgnoreMouse = false;
                }
            }
            else if (!ignoreMouse)
            {
                keyboardIdleTracker.Uninstall();
            }

            settings.Save();

            if (idleWatchEnabled)
            {
                idleBaseline = DateTime.Now;
                idleActionExecuted = false;
                stage2ActionExecuted = false;
                stage2WarnedOneMinute = false;
                idleWarnedOneMinute = false;
            }

            UpdateUi();

            if (ignoreMouse && !installed)
            {
                AppLog.Info("Enable ignore-mouse failed: keyboard hook unavailable");
                ShowBalloon(
                    "无法忽略鼠标",
                    "系统未允许键盘监听，已改为鼠标和键盘都重置计时。",
                    ToolTipIcon.Warning);
                return;
            }

            AppLog.Info("Idle ignore mouse set to " + settings.IdleIgnoreMouse);
            ShowBalloon(
                ignoreMouse ? "已忽略鼠标操作" : "已恢复检测鼠标操作",
                ignoreMouse
                    ? "只有键盘输入会重置空闲计时；误碰鼠标/触摸板不会重新计时。"
                    : "鼠标和键盘操作都会重置空闲计时。",
                ToolTipIcon.Info);
        }

        private void ShowCustomTimerDialog()
        {
            using (TimerDurationForm form = new TimerDurationForm(settings.TimerMinutes))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    EnableIdleWatch(form.Minutes, settings.TimerAction);
                }
            }
        }

        private static string GetTimerActionText(TimerActionType action)
        {
            return action == TimerActionType.MonitorOff
                ? "关闭所有显示器"
                : "切换到仅第二屏幕";
        }

        private bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AutoStartRegistryPath, false))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    string value = key.GetValue(AutoStartValueName) as string;
                    return string.Equals(
                        NormalizeCommand(value),
                        NormalizeCommand(GetAutoStartCommand()),
                        StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Read autostart setting failed", ex);
                return false;
            }
        }

        private void ToggleAutoStart()
        {
            bool enable = !IsAutoStartEnabled();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AutoStartRegistryPath))
                {
                    if (key == null)
                    {
                        throw new InvalidOperationException("无法打开启动项注册表");
                    }

                    if (enable)
                    {
                        key.SetValue(AutoStartValueName, GetAutoStartCommand(), RegistryValueKind.String);
                    }
                    else
                    {
                        key.DeleteValue(AutoStartValueName, false);
                    }
                }

                RefreshAutoStartUi();
                AppLog.Info("Autostart " + (enable ? "enabled" : "disabled"));
                ShowBalloon(
                    enable ? "已开启开机自动启动" : "已关闭开机自动启动",
                    enable ? "当前用户登录后将自动运行。" : "启动项已删除。",
                    ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                AppLog.Error("Change autostart setting failed", ex);
                ShowBalloon("设置失败", ex.Message, ToolTipIcon.Error);
            }
        }

        private static string GetAutoStartCommand()
        {
            return "\"" + Application.ExecutablePath + "\"";
        }

        private static string NormalizeCommand(string command)
        {
            if (command == null)
            {
                return string.Empty;
            }

            string value = command.Trim();
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
            {
                value = value.Substring(1, value.Length - 2);
            }

            return value.Trim();
        }

        private void ShowSettings()
        {
            if (shuttingDown || settingsOpen)
            {
                return;
            }

            settingsOpen = true;
            try
            {
                using (SettingsForm form = new SettingsForm(settings, ApplySettingsFromDialog))
                {
                    form.ShowDialog();
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Show settings failed", ex);
                ShowBalloon("打开设置失败", ex.Message, ToolTipIcon.Error);
            }
            finally
            {
                settingsOpen = false;
            }
        }

        private string ApplySettingsFromDialog(AppSettings newSettings)
        {
            if (newSettings == null)
            {
                return "设置数据为空。";
            }

            AppSettings oldSettings = settings;
            UnregisterHotkeys();
            settings = newSettings;
            RegisterHotkeys();

            if (hotkeyErrors.Count > 0)
            {
                string errors = string.Join("；", hotkeyErrors.ToArray());
                AppLog.Info("Apply settings failed, reverting: " + errors);
                UnregisterHotkeys();
                settings = oldSettings;
                RegisterHotkeys();
                UpdateShortcutDisplays();
                UpdateUi();
                return "以下快捷键无法注册，可能被其他程序占用：\n" + errors;
            }

            if (idleWatchEnabled)
            {
                activeTimerAction = settings.TimerAction;
                if (settings.IdleIgnoreMouse)
                {
                    if (!keyboardIdleTracker.Install())
                    {
                        settings.IdleIgnoreMouse = false;
                        ShowBalloon(
                            "无法忽略鼠标",
                            "系统未允许键盘监听，已改为鼠标和键盘都重置计时。",
                            ToolTipIcon.Warning);
                    }
                }
                else
                {
                    keyboardIdleTracker.Uninstall();
                }

                idleBaseline = DateTime.Now;
                idleActionExecuted = false;
                stage2ActionExecuted = false;
                stage2WarnedOneMinute = false;
                idleWarnedOneMinute = false;
            }
            else if (!settings.IdleIgnoreMouse)
            {
                keyboardIdleTracker.Uninstall();
            }

            settings.IdleWatchEnabled = idleWatchEnabled;
            settings.Save();
            UpdateShortcutDisplays();
            UpdateUi();
            AppLog.Info("Settings applied from dialog");
            ShowBalloon("设置已保存", "快捷键和空闲息屏默认值已更新。", ToolTipIcon.Info);
            return null;
        }

        private void ReloadSettings()
        {
            try
            {
                UnregisterHotkeys();
                settings = AppSettings.Load();
                RegisterHotkeys();

                if (idleWatchEnabled)
                {
                    activeTimerAction = settings.TimerAction;
                    if (settings.IdleIgnoreMouse)
                    {
                        if (!keyboardIdleTracker.Install())
                        {
                            settings.IdleIgnoreMouse = false;
                            ShowBalloon(
                                "无法忽略鼠标",
                                "系统未允许键盘监听，已改为鼠标和键盘都重置计时。",
                                ToolTipIcon.Warning);
                        }
                    }
                    else
                    {
                        keyboardIdleTracker.Uninstall();
                    }

                    idleBaseline = DateTime.Now;
                    idleActionExecuted = false;
                    stage2ActionExecuted = false;
                    stage2WarnedOneMinute = false;
                    idleWarnedOneMinute = false;
                }
                else if (!settings.IdleIgnoreMouse)
                {
                    keyboardIdleTracker.Uninstall();
                }

                settings.IdleWatchEnabled = idleWatchEnabled;
                UpdateShortcutDisplays();
                RefreshAutoStartUi();
                UpdateUi();

                if (hotkeyErrors.Count > 0)
                {
                    ShowBalloon(
                        "配置已重新加载",
                        "部分快捷键未注册：" + string.Join("；", hotkeyErrors.ToArray()),
                        ToolTipIcon.Warning);
                }
                else
                {
                    ShowBalloon("配置已重新加载", "快捷键和空闲息屏默认值已更新。", ToolTipIcon.Info);
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Reload settings failed", ex);
                ShowBalloon("重新加载配置失败", ex.Message, ToolTipIcon.Error);
            }
        }

        private void UpdateShortcutDisplays()
        {
            modeItems[DisplayMode.Internal].ShortcutKeyDisplayString = settings.HotkeyInternal.ToString();
            modeItems[DisplayMode.External].ShortcutKeyDisplayString = settings.HotkeyExternal.ToString();
            modeItems[DisplayMode.Extend].ShortcutKeyDisplayString = settings.HotkeyExtend.ToString();
            modeItems[DisplayMode.Clone].ShortcutKeyDisplayString = settings.HotkeyClone.ToString();
            monitorOffItem.ShortcutKeyDisplayString = settings.HotkeyMonitorOff.ToString();
            timerStartItem.ShortcutKeyDisplayString = settings.HotkeyTimer.ToString();
        }

        private void OpenConfig()
        {
            try
            {
                if (!File.Exists(AppSettings.ConfigPath))
                {
                    settings.Save();
                }

                Process.Start("notepad.exe", "\"" + AppSettings.ConfigPath + "\"");
            }
            catch (Exception ex)
            {
                AppLog.Error("Open config failed", ex);
                ShowBalloon("打开配置文件失败", ex.Message, ToolTipIcon.Error);
            }
        }

        private void OpenLog()
        {
            try
            {
                AppLog.Info("Log opened from tray menu");
                Process.Start("notepad.exe", "\"" + AppLog.LogPath + "\"");
            }
            catch (Exception ex)
            {
                AppLog.Error("Open log failed", ex);
                ShowBalloon("打开日志失败", ex.Message, ToolTipIcon.Error);
            }
        }

        private void ShowDiagnostics()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("DisplayHotkeys " + Application.ProductVersion);
            builder.AppendLine();
            builder.Append(DisplayConfig.GetDiagnostics());
            builder.AppendLine();
            builder.AppendLine("配置文件：" + AppSettings.ConfigPath);
            builder.AppendLine("日志文件：" + AppLog.LogPath);
            builder.AppendLine("已注册快捷键：" + registeredHotkeyCount);
            if (hotkeyErrors.Count > 0)
            {
                builder.AppendLine("未注册：" + string.Join("；", hotkeyErrors.ToArray()));
            }

            MessageBox.Show(
                builder.ToString(),
                "诊断信息",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void ShowHelp()
        {
            string text =
                "显示模式（全局快捷键）\n" +
                "  " + FormatHotkey(settings.HotkeyInternal) + "  仅电脑屏幕\n" +
                "  " + FormatHotkey(settings.HotkeyExternal) + "  仅第二屏幕（关闭笔记本屏幕）\n" +
                "  " + FormatHotkey(settings.HotkeyExtend) + "  扩展\n" +
                "  " + FormatHotkey(settings.HotkeyClone) + "  复制\n\n" +
                "息屏\n" +
                "  " + FormatHotkey(settings.HotkeyMonitorOff) + "  立即关闭所有显示器（松开快捷键后执行；鼠标/键盘可唤醒）\n" +
                "  " + FormatHotkey(settings.HotkeyTimer) + "  启用或停用空闲息屏（默认 " +
                settings.TimerMinutes + " 分钟）\n\n" +
                "说明\n" +
                "  “仅第二屏幕”会让笔记本屏幕熄灭，外接屏或投屏虚拟屏继续显示。\n" +
                "  切换前会检测第二屏幕；未检测到时会取消，避免黑屏。\n" +
                "  空闲息屏按连续无操作时间计时，有输入会自动重新计时。\n" +
                "  托盘菜单可开启“忽略鼠标操作”，只让键盘输入重置计时。\n" +
                "  可选第二阶段：无操作更久后自动睡眠或休眠（同样受忽略鼠标设置影响）。\n" +
                "  本工具只切换 Windows 已有显示目标，不创建虚拟显示器。\n" +
                "  修改配置文件后，可在“更多 -> 重新加载配置”立即生效。";

            MessageBox.Show(
                text,
                "DisplayHotkeys 使用说明",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void ShowAbout()
        {
            string text =
                "DisplayHotkeys " + Application.ProductVersion + "\n\n" +
                "Windows 显示模式快捷键与空闲息屏工具。\n\n" +
                "配置文件：\n" + AppSettings.ConfigPath + "\n\n" +
                "日志文件：\n" + AppLog.LogPath;

            MessageBox.Show(
                text,
                "关于 DisplayHotkeys",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private static string FormatHotkey(Hotkey hotkey)
        {
            return hotkey == null || hotkey.IsEmpty ? "（未设置）" : hotkey.ToString();
        }
    }
}
