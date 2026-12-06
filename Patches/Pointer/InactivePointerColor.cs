using HarmonyLib;
using System.Numerics;
using System.Reflection;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Patches.Mouse;

namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch]
    internal class InactivePointerColor
    {
        private static readonly PropertyInfo PointerAccentProp = AccessTools.Property(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "PointerAccent");

        private static Vector3 originalAccentColor;
        private static TrackedRole lastActiveRole = TrackedRole.RightHand;

        [HarmonyPatch(typeof(ControllerPointer), "Update")]
        [HarmonyPrefix]
        public static void TrackTriggerPress(ControllerPointer __instance, IXrRuntime runtime, bool unified)
        {
            string actionName = (__instance.Hand == TrackedRole.LeftHand) ? "/actions/xsoverlay/in/TriggerDepthLeft" : "/actions/xsoverlay/in/TriggerDepthRight";
            ActionValue triggerAction = runtime.GetAction(actionName, unified ? null : new TrackedRole?(__instance.Hand));

            if (triggerAction.Active && triggerAction.Value.X > 0.3f)
                lastActiveRole = __instance.Hand;
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPrefix]
        public static void SetPointerAndLaserAccentColor(object __instance, ControllerPointer pointer)
        {
            if (!IsEnabled())
                return;

            originalAccentColor = (Vector3)PointerAccentProp.GetValue(__instance);

            bool isActiveHand = (lastActiveRole == pointer.Hand);

            IOverlayContent target = pointer.Hovered ?? pointer.VisualTarget;
            bool isKeyboard = (target is BrowserOverlay browser && browser.IsKeyboard);

            Vector3 targetColor = originalAccentColor;

            if (isActiveHand || isKeyboard)
                targetColor = originalAccentColor; // Original
            else if (target != null && !target.InputBlocked)
                targetColor = new Vector3(1f, 0.1f, 0.1f); // Red

            if (PhysicalMouseDetector.IsPhysicalMovement && !isKeyboard)
                targetColor = new Vector3(0.5f, 0.5f, 0.5f); // Gray

            PointerAccentProp.SetValue(__instance, targetColor);
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPostfix]
        public static void RestorePointerAccentColor(object __instance)
        {
            if (!IsEnabled())
                return;

            PointerAccentProp.SetValue(__instance, originalAccentColor);
        }

        private static bool IsEnabled()
        {
            return XConfig.InactivePointerColor.Value;
        }
    }
}
