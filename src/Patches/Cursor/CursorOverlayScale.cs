using HarmonyLib;
using System;
using System.Numerics;
using XSOverlay.Graphics;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.XR;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Cursor
{
    [HarmonyPatch]
    internal class CursorOverlayScale
    {
        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "ScaleDesktopCursor")]
        [HarmonyPostfix]
        public static void ApplyCursorOverlayScaling(DesktopOverlay desktop, TrackedPose head, ref DesktopCursor? __result)
        {
            if (!IsEnabled() || __result == null || desktop == null || !head.Valid || desktop.FrameWidth <= 0 || desktop.FrameHeight <= 0)
                return;

            DesktopCursor cursorValue = __result.Value;

            float width = desktop.FrameWidth;
            float height = desktop.FrameHeight;
            float targetOverlayWidthInMeters = desktop.Placement.Width;

            float aspect = height / width;
            if (height > width)
                targetOverlayWidthInMeters *= aspect;

            Vector3 hitPoint = OverlayIntersection.Point(desktop.Placement, aspect, cursorValue.Position);
            float dist = Vector3.Distance(head.Transform.Translation, hitPoint);
            float widthInMeters = 0.016f * Math.Clamp(dist * 0.5f, 1f, 10f) * targetOverlayWidthInMeters;

            __result = new DesktopCursor?(new DesktopCursor(cursorValue.Image, cursorValue.Position, widthInMeters));
        }

        private static bool IsEnabled()
        {
            return XConfig.CursorOverlayScale.Value;
        }
    }
}
