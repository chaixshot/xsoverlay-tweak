using HarmonyLib;
using System;
using XSOverlay.Keyboard.Input;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Haptic
{
    [HarmonyPatch]
    internal class KeyboardPressHaptic
    {
        private static TrackedRole? lastClickHand;
        private static uint? lastClickDevice;

        [HarmonyPatch(typeof(ControllerPointer), "Deliver")]
        [HarmonyPrefix]
        public static void RecordClickingPointer(ControllerPointer __instance, string phase)
        {
            if (phase == "down" && __instance != null)
            {
                lastClickHand = __instance.Hand;
                lastClickDevice = __instance.ClickHapticDevice;
            }
        }

        [HarmonyPatch(typeof(VirtualKeyboard), nameof(VirtualKeyboard.Send))]
        [HarmonyPostfix]
        public static async void PlayHapticOnKeyboardSendAsync()
        {
            if (!IsEnabled())
                return;

            float strength = Math.Clamp(XConfig.KeyboardPressHaptic.Value / 100f, 0f, 1f) * XSOverlayHelper.Settings.HapticsStrength;

            if (lastClickDevice != null && lastClickDevice.Value > 0)
                HapticFeedback.PulseDevice(XSOverlayHelper.Runtime, lastClickDevice.Value, 10000, strength);
            else if (lastClickHand != null)
                HapticFeedback.Pulse(XSOverlayHelper.Runtime, lastClickHand.Value, 10000, strength);
        }

        private static bool IsEnabled()
        {
            return XConfig.KeyboardPressHaptic.Value != 0;
        }
    }
}
