using HarmonyLib;
using System;
using System.Threading;
using System.Threading.Tasks;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using static xsoverlay_tweak.Patches.FocusedWindow.Utils;

namespace xsoverlay_tweak.Patches.FocusedWindow
{
    [HarmonyPatch]
    internal class FocusWindowHang
    {
        private static IntPtr hookHandle;
        private static WinEventDelegate hookDelegate;
        private static CancellationTokenSource pollingCts; // Added to manage the background loop lifetime
        private static bool isInitialized;
        private static bool isEditModeEnabled;

        private static event Action<bool> OnFocusedWindowChanged;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "SetEditMode")]
        [HarmonyPostfix]
        public static void ListenForHangChanges(bool enabled)
        {
            isEditModeEnabled = enabled;
            EnsureInitialized();

            if (enabled && IsEnabled())
                DoTask();
        }

        private static void EnsureInitialized()
        {
            if (isInitialized)
                return;

            isInitialized = true;

            XConfig.FocusWindowHang.SettingChanged += (sender, args) =>
            {
                if (IsEnabled())
                    SetupHook();
                else
                    ShutdownHook();
            };

            OnFocusedWindowChanged += (isHanging) =>
            {
                if (isHanging)
                    DoTask();
            };

            if (IsEnabled())
                SetupHook();

            AppDomain.CurrentDomain.ProcessExit += (s, e) => ShutdownHook();
        }

        /// <summary>
        /// Centralized logic to strip input priority and invoke Task View if a window hangs
        /// </summary>
        private static async void DoTask()
        {
            if (IsInactiveContext(isEditModeEnabled))
            {
                bool confirmed = true;
                IntPtr hwnd = GetForegroundWindow();

                for (int i = 0; i < 3; i++) // Make sure the app is not just loading
                {
                    await Task.Delay(300);

                    if (!IsHungAppWindow(hwnd))
                    {
                        confirmed = false;
                        break;
                    }
                }

                if (confirmed)
                    if (hwnd == GetForegroundWindow()) // Make sure the window is still the same
                    {
                        switch (XConfig.FocusWindowElevated.Value)
                        {
                            case 1: // Task View
                                await ShowWindowsTaskView();

                                if (IsCurrentWindowHanging())
                                    ShellStartMenu();

                                break;
                            case 2: // Start menu
                                ShellStartMenu();

                                break;
                        }
                    }
            }
        }

        /// <summary>
        /// Background polling loop to catch windows that hang *while* already focused.
        /// </summary>
        private static async Task StartHangPolling(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(1000, token);

                    if (IsCurrentWindowHanging())
                    {
                        DoTask();
                        await Task.Delay(3000, token);
                    }
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Logger.Error($"Error in StartHangPolling: {ex.Message}");
                }
            }
        }

        private static bool IsCurrentWindowHanging()
        {
            IntPtr hwnd = GetForegroundWindow();
            return hwnd != IntPtr.Zero && IsHungAppWindow(hwnd);
        }

        private static void WinEventCallback(IntPtr hWinEventHook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (hwnd == IntPtr.Zero || idObject != 0)
                return;

            bool isHanging = IsHungAppWindow(hwnd);
            OnFocusedWindowChanged?.Invoke(isHanging);
        }

        private static void SetupHook()
        {
            if (hookHandle != IntPtr.Zero)
                return;

            // Start Hook
            hookDelegate = new WinEventDelegate(WinEventCallback);
            hookHandle = SetWinEventHook(
                EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, hookDelegate, 0, 0, WINEVENT_OUTOFCONTEXT
            );

            // Start Polling Loop
            pollingCts = new CancellationTokenSource();
            _ = StartHangPolling(pollingCts.Token);
        }

        private static void ShutdownHook()
        {
            // Stop Polling Loop
            if (pollingCts != null)
            {
                pollingCts.Cancel();
                pollingCts.Dispose();
                pollingCts = null;
            }

            // Stop Hook
            if (hookHandle == IntPtr.Zero)
                return;
            UnhookWinEvent(hookHandle);
            hookHandle = IntPtr.Zero;
            hookDelegate = null;
        }

        private static bool IsEnabled()
        {
            return XConfig.FocusWindowHang.Value != 0;
        }
    }
}
