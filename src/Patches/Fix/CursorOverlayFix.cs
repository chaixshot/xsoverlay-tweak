using HarmonyLib;
using System;
using System.Numerics;
using XSOverlay.Graphics;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.XR;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Fix
{
    [HarmonyPatch]
    internal class CursorOverlayFix
    {
        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "ScaleDesktopCursor")]
        [HarmonyPostfix]
        public static void ApplyCursorOverlayScaling(DesktopOverlay desktop, TrackedPose head, ref DesktopCursor? __result)
        {
            if (__result == null || desktop == null || !head.Valid || desktop.FrameWidth <= 0 || desktop.FrameHeight <= 0)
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
            float pointerScaleMult = XConfig.PointerScaleMultiply.Value / 100f;
            float widthInMeters = 0.012f * Math.Clamp(dist * 0.5f, 1f, 10f) * targetOverlayWidthInMeters * pointerScaleMult;

            __result = new DesktopCursor?(new DesktopCursor(cursorValue.Image, cursorValue.Position, widthInMeters));
        }
    }
}
