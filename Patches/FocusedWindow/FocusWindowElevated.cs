using HarmonyLib;
using System;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;
using static xsoverlay_tweak.Patches.FocusedWindow.Utils;

namespace xsoverlay_tweak.Patches.FocusedWindow
{
    [HarmonyPatch]
    internal class FocusWindowElevated
    {
        private static bool isPrepared = false;

        private static IntPtr hookHandle;
        private static WinEventDelegate hookDelegate;
        private static bool isLayoutEnabled;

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

            XSOverlayHelper.OnToggleLayoutMode += (enabled) =>
            {
                if (IsXSOverlayElevated())
                    return;

                isLayoutEnabled = enabled;

                if (enabled && IsEnabled() && IsCurrentWindowElevated())
                    DoTask();
            };

            if (IsEnabled())
                SetupHook();

            AppDomain.CurrentDomain.ProcessExit += (s, e) => ShutdownHook();
        }

        private static async void DoTask()
        {
            if (IsInactiveContext(isLayoutEnabled))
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
