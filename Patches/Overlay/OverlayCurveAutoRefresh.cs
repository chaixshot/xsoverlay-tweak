using HarmonyLib;
using System;
using System.Collections;
using System.Numerics;
using System.Reflection;
using XSOverlay.Overlays.Content;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Overlay
{
    [HarmonyPatch]
    internal class OverlayCurveAutoRefresh
    {
        private static readonly FieldInfo DesktopsField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "desktops");
        private static PropertyInfo overlayPropCache;
        private static PropertyInfo OverlayProp(object obj) => overlayPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Overlay") : null);

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "InvalidateSettings")]
        [HarmonyPostfix]
        public static void RefreshDesktopOverlayCurvesOnSettingChange(object __instance, string name)
        {
            if (!IsEnabled())
                return;

            if (name == "OverlayCurveBias" || name == "CurvedOverlays")
            {
                TrackedPose headPose = XSOverlayHelper.Runtime.GetPose(TrackedRole.Head);
                Vector3 headPos = headPose.Valid ? headPose.Transform.Translation : Vector3.Zero;

                bool curved = XSOverlayHelper.Settings.CurvedOverlays;
                float bias = XSOverlayHelper.Settings.OverlayCurveBias;

                if (DesktopsField?.GetValue(__instance) is IDictionary desktops)
                {
                    foreach (DictionaryEntry entry in desktops)
                    {
                        object desktopWindow = entry.Value;
                        if (desktopWindow != null)
                        {
                            if (OverlayProp(desktopWindow)?.GetValue(desktopWindow) is IOverlayPresentation overlay && overlay is IOverlayContent content)
                            {
                                RefreshOverlayCurve(overlay, content, headPos, curved, bias);
                            }
                        }
                    }
                }

                Logger.Info($"Refreshed desktop overlay curves due to setting change '{name}' (bias: {bias}, curved: {curved})");
            }
        }

        private static void RefreshOverlayCurve(IOverlayPresentation overlay, IOverlayContent content, Vector3 headPos, bool curved, float bias)
        {
            SurfacePlacement placement = content.Placement;
            if (!placement.Visible)
                return;

            float newCurvature = 0f;
            if (curved)
            {
                Vector3 winPos = placement.Transform.Translation;
                float dist = Math.Max(0.0001f, Vector3.Distance(winPos, headPos));
                newCurvature = Math.Clamp(placement.Width / (dist * 8f * Math.Max(0.001f, bias)), 0f, 1f);
            }

            placement = placement with { Curvature = newCurvature };
            overlay.Place(placement);
        }

        private static bool IsEnabled()
        {
            return XConfig.OverlayCurveAutoRefresh.Value;
        }
    }
}
