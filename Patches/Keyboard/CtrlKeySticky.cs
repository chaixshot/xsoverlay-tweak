using HarmonyLib;
using System.Collections.Generic;
using XSOverlay.Keyboard.Layouts;
using XSOverlay.Platform.Windows.Keyboard;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Keyboard
{
    [HarmonyPatch]
    internal class CtrlKeySticky
    {
        [HarmonyPatch(typeof(XSOverlay.Platform.Windows.Keyboard.WindowsKeyboardLayout), nameof(XSOverlay.Platform.Windows.Keyboard.WindowsKeyboardLayout.GetKeyboardLayoutInfo), [typeof(string), typeof(int), typeof(bool), typeof(nint)])]
        [HarmonyPostfix]
        public static void MakeControlKeyDoubleTappableOnLayoutInfo(KeyboardApiObject __result)
        {
            SetCtrlDoubleTappable(__result);
        }

        private static void SetCtrlDoubleTappable(KeyboardApiObject apiObj)
        {
            bool enable = IsEnabled();
            ProcessKeyGroup(apiObj.mainKeys, enable);
            ProcessKeyGroup(apiObj.navigationKeys, enable);
            ProcessKeyGroup(apiObj.minimalNavigationKeys, enable);
            ProcessKeyGroup(apiObj.numpadKeys, enable);
        }

        private static void ProcessKeyGroup(List<List<KeyboardKey>> group, bool enable)
        {
            if (group == null)
                return;

            foreach (List<KeyboardKey> row in group)
            {
                if (row == null)
                    continue;

                foreach (KeyboardKey key in row)
                {
                    if (key != null && IsControlKey(key.keycode))
                        key.isDoubleTappable = enable;
                }
            }
        }

        private static bool IsControlKey(string keycode)
        {
            if (string.IsNullOrEmpty(keycode))
                return false;

            string upper = keycode.ToUpperInvariant();
            return upper == "LCONTROL" || upper == "RCONTROL" || upper == "CONTROL" || upper == "CTRL";
        }

        private static bool IsEnabled()
        {
            return XConfig.CtrlKeySticky.Value;
        }
    }
}
