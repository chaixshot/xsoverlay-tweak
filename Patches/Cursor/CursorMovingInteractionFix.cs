using HarmonyLib;
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using XSOverlay.Platform.Windows;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Patches.Mouse;

namespace xsoverlay_tweak.Patches.Cursor
{
    [HarmonyPatch]
    internal class CursorMovingInteractionFix
    {
        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetCursorPos(int x, int y);

        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private static long lastTriggerTime;
        private static int lastX;
        private static int lastY;

        [HarmonyPatch(typeof(ControllerPointer), "MoveHover")]
        [HarmonyPrefix]
        public static void DismissHover(ControllerPointer __instance, IOverlayContent target)
        {
            if (!IsEnabled())
                return;

            IOverlayContent previousOverlay = __instance.Hovered;
            if (previousOverlay is DesktopOverlay && previousOverlay != target)
            {
                SetCursorPos(0, 0);
                mouse_event(MOUSEEVENTF_MOVE, 1, 1, 0, 0);

                SetCursorPos(lastX, lastY);
            }
        }

        [HarmonyPatch(typeof(DesktopMouseControl), "Moved")]
        [HarmonyPostfix]
        public static void SetCursorPosition(Point point)
        {
            if (!IsEnabled())
                return;

            long now = Environment.TickCount64;
            if (now - lastTriggerTime >= 50) // ~20 FPS (50ms)
            {
                if (Math.Abs(point.X - lastX) > 20 || Math.Abs(point.Y - lastY) > 20)
                {
                    lastTriggerTime = now;
                    mouse_event(MOUSEEVENTF_MOVE, 1, 1, 0, 0);
                    SetCursorPos(point.X, point.Y);

                    lastX = point.X;
                    lastY = point.Y;
                }
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.CursorMovingInteractionFix.Value && !PhysicalMouseDetector.IsPhysicalMovement;
        }
    }
}
