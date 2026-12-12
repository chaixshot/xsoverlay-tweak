using HarmonyLib;
using System.Numerics;
using System.Reflection;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Interaction;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Patches.Mouse;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch]
    internal class InactivePointerColor
    {
        private static readonly PropertyInfo PointerAccentProp = AccessTools.Property(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "PointerAccent");
        private static readonly FastInvokeHandler GetPointerAccent = HarmonyLib.MethodInvoker.GetHandler(PointerAccentProp.GetGetMethod(true));
        private static readonly FastInvokeHandler SetPointerAccent = HarmonyLib.MethodInvoker.GetHandler(PointerAccentProp.GetSetMethod(true));

        private static Vector3 originalAccentColor;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPrefix]
        public static void SetPointerAndLaserAccentColor(object __instance, ControllerPointer pointer)
        {
            if (!IsEnabled() || pointer == null)
                return;

            originalAccentColor = (Vector3)GetPointerAccent(__instance);

            bool isActiveHand = ActiveHandMonitor.IsActiveHand(pointer);

            IOverlayContent target = pointer.Hovered ?? pointer.VisualTarget;
            bool isKeyboard = (target is BrowserOverlay browser && browser.IsKeyboard);

            Vector3 targetColor = originalAccentColor;

            if (isActiveHand || isKeyboard)
                targetColor = originalAccentColor; // Original
            else if (target != null && !target.InputBlocked)
                targetColor = new Vector3(1f, 0.1f, 0.1f); // Red

            if (PhysicalMouseDetector.IsPhysicalMovement && !isKeyboard)
                targetColor = new Vector3(0.5f, 0.5f, 0.5f); // Gray

            SetPointerAccent(__instance, targetColor);
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPostfix]
        public static void RestorePointerAccentColor(object __instance)
        {
            if (!IsEnabled())
                return;

            SetPointerAccent(__instance, originalAccentColor);
        }

        private static bool IsEnabled()
        {
            return XConfig.InactivePointerColor.Value && !XConfig.TwoHandedMode.Value;
        }
    }
}
