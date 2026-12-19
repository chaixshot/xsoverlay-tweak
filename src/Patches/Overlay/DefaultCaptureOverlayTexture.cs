using HarmonyLib;
using System;
using System.Reflection;
using XSOverlay.Capture;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Platform;
using XSOverlay.XR;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Overlay
{
    [HarmonyPatch]
    internal class DefaultCaptureOverlayTexture
    {
        private static readonly FieldInfo SurfaceField = AccessTools.Field(typeof(DesktopOverlay), "surface");

        [HarmonyPatch(typeof(XSOverlay.Overlays.Content.Desktop.DesktopOverlay), MethodType.Constructor, [typeof(ICaptureStream), typeof(IXrSurface), typeof(IInputTarget), typeof(SurfacePlacement)])]
        [HarmonyPostfix]
        public static void SetWhiteTextureOnDesktopOverlayConstructor(DesktopOverlay __instance)
        {
            if (!IsEnabled())
                return;

            try
            {
                if (SurfaceField?.GetValue(__instance) is IXrSurface surface)
                {
                    int w = 512, h = 512;
                    byte[] whiteBytes = new byte[w * h * 4];
                    Array.Fill(whiteBytes, (byte)255);
                    surface.Present(w, h, whiteBytes);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed setting default capture overlay texture on constructor");
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.DefaultCaptureOverlayTexture.Value;
        }
    }
}
