using HarmonyLib;
using System;
using xsoverlay_tweak.Config;
using static xsoverlay_tweak.Patches.FocusedWindow.Utils;

namespace xsoverlay_tweak.Patches.FocusedWindow
{
    [HarmonyPatch]
    internal class FocusWindowElevated
    {
        private static bool isPrepared = false;

        private static IntPtr hookHandle;
        private static WinEventDelegate hookDelegate;
        private static bool isEditModeEnabled;

        private static event Action<bool> OnFocusedWindowChanged;

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            if (IsXSOverlayElevated())
                return;

            XConfig.FocusWindowElevated.SettingChanged += (sender, args) =>
            {
                if (IsEnabled())
                    SetupHook();
                else
                    ShutdownHook();
            };

            OnFocusedWindowChanged += async (isElevated) =>
            {
                if (isElevated)
                    DoTask();
            };

            if (IsEnabled())
                SetupHook();

            AppDomain.CurrentDomain.ProcessExit += (s, e) => ShutdownHook();
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "SetEditMode")]
        [HarmonyPostfix]
        public static void ListenForConfigChange(bool enabled)
        {
            if (IsXSOverlayElevated())
                return;

            isEditModeEnabled = enabled;

            if (enabled && IsEnabled() && IsCurrentWindowElevated())
                DoTask();
        }

        private static async void DoTask()
        {
            if (IsInactiveContext(isEditModeEnabled))
            {
                switch (XConfig.FocusWindowElevated.Value)
                {
                    case 1: // Task View
                        await ShowWindowsTaskView();

                        if (IsCurrentWindowElevated())
                            ShellStartMenu();

                        break;
                    case 2: // Start menu
                        ShellStartMenu();

                        break;
                }
            }
        }

        private static bool IsCurrentWindowElevated()
        {
            IntPtr hwnd = GetForegroundWindow();
            return hwnd != IntPtr.Zero && IsWindowElevated(hwnd);
        }

        private static void WinEventCallback(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (hwnd == IntPtr.Zero || idObject != 0)
                return; // 0 == OBJID_WINDOW

            bool isElevated = IsWindowElevated(hwnd);
            OnFocusedWindowChanged?.Invoke(isElevated);
        }

        private static void SetupHook()
        {
            if (hookHandle != IntPtr.Zero)
                return;

            hookDelegate = new WinEventDelegate(WinEventCallback);
            hookHandle = SetWinEventHook(
                EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, hookDelegate, 0, 0, WINEVENT_OUTOFCONTEXT
            );
        }

        private static void ShutdownHook()
        {
            if (hookHandle == IntPtr.Zero)
                return;

            UnhookWinEvent(hookHandle);
            hookHandle = IntPtr.Zero;
            hookDelegate = null;
        }

        private static bool IsEnabled()
        {
            return XConfig.FocusWindowElevated.Value != 0;
        }
    }
}
