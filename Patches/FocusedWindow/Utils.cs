using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using XSOverlay.Keyboard.Input;

namespace xsoverlay_tweak.Patches.FocusedWindow
{
    internal static class Utils
    {
        private static readonly Type WindowsInputType = AccessTools.TypeByName("XSOverlay.Platform.Windows.WindowsInput");

        private static readonly Type KeyActionType = AccessTools.TypeByName("XSOverlay.Keyboard.Input.KeyAction");

        private static readonly object KeyActionRawDown = KeyActionType != null ? Enum.Parse(KeyActionType, "RawDown") : null;

        private static readonly object KeyActionUp = KeyActionType != null ? Enum.Parse(KeyActionType, "Up") : null;

        private static readonly MethodInfo PressKeyMethod = WindowsInputType != null ? AccessTools.Method(WindowsInputType, "PressKey", [typeof(int)]) : null;
        private static readonly MethodInfo KeyMethod = WindowsInputType != null && KeyActionType != null ? AccessTools.Method(WindowsInputType, "Key", [KeyActionType, typeof(int), typeof(int), typeof(char), typeof(uint)]) : null;

        #region Native Win32 API Imports
        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsHungAppWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr voidProcessId);

        [DllImport("user32.dll")]
        internal static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern nint GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref uint lpdwSize);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        internal static extern IntPtr GetShellWindow();

        [DllImport("kernel32.dll")]
        internal static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, uint processId);

        [DllImport("advapi32.dll", SetLastError = true)]
        internal static extern bool OpenProcessToken(IntPtr ProcessHandle, uint DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true)]
        internal static extern bool GetTokenInformation(IntPtr TokenHandle, int TokenInformationClass, IntPtr TokenInformation, uint TokenInformationLength, out uint ReturnLength);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        internal static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        internal static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        internal static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [StructLayout(LayoutKind.Sequential)]
        internal struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        internal struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        #endregion

        #region Constants and Delegates

        internal delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        internal sealed record WindowProcessItem(string ProcessName, string Title);

        internal const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        internal const uint WINEVENT_OUTOFCONTEXT = 0x0000;

        internal const int SW_MINIMIZE = 6;
        internal const int SW_RESTORE = 9;

        internal const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        internal const uint TOKEN_QUERY = 0x0008;
        internal const int TokenElevationType = 18;
        internal const int TokenElevationTypeFull = 2;

        internal const uint MONITOR_DEFAULTTONEAREST = 0x00000002;

        internal const uint WM_SYSCOMMAND = 0x0112;
        internal const int SC_TASKLIST = 0xF130;

        internal const int DWMWA_CLOAKED = 14;
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_APPWINDOW = 0x00040000L;

        #endregion

        private static object CreateWindowsInput()
        {
            if (WindowsInputType == null)
                return null;

            return Activator.CreateInstance(WindowsInputType);
        }

        private static bool TryPressKey(VirtualKeyCode key)
        {
            object instance = CreateWindowsInput();
            if (instance == null || PressKeyMethod == null)
                return false;

            PressKeyMethod.Invoke(instance, [(int)key]);
            return true;
        }

        private static bool SetKeyState(object inputInstance, VirtualKeyCode key, bool down)
        {
            object action = down ? KeyActionRawDown : KeyActionUp;
            if (action == null || KeyMethod == null)
                return false;

            KeyMethod.Invoke(inputInstance, [action, (int)key, 0, '\0', 0U]);
            return true;
        }

        private static bool TrySendChord(IReadOnlyList<VirtualKeyCode> keys)
        {
            if (keys.Count == 0)
                return false;

            object instance = CreateWindowsInput();
            if (instance == null)
                return false;

            for (int i = 0; i < keys.Count; i++)
            {
                if (!SetKeyState(instance, keys[i], true))
                {
                    for (int j = i - 1; j >= 0; j--)
                        SetKeyState(instance, keys[j], false);
                    return false;
                }
            }

            for (int i = keys.Count - 1; i >= 0; i--)
                SetKeyState(instance, keys[i], false);

            return true;
        }

        internal static bool IsHoveringCapture()
        {
            return false;
        }

        internal static bool IsInactiveContext(bool isEditModeEnabled)
        {
            return IsHoveringCapture() || isEditModeEnabled;
        }

        /// <summary>
        /// Checks if the currently executing application/mod has Administrator privileges.
        /// </summary>
        internal static bool IsXSOverlayElevated()
        {
            IntPtr myHwnd = Process.GetCurrentProcess().MainWindowHandle;

            if (myHwnd != IntPtr.Zero)
                return IsWindowElevated(myHwnd);

            return false;
        }

        internal static bool IsWindowElevated(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return false;

            // Allocate memory for the Process ID because of the specific P/Invoke signature provided
            IntPtr pidPtr = Marshal.AllocHGlobal(sizeof(uint));
            IntPtr hProcess = IntPtr.Zero;
            IntPtr hToken = IntPtr.Zero;
            IntPtr pElevationType = IntPtr.Zero;

            try
            {
                // Get the Process ID from the Window Handle
                GetWindowThreadProcessId(hWnd, pidPtr);
                uint processId = (uint)Marshal.ReadInt32(pidPtr);
                if (processId == 0)
                    return false;

                // Open the process with limited query rights
                hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
                if (hProcess == IntPtr.Zero)
                    return false;

                // Open the process's access token
                if (!OpenProcessToken(hProcess, TOKEN_QUERY, out hToken))
                    return true;

                // Query the TokenElevationType
                pElevationType = Marshal.AllocHGlobal(sizeof(int));
                if (GetTokenInformation(hToken, TokenElevationType, pElevationType, sizeof(int), out uint returnLength))
                {
                    int elevationType = Marshal.ReadInt32(pElevationType);

                    // TokenElevationTypeFull (2) means the process is running elevated (as Admin)
                    return elevationType == TokenElevationTypeFull;
                }
            }
            catch (Exception ex)
            {
                xsoverlay_tweak.Utils.Logger.Error($"Error checking window elevation: {ex.Message}");
            }
            finally
            {
                // Clean up all allocated unmanaged memory and handles
                if (pidPtr != IntPtr.Zero) Marshal.FreeHGlobal(pidPtr);
                if (pElevationType != IntPtr.Zero) Marshal.FreeHGlobal(pElevationType);
                if (hToken != IntPtr.Zero) CloseHandle(hToken);
                if (hProcess != IntPtr.Zero) CloseHandle(hProcess);
            }

            return false;
        }

        internal static bool IsWindowFullscreen(IntPtr hWnd)
        {
            // Failsafe checks: Ensure we aren't checking a null handle, the desktop itself, or the Windows shell
            if (hWnd == IntPtr.Zero || hWnd == GetDesktopWindow() || hWnd == GetShellWindow())
                return false;

            // Get the screen rectangle of the window
            if (!GetWindowRect(hWnd, out RECT windowRect))
                return false;

            // Find which monitor this window is currently occupying
            IntPtr hMonitor = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
            if (hMonitor == IntPtr.Zero)
                return false;

            // Get the bounds of that specific monitor
            MONITORINFO monitorInfo = new();
            monitorInfo.cbSize = Marshal.SizeOf(monitorInfo);

            if (GetMonitorInfo(hMonitor, ref monitorInfo))
                return (windowRect.Left <= monitorInfo.rcMonitor.Left &&
                        windowRect.Top <= monitorInfo.rcMonitor.Top &&
                        windowRect.Right >= monitorInfo.rcMonitor.Right &&
                        windowRect.Bottom >= monitorInfo.rcMonitor.Bottom);

            return false;
        }

        internal static void SendEscapeKey()
        {
            try
            {
                TryPressKey(VirtualKeyCode.ESCAPE);
            }
            catch (Exception ex)
            {
                xsoverlay_tweak.Utils.Logger.Error($"Error sending Escape key via WindowsInput: {ex.Message}");
            }
        }

        /// <summary>
        /// Safely forces background context execution and flashes Windows Task View.
        /// </summary>
        internal static async Task ShowWindowsTaskView()
        {
            IntPtr taskbarHandle = FindWindow("Shell_TrayWnd", null);

            await Task.Delay(100); // Wait for window process focus change

            if (taskbarHandle != IntPtr.Zero) // Focus Taskbar & Press Win + Tab
            {
                bool success = SetForegroundWindow(taskbarHandle);
                if (success)
                {
                    await Task.Delay(100); // Wait for Windows to update focus state

                    if (!TrySendWinTabChord())
                        ShellTaskView();
                }
                else
                    ShellTaskView();
            }
            else
                ShellTaskView();

            await Task.Delay(50); // Wait for focus change
        }

        private static bool TrySendWinTabChord()
        {
            try
            {
                return TrySendChord([VirtualKeyCode.LWIN, VirtualKeyCode.TAB]);
            }
            catch
            {
                return false;
            }
        }

        internal static void ShellTaskView()
        {
            using Process proc = Process.Start(new ProcessStartInfo
            {
                FileName = "shell:::{3080F90E-D7AD-11D9-BD98-0000947B0257}",
                UseShellExecute = true
            });
        }

        internal static void ShellStartMenu()
        {
            IntPtr progmanHandle = FindWindow("Progman", null);
            if (progmanHandle != IntPtr.Zero)
            {
                SendMessage(progmanHandle, WM_SYSCOMMAND, (IntPtr)SC_TASKLIST, IntPtr.Zero);
            }
        }

        internal static bool IsStartMenuOpen()
        {
            IntPtr startHwnd = FindWindow("Windows.UI.Core.CoreWindow", "Start");

            if (startHwnd == IntPtr.Zero)
                return false;

            int hResult = DwmGetWindowAttribute(startHwnd, DWMWA_CLOAKED, out int isCloaked, sizeof(int));
            if (hResult != 0)
                return false;

            return isCloaked == 0;
        }

        /// <summary>
        /// Detects if the Windows Task View (Win + Tab) is currently open on screen.
        /// </summary>
        internal static bool IsTaskViewOpen()
        {
            // Windows 10 Task View
            IntPtr taskViewHwnd = FindWindow("Windows.UI.Core.CoreWindow", "Task View");

            // Windows 11 Task View fallback
            if (taskViewHwnd == IntPtr.Zero)
                taskViewHwnd = FindWindow("XamlExplorerHostIslandWindow", "Task View");

            if (taskViewHwnd == IntPtr.Zero)
                return false;

            int hResult = DwmGetWindowAttribute(taskViewHwnd, DWMWA_CLOAKED, out int isCloaked, sizeof(int));
            if (hResult != 0)
                return false;

            return isCloaked == 0;
        }

        internal static string NormalizeProcessName(string processName)
        {
            if (string.IsNullOrWhiteSpace(processName))
                return string.Empty;

            string trimmed = processName.Trim();
            return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? trimmed[..^4]
                : trimmed;
        }

        internal static string GetWindowProcessName(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero)
                return string.Empty;

            GetWindowThreadProcessId(hWnd, out uint pid);
            if (pid == 0)
                return string.Empty;

            IntPtr hProcess = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProcess != IntPtr.Zero)
            {
                try
                {
                    uint size = 1024;
                    StringBuilder sb = new((int)size);
                    if (QueryFullProcessImageName(hProcess, 0, sb, ref size))
                        return NormalizeProcessName(Path.GetFileNameWithoutExtension(sb.ToString()));
                }
                finally
                {
                    CloseHandle(hProcess);
                }
            }

            try
            {
                using Process proc = Process.GetProcessById((int)pid);
                return NormalizeProcessName(proc.ProcessName);
            }
            catch
            {
                return string.Empty;
            }
        }

        internal static List<WindowProcessItem> GetWindowProcesses()
        {
            Dictionary<string, WindowProcessItem> byProcess = new(StringComparer.OrdinalIgnoreCase);
            IntPtr shellWnd = GetShellWindow();
            IntPtr desktopWnd = GetDesktopWindow();
            uint currentPid = (uint)Environment.ProcessId;

            EnumWindows((hWnd, _) =>
            {
                if (hWnd == IntPtr.Zero || hWnd == shellWnd || hWnd == desktopWnd || !IsWindowVisible(hWnd))
                    return true;

                long exStyle = GetWindowLongPtr(hWnd, GWL_EXSTYLE);
                if ((exStyle & WS_EX_TOOLWINDOW) != 0 && (exStyle & WS_EX_APPWINDOW) == 0)
                    return true;

                if (DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                    return true;

                int titleLen = GetWindowTextLength(hWnd);
                if (titleLen <= 0)
                    return true;

                GetWindowThreadProcessId(hWnd, out uint pid);
                if (pid == 0 || pid == currentPid)
                    return true;

                string processName = GetWindowProcessName(hWnd);
                if (string.IsNullOrEmpty(processName) || byProcess.ContainsKey(processName))
                    return true;

                StringBuilder titleSb = new(titleLen + 1);
                GetWindowText(hWnd, titleSb, titleSb.Capacity);
                string title = titleSb.ToString().Trim();
                if (string.IsNullOrEmpty(title))
                    return true;

                byProcess[processName] = new WindowProcessItem(processName, title);
                return true;
            }, IntPtr.Zero);

            List<WindowProcessItem> result = [.. byProcess.Values];
            result.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.ProcessName, b.ProcessName));
            return result;
        }
    }
}
