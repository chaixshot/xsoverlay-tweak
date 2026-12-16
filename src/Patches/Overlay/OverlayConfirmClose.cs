using HarmonyLib;
using System;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Overlay
{
    [HarmonyPatch]
    internal class OverlayConfirmClose
    {
        private static long lastClickTick = 0;
        private static int clickCount = 0;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "DeleteSelected")]
        [HarmonyPrefix]
        public static bool TripleToDeleteWindowOverlay()
        {
            return CheckTripleClick();
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "ConfirmDeleteAll")]
        [HarmonyPrefix]
        public static bool TripleToDeleteAllWindowOverlay()
        {
            return CheckTripleClick();
        }

        private static bool CheckTripleClick()
        {
            if (!IsEnabled())
                return true;

            long now = Environment.TickCount64;
            float timeSinceLastClick = (now - lastClickTick) / 1000f;

            if (timeSinceLastClick <= 0.3f)
                clickCount++;
            else
                clickCount = 1;

            lastClickTick = now;

            if (clickCount >= 3)
            {
                clickCount = 0;
                lastClickTick = 0;
                return true;
            }

            return false;
        }

        private static bool IsEnabled()
        {
            return XConfig.OverlayConfirmClose.Value;
        }
    }
}
