using HarmonyLib;
using System;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Wrist
{
    [HarmonyPatch]
    internal class DashboardWrist
    {
        [HarmonyPatch("XSOverlay.App.HostCommands", "Reply")]
        [HarmonyPrefix]
        public static void BypassDashboardStateReply(string command, ref object body)
        {
            if (!IsEnabled())
                return;

            if (string.Equals(command, "UpdateDashboardState", StringComparison.OrdinalIgnoreCase))
                body = new { visible = false };
        }

        private static bool IsEnabled()
        {
            return XConfig.DashboardWrist.Value;
        }
    }
}
