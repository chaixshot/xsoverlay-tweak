using HarmonyLib;
using System;
using System.Reflection;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Haptic
{
    [HarmonyPatch]
    internal class OverlaySwapHaptic
    {
        private static readonly FieldInfo HeldField = AccessTools.Field(typeof(ControllerPointer), "held");

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "MoveHover")]
        [HarmonyPrefix]
        public static void PlayHapticOnOverlaySwap(ControllerPointer __instance, IOverlayContent target)
        {
            if (!IsEnabled())
                return;

            IOverlayContent previousHover = __instance.Hovered;
            if (previousHover != target)
            {
                bool isHeld = (HeldField?.GetValue(__instance) as bool?) ?? (__instance.InteractionTarget != null);

                if (!isHeld)
                {
                    float strength = Math.Clamp(XConfig.OverlaySwapHaptic.Value / 100f, 0f, 1f) * XSOverlayHelper.Settings.HapticsStrength;

                    if (__instance.ClickHapticDevice != null && __instance.ClickHapticDevice.Value > 0)
                        HapticFeedback.PulseDevice(XSOverlayHelper.Runtime, __instance.ClickHapticDevice.Value, 5000, strength);
                    else
                        HapticFeedback.Pulse(XSOverlayHelper.Runtime, __instance.Hand, 5000, strength);
                }
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.OverlaySwapHaptic.Value != 0;
        }
    }
}
