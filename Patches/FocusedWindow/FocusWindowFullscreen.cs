using HarmonyLib;
using System;
using System.Threading.Tasks;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;
using static xsoverlay_tweak.Patches.FocusedWindow.Utils;

namespace xsoverlay_tweak.Patches.FocusedWindow
{
    [HarmonyPatch]
    internal class FocusWindowFullscreen
    {
        private static bool isPrepared = false;

        private static IntPtr lastWindow = IntPtr.Zero; // Keeps track of the window we minimized so we can bring it back

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            XSOverlayHelper.OnToggleLayoutMode += (enabled) =>
            {
                if (!IsEnabled())
                    return;

                if (enabled)
                {
                    IntPtr hwnd = GetForegroundWindow();

                    if (hwnd != IntPtr.Zero && IsWindowFullscreen(hwnd) && !IsProcessExcluded(hwnd))
                    {
                        lastWindow = hwnd;
                        DoTask(hwnd);
                    }
                }
                else if (lastWindow != IntPtr.Zero) // Edit mode toggle off
                    RestoreAfterEditMode();
            };

            CustomAPI.OnCommandReceived += (instance, message, command, jsonData) =>
            {
                if (!IsEnabled())
                    return;

                if (string.Equals(command, "tweak_requestwindowprocesses", StringComparison.OrdinalIgnoreCase))
                {
                    string sender = CustomAPI.SenderProp(message)?.GetValue(message) as string;
                    if (!string.IsNullOrEmpty(sender))
                        CustomAPI.ReplyMethod(instance)?.Invoke(instance, [sender, "Tweak_WindowProcesses", GetWindowProcesses(), null, null]);
                }
            };
        }

        private static async void RestoreAfterEditMode()
        {
            try
            {
                switch (XConfig.FocusWindowFullscreen.Value)
                {
                    case 1: // Close Task View
                        if (IsTaskViewOpen())
                        {
                            SendEscapeKey();
                            await Task.Delay(300);
                        }
                        SetForegroundWindow(lastWindow);

                        break;
                    case 2: // Close Start Menu
                        if (IsStartMenuOpen())
                        {
                            SendEscapeKey();
                            await Task.Delay(300);
                        }
                        SetForegroundWindow(lastWindow);

                        break;
                    case 3: // Restore from minimze
                        ShowWindow(lastWindow, SW_RESTORE);

                        break;
                }
            }
            finally
            {
                lastWindow = IntPtr.Zero;
            }
        }

        private static async void DoTask(IntPtr hwnd)
        {
            switch (XConfig.FocusWindowFullscreen.Value)
            {
                case 1: // Task View
                    await ShowWindowsTaskView();

                    if (IsWindowFullscreen(hwnd))
                        ShellStartMenu();

                    break;
                case 2: // Start menu
                    ShellStartMenu();

                    break;
                case 3: // Minimize
                    ShowWindow(hwnd, SW_MINIMIZE);

                    break;
            }
        }

        private static bool IsProcessExcluded(IntPtr hwnd)
        {
            var excludes = XConfig.FocusWindowFullscreenExcludes.Value;
            if (excludes == null || excludes.Count == 0)
                return false;

            string processName = GetWindowProcessName(hwnd);
            if (string.IsNullOrEmpty(processName))
                return false;

            foreach (var item in excludes)
            {
                if (item != null && string.Equals(NormalizeProcessName(item.ProcessName), processName, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static bool IsEnabled()
        {
            return XConfig.FocusWindowFullscreen.Value != 0;
        }
    }
}
