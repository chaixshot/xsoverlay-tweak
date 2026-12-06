using HarmonyLib;
using System;
using System.Collections;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Haptic
{
    [HarmonyPatch]
    internal class GrabHaptic
    {
        private static bool wasHeldByPointerHand;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "MoveWindow")]
        [HarmonyPrefix]
        public static void RecordWindowHeldStateBeforeMove(ControllerPointer pointer, IDictionary ___heldWindows)
        {
            wasHeldByPointerHand = false;
            wasHeldByPointerHand = ___heldWindows.Contains(pointer.Hand);
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "MoveWindow")]
        [HarmonyPostfix]
        public static void TriggerHapticOnWindowGrabOrDrop(ControllerPointer pointer, IDictionary ___heldWindows)
        {
            if (!IsEnabled())
                return;

            bool isHeld = ___heldWindows.Contains(pointer.Hand);

            float strengthMultiplier = Math.Clamp(XConfig.GrabHaptic.Value / 100f, 0f, 1f);

            if (!wasHeldByPointerHand && isHeld)
            {
                // Just Grabbed -> Grab Haptic Pulse
                HapticFeedback.Pulse(XSOverlayHelper.Runtime, pointer.Hand, 7000, strengthMultiplier);
            }
            else if (wasHeldByPointerHand && !isHeld)
            {
                // Just Dropped -> Drop Haptic Pulse
                HapticFeedback.Pulse(XSOverlayHelper.Runtime, pointer.Hand, 4000, strengthMultiplier);
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.GrabHaptic.Value != 0;
        }
    }
}
