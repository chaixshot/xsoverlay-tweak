using HarmonyLib;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch]
    internal class PointerScaleMultiply
    {
        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.PointerArtwork), nameof(XSOverlay.Overlays.Interaction.PointerArtwork.Update))]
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
