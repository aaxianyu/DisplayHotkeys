using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace DisplayHotkeys
{
    internal enum DisplayMode
    {
        Unknown = 0,
        Internal = 1,
        External = 2,
        Extend = 3,
        Clone = 4
    }

    internal sealed class DisplayStatus
    {
        public DisplayMode Mode;
        public bool InternalActive;
        public bool ExternalActive;
        public int ActivePathCount;
        public int ActiveSourceCount;
        public int ErrorCode;
        public string ErrorMessage;
    }

    internal sealed class SwitchResult
    {
        public bool Success;
        public DisplayMode Target;
        public DisplayMode Actual;
        public bool UsedFallback;
        public int ErrorCode;
        public string Message;
    }

    internal static class DisplayConfig
    {
        private const uint QDC_ALL_PATHS = 0x00000001;
        private const uint QDC_ONLY_ACTIVE_PATHS = 0x00000002;
        private const uint SDC_TOPOLOGY_INTERNAL = 0x00000001;
        private const uint SDC_TOPOLOGY_CLONE = 0x00000002;
        private const uint SDC_TOPOLOGY_EXTEND = 0x00000004;
        private const uint SDC_TOPOLOGY_EXTERNAL = 0x00000008;
        private const uint SDC_VALIDATE = 0x00000040;
        private const uint SDC_APPLY = 0x00000080;
        private const uint DISPLAYCONFIG_PATH_ACTIVE = 0x00000001;
        private const uint DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000;
        private const int ERROR_INSUFFICIENT_BUFFER = 122;
        private const int ERROR_INVALID_PARAMETER = 87;

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_RATIONAL
        {
            public uint Numerator;
            public uint Denominator;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_SOURCE_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_TARGET_INFO
        {
            public LUID adapterId;
            public uint id;
            public uint modeInfoIdx;
            public uint outputTechnology;
            public uint rotation;
            public uint scaling;
            public DISPLAYCONFIG_RATIONAL refreshRate;
            public uint scanLineOrdering;
            [MarshalAs(UnmanagedType.Bool)]
            public bool targetAvailable;
            public uint statusFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct DISPLAYCONFIG_PATH_INFO
        {
            public DISPLAYCONFIG_PATH_SOURCE_INFO sourceInfo;
            public DISPLAYCONFIG_PATH_TARGET_INFO targetInfo;
            public uint flags;
        }

        [DllImport("user32.dll")]
        private static extern int GetDisplayConfigBufferSizes(
            uint flags,
            out uint numPathArrayElements,
            out uint numModeInfoArrayElements);

        [DllImport("user32.dll")]
        private static extern int QueryDisplayConfig(
            uint flags,
            ref uint numPathArrayElements,
            IntPtr pathArray,
            ref uint numModeInfoArrayElements,
            IntPtr modeInfoArray,
            IntPtr currentTopologyId);

        [DllImport("user32.dll")]
        private static extern int SetDisplayConfig(
            uint numPathArrayElements,
            IntPtr pathArray,
            uint numModeInfoArrayElements,
            IntPtr modeInfoArray,
            uint flags);

        public static string GetModeName(DisplayMode mode)
        {
            switch (mode)
            {
                case DisplayMode.Internal:
                    return "仅电脑屏幕";
                case DisplayMode.External:
                    return "仅第二屏幕";
                case DisplayMode.Extend:
                    return "扩展";
                case DisplayMode.Clone:
                    return "复制";
                default:
                    return "未知";
            }
        }

        public static DisplayStatus GetStatus()
        {
            DisplayStatus status = new DisplayStatus();
            int queryError;
            List<DISPLAYCONFIG_PATH_INFO> paths = QueryPaths(QDC_ONLY_ACTIVE_PATHS, out queryError);
            status.ErrorCode = queryError;
            if (queryError != 0)
            {
                status.Mode = DisplayMode.Unknown;
                status.ErrorMessage = GetErrorText(queryError);
                return status;
            }

            int activeCount = 0;
            bool internalActive = false;
            bool externalActive = false;
            HashSet<string> sources = new HashSet<string>(StringComparer.Ordinal);

            foreach (DISPLAYCONFIG_PATH_INFO path in paths)
            {
                if ((path.flags & DISPLAYCONFIG_PATH_ACTIVE) == 0)
                {
                    continue;
                }

                activeCount++;
                if (path.targetInfo.outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL)
                {
                    internalActive = true;
                }
                else
                {
                    externalActive = true;
                }

                sources.Add(SourceKey(path.sourceInfo));
            }

            status.ActivePathCount = activeCount;
            status.ActiveSourceCount = sources.Count;
            status.InternalActive = internalActive;
            status.ExternalActive = externalActive;

            if (activeCount == 0)
            {
                status.Mode = DisplayMode.Unknown;
            }
            else if (internalActive && externalActive)
            {
                status.Mode = sources.Count <= 1 ? DisplayMode.Clone : DisplayMode.Extend;
            }
            else if (internalActive)
            {
                status.Mode = DisplayMode.Internal;
            }
            else if (externalActive)
            {
                status.Mode = DisplayMode.External;
            }
            else
            {
                status.Mode = DisplayMode.Unknown;
            }

            return status;
        }

        public static int ValidateTopology(DisplayMode mode)
        {
            uint flag;
            if (!TryGetTopologyFlag(mode, out flag))
            {
                return ERROR_INVALID_PARAMETER;
            }

            return SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, SDC_VALIDATE | flag);
        }

        public static bool IsTopologySupported(DisplayMode mode)
        {
            return ValidateTopology(mode) == 0;
        }

        public static bool HasConnectedExternalTarget(out int error)
        {
            error = 0;
            List<DISPLAYCONFIG_PATH_INFO> paths = QueryPaths(QDC_ALL_PATHS, out error);
            if (error != 0)
            {
                return false;
            }

            HashSet<string> targets = new HashSet<string>(StringComparer.Ordinal);
            foreach (DISPLAYCONFIG_PATH_INFO path in paths)
            {
                if (!path.targetInfo.targetAvailable)
                {
                    continue;
                }

                if (path.targetInfo.outputTechnology == DISPLAYCONFIG_OUTPUT_TECHNOLOGY_INTERNAL)
                {
                    continue;
                }

                targets.Add(TargetKey(path.targetInfo));
            }

            return targets.Count > 0;
        }

        public static string GetConnectedTargetSummary()
        {
            int error;
            List<DISPLAYCONFIG_PATH_INFO> paths = QueryPaths(QDC_ALL_PATHS, out error);
            if (error != 0)
            {
                return "读取显示目标失败：" + GetErrorText(error);
            }

            Dictionary<string, string> targets = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (DISPLAYCONFIG_PATH_INFO path in paths)
            {
                if (!path.targetInfo.targetAvailable)
                {
                    continue;
                }

                string key = TargetKey(path.targetInfo);
                bool active = (path.flags & DISPLAYCONFIG_PATH_ACTIVE) != 0;
                string line = "目标 " + key +
                              "，接口 0x" + path.targetInfo.outputTechnology.ToString("X8") +
                              "，活动 " + (active ? "是" : "否");
                if (!targets.ContainsKey(key))
                {
                    targets.Add(key, line);
                }
                else if (active)
                {
                    targets[key] = line;
                }
            }

            if (targets.Count == 0)
            {
                return "未发现可用的显示目标";
            }

            List<string> lines = new List<string>(targets.Values);
            lines.Sort(StringComparer.Ordinal);
            StringBuilder builder = new StringBuilder();
            foreach (string line in lines)
            {
                builder.AppendLine("  " + line);
            }

            return builder.ToString();
        }

        public static SwitchResult SwitchTo(DisplayMode target)
        {
            SwitchResult result = new SwitchResult();
            result.Target = target;

            if (target == DisplayMode.Unknown)
            {
                result.ErrorCode = ERROR_INVALID_PARAMETER;
                result.Message = "未知的显示模式";
                return result;
            }

            DisplayStatus before = GetStatus();
            result.Actual = before.Mode;
            if (before.Mode == target)
            {
                result.Success = true;
                result.Message = "当前已经是" + GetModeName(target);
                return result;
            }

            if (target != DisplayMode.Internal)
            {
                int externalError;
                if (!HasConnectedExternalTarget(out externalError))
                {
                    result.ErrorCode = externalError != 0 ? externalError : ERROR_INVALID_PARAMETER;
                    result.Message = externalError != 0
                        ? "无法读取显示配置：" + GetErrorText(externalError)
                        : "未检测到可用的第二屏幕（含投屏虚拟屏），已取消切换（避免黑屏）";
                    AppLog.Info("No connected external target: target=" + target +
                                ", error=" + externalError);
                    return result;
                }
            }

            int validateError = target == DisplayMode.Internal ? 0 : ValidateTopology(target);
            if (validateError != 0)
            {
                result.ErrorCode = validateError;
                result.Message = "未检测到可用的第二屏幕（含投屏虚拟屏），或系统不支持“" +
                                 GetModeName(target) + "”（" + GetErrorText(validateError) + "）";
                AppLog.Info("Validate topology failed: target=" + target + ", error=" + validateError);
                return result;
            }

            int applyError = ApplyTopology(target);
            AppLog.Info("SetDisplayConfig apply: target=" + target + ", error=" + applyError);

            if (applyError == 0)
            {
                DisplayStatus actual = WaitForMode(target, 5000);
                result.Actual = actual.Mode;
                if (actual.Mode == target)
                {
                    result.Success = true;
                    result.Message = "已切换到" + GetModeName(target);
                    return result;
                }
            }
            else
            {
                result.ErrorCode = applyError;
            }

            bool fallbackStarted = RunDisplaySwitch(target);
            AppLog.Info("DisplaySwitch fallback: target=" + target + ", started=" + fallbackStarted);

            if (fallbackStarted)
            {
                DisplayStatus actual = WaitForMode(target, 4000);
                result.Actual = actual.Mode;
                if (actual.Mode == target)
                {
                    result.Success = true;
                    result.UsedFallback = true;
                    result.Message = "已切换到" + GetModeName(target);
                    return result;
                }

                result.Message = "切换未生效，当前仍为" + GetModeName(actual.Mode);
                return result;
            }

            if (applyError != 0)
            {
                result.Message = "切换失败：" + GetErrorText(applyError);
            }
            else
            {
                result.Message = "切换未生效，当前仍为" + GetModeName(result.Actual);
            }

            return result;
        }

        public static string GetDiagnostics()
        {
            DisplayStatus status = GetStatus();
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("当前模式：" + GetModeName(status.Mode));
            builder.AppendLine("活动路径：" + status.ActivePathCount +
                               "，活动信号源：" + status.ActiveSourceCount);
            builder.AppendLine("内置屏活动：" + (status.InternalActive ? "是" : "否") +
                               "，外接屏活动：" + (status.ExternalActive ? "是" : "否"));

            int externalError;
            bool hasExternal = HasConnectedExternalTarget(out externalError);
            builder.AppendLine("检测到外接屏：" + (hasExternal ? "是" : "否") +
                               (externalError != 0 ? "（查询错误：" + GetErrorText(externalError) + "）" : ""));
            if (status.ErrorCode != 0)
            {
                builder.AppendLine("查询错误：" + GetErrorText(status.ErrorCode));
            }

            builder.AppendLine("可用显示目标：");
            builder.Append(GetConnectedTargetSummary());
            builder.AppendLine("系统拓扑标志验证（不代表屏幕已连接）：");
            DisplayMode[] modes = new DisplayMode[]
            {
                DisplayMode.Internal,
                DisplayMode.External,
                DisplayMode.Extend,
                DisplayMode.Clone
            };

            foreach (DisplayMode mode in modes)
            {
                int error = ValidateTopology(mode);
                builder.AppendLine("  " + GetModeName(mode) + "：" +
                                   (error == 0 ? "支持" : "不支持（" + GetErrorText(error) + "）"));
            }

            return builder.ToString();
        }

        public static string GetErrorText(int code)
        {
            switch (code)
            {
                case 0:
                    return "成功";
                case 5:
                    return "拒绝访问";
                case 31:
                    return "系统无法应用该显示配置";
                case 50:
                    return "系统不支持该显示模式";
                case 87:
                    return "显示配置参数无效，通常表示未检测到对应屏幕";
                case 122:
                    return "显示配置缓冲区不足";
                default:
                    return "Windows 错误 " + code;
            }
        }

        private static List<DISPLAYCONFIG_PATH_INFO> QueryPaths(uint flags, out int error)
        {
            List<DISPLAYCONFIG_PATH_INFO> result = new List<DISPLAYCONFIG_PATH_INFO>();
            error = 0;

            for (int attempt = 0; attempt < 3; attempt++)
            {
                uint pathCount;
                uint modeCount;
                int queryError = GetDisplayConfigBufferSizes(flags, out pathCount, out modeCount);
                if (queryError != 0)
                {
                    error = queryError;
                    return result;
                }

                if (pathCount == 0)
                {
                    return result;
                }

                int pathSize = Marshal.SizeOf(typeof(DISPLAYCONFIG_PATH_INFO));
                // 官方结构大小为 64 字节，留出余量以避免不同系统上的对齐差异。
                int modeSize = 128;
                IntPtr pathBuffer = Marshal.AllocHGlobal((int)pathCount * pathSize);
                IntPtr modeBuffer = Marshal.AllocHGlobal((int)modeCount * modeSize);

                try
                {
                    queryError = QueryDisplayConfig(
                        flags,
                        ref pathCount,
                        pathBuffer,
                        ref modeCount,
                        modeBuffer,
                        IntPtr.Zero);

                    if (queryError == ERROR_INSUFFICIENT_BUFFER && attempt < 2)
                    {
                        continue;
                    }

                    if (queryError != 0)
                    {
                        error = queryError;
                        return result;
                    }

                    for (uint i = 0; i < pathCount; i++)
                    {
                        IntPtr item = new IntPtr(pathBuffer.ToInt64() + (long)i * pathSize);
                        result.Add((DISPLAYCONFIG_PATH_INFO)Marshal.PtrToStructure(
                            item,
                            typeof(DISPLAYCONFIG_PATH_INFO)));
                    }

                    return result;
                }
                finally
                {
                    Marshal.FreeHGlobal(pathBuffer);
                    Marshal.FreeHGlobal(modeBuffer);
                }
            }

            error = ERROR_INSUFFICIENT_BUFFER;
            return result;
        }

        private static int ApplyTopology(DisplayMode target)
        {
            uint flag;
            if (!TryGetTopologyFlag(target, out flag))
            {
                return ERROR_INVALID_PARAMETER;
            }

            return SetDisplayConfig(0, IntPtr.Zero, 0, IntPtr.Zero, SDC_APPLY | flag);
        }

        private static bool TryGetTopologyFlag(DisplayMode mode, out uint flag)
        {
            switch (mode)
            {
                case DisplayMode.Internal:
                    flag = SDC_TOPOLOGY_INTERNAL;
                    return true;
                case DisplayMode.External:
                    flag = SDC_TOPOLOGY_EXTERNAL;
                    return true;
                case DisplayMode.Extend:
                    flag = SDC_TOPOLOGY_EXTEND;
                    return true;
                case DisplayMode.Clone:
                    flag = SDC_TOPOLOGY_CLONE;
                    return true;
                default:
                    flag = 0;
                    return false;
            }
        }

        private static DisplayStatus WaitForMode(DisplayMode target, int timeoutMilliseconds)
        {
            Stopwatch stopwatch = Stopwatch.StartNew();
            DisplayStatus status = GetStatus();
            while (stopwatch.ElapsedMilliseconds < timeoutMilliseconds)
            {
                if (status.Mode == target)
                {
                    return status;
                }

                Thread.Sleep(250);
                status = GetStatus();
            }

            return status;
        }

        private static bool RunDisplaySwitch(DisplayMode target)
        {
            string argument = GetDisplaySwitchArgument(target);
            if (argument == null)
            {
                return false;
            }

            string executable = Path.Combine(Environment.SystemDirectory, "DisplaySwitch.exe");
            if (!File.Exists(executable))
            {
                AppLog.Info("DisplaySwitch.exe not found: " + executable);
                return false;
            }

            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = executable;
                startInfo.Arguments = argument;
                startInfo.UseShellExecute = false;
                startInfo.CreateNoWindow = true;
                startInfo.WindowStyle = ProcessWindowStyle.Hidden;

                using (Process process = Process.Start(startInfo))
                {
                    if (process != null)
                    {
                        process.WaitForExit(3000);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                AppLog.Error("DisplaySwitch fallback failed", ex);
                return false;
            }
        }

        private static string GetDisplaySwitchArgument(DisplayMode target)
        {
            switch (target)
            {
                case DisplayMode.Internal:
                    return "/internal";
                case DisplayMode.External:
                    return "/external";
                case DisplayMode.Extend:
                    return "/extend";
                case DisplayMode.Clone:
                    return "/clone";
                default:
                    return null;
            }
        }

        private static string SourceKey(DISPLAYCONFIG_PATH_SOURCE_INFO source)
        {
            return source.adapterId.LowPart.ToString("X8") + ":" +
                   source.adapterId.HighPart.ToString("X8") + ":" +
                   source.id.ToString("X8");
        }

        private static string TargetKey(DISPLAYCONFIG_PATH_TARGET_INFO target)
        {
            return target.adapterId.LowPart.ToString("X8") + ":" +
                   target.adapterId.HighPart.ToString("X8") + ":" +
                   target.id.ToString("X8");
        }
    }
}
