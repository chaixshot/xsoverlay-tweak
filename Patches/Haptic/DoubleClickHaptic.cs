using HarmonyLib;
using System;
using System.Numerics;
using System.Threading.Tasks;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Haptic
{
    [HarmonyPatch]
    internal class DoubleClickHaptic
    {
        private static bool subscribed = false;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PrepareStartup")]
        [HarmonyPostfix]
        public static void Init()
        {
            if (subscribed)
                return;
            subscribed = true;

            Clicker.OnClick += async (ControllerPointer instance, Vector2 desktopCoordinate, int button, bool holdingTouch, bool isDoubleClickWin, bool isDoubleClickXSO) =>
            {
                if (!IsEnabled())
                    return;

                if (isDoubleClickWin || isDoubleClickXSO)
                {
                    await Task.Delay(10);

                    float strength = Math.Clamp(XConfig.DoubleClickHaptic.Value / 100f, 0f, 1f);
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, instance.Hand, 5000, strength);
                }
            };
        }

        private static bool IsEnabled()
        {
            return XConfig.DoubleClickHaptic.Value != 0;
        }
    }
}
