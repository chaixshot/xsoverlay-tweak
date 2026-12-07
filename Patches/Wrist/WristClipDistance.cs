using HarmonyLib;
using System;
using System.Numerics;
using XSOverlay.Overlays.Content.Wrist;
using XSOverlay.XR;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Wrist
{
    [HarmonyPatch(typeof(XSOverlay.Overlays.Content.Wrist.WristPlacement))]
    internal class WristClipDistance
    {
        private const float CentimetersToMeters = 0.01f;

        [HarmonyPatch("Sample")]
        [HarmonyPrefix]
        public static void ClipWristByMaxDistance(SurfacePlacement previous, ref WristSettings settings, TrackedPose hand, TrackedPose head)
        {
            if (!IsEnabled() || !head.Valid)
                return;

            float maxDistanceMeters = Math.Max(0f, XConfig.WristClipDistance.Value) * CentimetersToMeters;
            Vector3 headPos = head.Transform.Translation;
            Vector3 wristPos = hand.Valid ? hand.Transform.Translation : previous.Transform.Translation;

            if (Vector3.Distance(headPos, wristPos) >= maxDistanceMeters)
            {
                // Setting ClipAngle to 0 forces WristPlacement.Sample to treat the wrist as clipped and fade out.
                settings = settings with { ClipAngle = 0 };
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.WristClipDistance.Value > 0f;
        }
    }
}