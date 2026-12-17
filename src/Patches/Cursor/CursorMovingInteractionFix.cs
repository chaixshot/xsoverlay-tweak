using HarmonyLib;
using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using XSOverlay.Platform.Windows;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Patches.Mouse;
using xsoverlay_tweak.Utils.XsoHelper;

namespace xsoverlay_tweak.Patches.Cursor
{
    [HarmonyPatch]
    internal class CursorMovingInteractionFix
    {
        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);

        private const uint MOUSEEVENTF_MOVE = 0x0001;
        private static readonly FieldInfo PositionField = AccessTools.Field(typeof(DesktopMouseControl), "position");
        private static readonly FieldInfo HardwareAnchorField = AccessTools.Field(typeof(DesktopMouseControl), "hardwareAnchor");

        private static long lastTriggerTime;
        private static int lastX;
        private static int lastY;

        [HarmonyPatch(typeof(XSOverlay.Platform.Windows.DesktopMouseControl), "Moved")]
        [HarmonyPostfix]
        public static void CursorMoveWithEvent(DesktopMouseControl __instance, Point point)
        {
            if (!IsEnabled())
                return;

            long now = Environment.TickCount64;
            if (now - lastTriggerTime >= 100) // ~10 FPS
            {
                if (Math.Abs(point.X - lastX) > 10 || Math.Abs(point.Y - lastY) > 10)
                {
                    lastTriggerTime = now;
                    mouse_event(MOUSEEVENTF_MOVE, 1, 1, 0, 0);

                    // Sync internal position and clear hardware anchor to prevent DesktopMouseControl.ShouldMove from triggering hardware takeover and throttling overlay cursor to 20 FPS
                    PositionField?.SetValue(__instance, new Point(point.X + 1, point.Y + 1));
                    HardwareAnchorField?.SetValue(__instance, null);

                    lastX = point.X;
                    lastY = point.Y;
                }
            }
        }

        private static readonly FieldInfo HeldField = AccessTools.Field(typeof(ControllerPointer), "held");

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "MoveHover")]
        [HarmonyPrefix]
        public static async void UnHoverDesktopDismissEvent(ControllerPointer __instance, IOverlayContent target)
        {
            if (!IsEnabled() || __instance != ActiveHandMonitor.ActivePointer)
                return;

            IOverlayContent previousOverlay = __instance.Hovered;
            if (previousOverlay is DesktopOverlay && previousOverlay != target)
            {
                bool isHeld = (HeldField?.GetValue(__instance) as bool?) ?? (__instance.InteractionTarget != null);
                if (!isHeld)
                {
                    if (previousOverlay.Input is XSOverlay.Platform.IDesktopMouseTarget desktopMouse)
                    {
                        desktopMouse.DesktopMouse(XSOverlay.Platform.MouseAction.Move, 0, 0, XSOverlay.Platform.MouseButton.Left);
                        mouse_event(MOUSEEVENTF_MOVE, 1, 1, 0, 0);

                        await Task.Delay(100);

                        desktopMouse.DesktopMouse(XSOverlay.Platform.MouseAction.Move, lastX, lastY, XSOverlay.Platform.MouseButton.Left);
                    }
                }
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.CursorMovingInteractionFix.Value && !PhysicalMouseDetector.IsPhysicalMovement;
        }
    }
}
