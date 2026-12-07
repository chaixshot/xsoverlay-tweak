using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using XSOverlay.Keyboard.Input;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Haptic
{
    [HarmonyPatch]
    internal class StickyKeyHaptic
    {
        private static TrackedRole? lastClickHand;
        private static uint? lastClickDevice;
        private static bool wasHeld;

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
        [HarmonyPrefix]
        public static void RecordKeyHeldStateBeforeSend(KeyboardEvent input, HashSet<VirtualKeyCode> ___held)
        {
            wasHeld = false;

            if (input.Value != null && input.Value.Length > 0 && Enum.TryParse<VirtualKeyCode>(input.Value[0], true, out VirtualKeyCode vk))
                wasHeld = ___held.Contains(vk);
        }

        [HarmonyPatch(typeof(XSOverlay.Keyboard.Input.VirtualKeyboard), nameof(XSOverlay.Keyboard.Input.VirtualKeyboard.Send))]
        [HarmonyPostfix]
        public static async void TriggerHapticWhenKeyEntersHeldState(KeyboardEvent input, HashSet<VirtualKeyCode> ___held)
        {
            if (!IsEnabled())
                return;

            if (input.Value != null && input.Value.Length > 0 && Enum.TryParse<VirtualKeyCode>(input.Value[0], true, out VirtualKeyCode vk))
            {
                bool isHeld = ___held.Contains(vk);

                // Trigger haptic ONLY when the key ENTERS key-holding state / sticky lock (!wasHeld && isHeld)
                if (!wasHeld && isHeld)
                {
                    TrackedRole hand = lastClickHand ?? ActiveHandMonitor.ActivePointer?.Hand ?? ActiveHandMonitor.ActiveHand;
                    uint? device = lastClickDevice ?? ActiveHandMonitor.ActivePointer?.ClickHapticDevice;

                    if (device != null && device.Value > 0)
                    {
                        await Task.Delay(30);
                        HapticFeedback.PulseDevice(XSOverlayHelper.Runtime, device.Value, 10000, 1.0f);
                    }
                    else
                    {
                        await Task.Delay(30);
                        HapticFeedback.Pulse(XSOverlayHelper.Runtime, hand, 10000, 1.0f);
                    }
                }
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.StickyKeyHaptic.Value;
        }
    }
}
