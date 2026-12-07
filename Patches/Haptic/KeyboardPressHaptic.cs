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

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "Deliver")]
        [HarmonyPrefix]
        public static void RecordClickingPointer(ControllerPointer __instance, string phase)
        {
            if (phase == "down" && __instance != null)
            {
                lastClickHand = __instance.Hand;
                lastClickDevice = __instance.ClickHapticDevice;
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Keyboard.Input.VirtualKeyboard), nameof(XSOverlay.Keyboard.Input.VirtualKeyboard.Send))]
        [HarmonyPostfix]
        public static async void PlayHapticOnKeyboardSend()
        {
            if (!IsEnabled())
                return;

            float strength = Math.Clamp(XConfig.KeyboardPressHaptic.Value / 100f, 0f, 1f) * XSOverlayHelper.Settings.HapticsStrength;

            TrackedRole hand = lastClickHand ?? ActiveHandMonitor.ActivePointer?.Hand ?? ActiveHandMonitor.ActiveHand;
            uint? device = lastClickDevice ?? ActiveHandMonitor.ActivePointer?.ClickHapticDevice;

            if (device != null && device.Value > 0)
                HapticFeedback.PulseDevice(XSOverlayHelper.Runtime, device.Value, 10000, strength);
            else
                HapticFeedback.Pulse(XSOverlayHelper.Runtime, hand, 10000, strength);
        }

        private static bool IsEnabled()
        {
            return XConfig.KeyboardPressHaptic.Value != 0;
        }
    }
}
