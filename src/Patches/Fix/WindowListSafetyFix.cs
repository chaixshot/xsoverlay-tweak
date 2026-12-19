using HarmonyLib;
using System;
using System.Collections.Generic;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Fix
{
    [HarmonyPatch]
    internal class WindowListSafetyFix
    {
        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "WindowList")]
        [HarmonyFinalizer]
        public static Exception SuppressWindowListComException(Exception __exception, ref object __result)
        {
            if (!IsEnabled())
                return __exception;

            if (__exception != null)
            {
                Logger.Error(__exception, "Suppressed Windows capture COMException in WindowList().");
                __result = new Dictionary<int, object>();
                return null;
            }
            return null;
        }

        public static bool IsEnabled()
        {
            return XConfig.WindowListSafety.Value;
        }
    }
}
