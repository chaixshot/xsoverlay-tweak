using HarmonyLib;
using XSOverlay.Overlays.Interaction;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch]
    internal class PointerScaleMultiply
    {
        [HarmonyPatch(typeof(PointerArtwork), "Update")]
        [HarmonyPrefix]
        public static void SetPointerScale(ref float scale)
        {
            if (!IsEnabled())
                return;

            float multiplier = XConfig.PointerScaleMultiply.Value / 100f;
            scale *= multiplier;
        }

        private static bool IsEnabled()
        {
            return XConfig.PointerScaleMultiply.Value > 0;
        }
    }
}
