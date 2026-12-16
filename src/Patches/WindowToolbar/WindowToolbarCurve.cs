using HarmonyLib;
using System;
using System.Numerics;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.XsoHelper;

namespace xsoverlay_tweak.Patches.WindowToolbar
{
    [HarmonyPatch]
    internal class WindowToolbarCurve
    {
        private static bool isPrepared = false;
        private static BrowserOverlay toolbarOverlay;

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "WindowToolbar", StringComparison.OrdinalIgnoreCase))
                    toolbarOverlay = overlay;
            };
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PlaceWindowAttachments")]
        [HarmonyPostfix]
        public static void ApplyToolbarCurve(object __instance)
        {
            if (!IsEnabled())
                return;

            BrowserOverlay toolbar = toolbarOverlay;
            if (toolbar == null || !toolbar.Placement.Visible)
                return;

            int frameWidth = toolbar.FrameWidth;

            var (nativeWidth, _) = WindowToolbarHelper.GetNativeDimensions();

            if (frameWidth <= nativeWidth)
                return;

            float scale = (float)frameWidth / (float)nativeWidth;

            try
            {
                SurfacePlacement currentPlacement = toolbar.Placement;
                float curvature = Math.Clamp(currentPlacement.Curvature * scale, 0f, 1f);

                if (Math.Abs(currentPlacement.Curvature - curvature) > 0.0001f)
                {
                    SurfacePlacement updatedPlacement = new(
                        currentPlacement.Transform,
                        currentPlacement.Width,
                        currentPlacement.Opacity,
                        curvature,
                        currentPlacement.Visible,
                        currentPlacement.Tint,
                        currentPlacement.OpaqueCapture,
                        currentPlacement.SortOrder,
                        currentPlacement.Parent,
                        currentPlacement.TexelAspect
                    );

                    toolbar.Place(updatedPlacement);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed applying WindowToolbar curve");
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.WindowToolbarCurve.Value;
        }
    }
}
