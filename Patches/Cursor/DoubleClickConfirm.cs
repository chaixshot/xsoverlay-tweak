using HarmonyLib;
using System;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Cursor
{
    [HarmonyPatch]
    internal class DoubleClickConfirm
    {
        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;

        private static Vector2 lastDesktopCoordinates = Vector2.Zero;

        private static bool subscribed = false;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PrepareStartup")]
        [HarmonyPostfix]
        public static void Init()
        {
            if (subscribed)
                return;
            subscribed = true;

            Clicker.OnClick += (ControllerPointer instance, Vector2 desktopCoordinate, int button, bool holdingTouch, bool isDoubleClickWin, bool isDoubleClickXSO) =>
            {
                if (!IsEnabled())
                    return;

                if (isDoubleClickWin || isDoubleClickXSO)
                {
                    SetCursorPos((int)lastDesktopCoordinates.X, (int)lastDesktopCoordinates.Y);

                    if (!isDoubleClickWin)
                        ExtraDoubleClickAsync(instance, button, holdingTouch, lastDesktopCoordinates);
                }
                else if (!holdingTouch)
                    lastDesktopCoordinates = desktopCoordinate;
            };
        }

        private static async void ExtraDoubleClickAsync(ControllerPointer instance, int button, bool holdingTouch, Vector2 desktopCoord)
        {
            await Task.Delay(Clicker.WinDoubleClickTime);
            SetCursorPos((int)desktopCoord.X, (int)desktopCoord.Y);

            float strength = Math.Clamp(XConfig.DoubleClickHaptic.Value / 100f, 0f, 1f);
            HapticFeedback.Pulse(XSOverlayHelper.Runtime, instance.Hand, 3000, strength);

            if (!holdingTouch)
            {
                switch (button)
                {
                    case 0: // Left
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        break;
                    case 1: // Middle
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        break;
                    case 2: // Right
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        break;
                }
            }
            else
            {
                switch (button)
                {
                    case 0: // Left (Hold & Double Click)
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        break;
                    case 1: // Middle
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        break;
                    case 2: // Right
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        break;
                }
            }
        }

        public static bool IsEnabled()
        {
            return XConfig.DoubleClickConfirm.Value && XSOverlayHelper.Settings.InputMethod == 1;
        }
    }
}
