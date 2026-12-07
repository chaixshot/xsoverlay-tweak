using HarmonyLib;
using System.Diagnostics;
using System.Text.Json;
using XSOverlay.Keyboard.Input;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Keyboard
{
    [HarmonyPatch]
    internal class StutterSpamFix
    {
        private static long lastKeyboardEventTicks = 0;
        private static string lastKeyboardJson = "";

        [HarmonyPatch(typeof(XSOverlay.Keyboard.Input.VirtualKeyboard), nameof(XSOverlay.Keyboard.Input.VirtualKeyboard.Send))]
        [HarmonyPrefix]
        public static bool BlockStaleOrSpamKeyboardEvents(KeyboardEvent input)
        {
            if (!IsEnabled())
                return true;

            string json = JsonSerializer.Serialize(input);
            long now = Stopwatch.GetTimestamp();

            double eventElapsedMs = (now - lastKeyboardEventTicks) * 1000.0 / Stopwatch.Frequency;
            if (json == lastKeyboardJson && eventElapsedMs < 20.0)
                return false;

            lastKeyboardEventTicks = now;
            lastKeyboardJson = json;

            return true;
        }

        private static bool IsEnabled()
        {
            return XConfig.StutterSpamFix.Value;
        }
    }
}
