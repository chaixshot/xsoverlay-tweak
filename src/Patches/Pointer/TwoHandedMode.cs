using HarmonyLib;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Patches.Cursor;

namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch]
    internal class TwoHandedMode
    {
        private class PointerData
        {
            public Vector3 LastRayHitPoint;
        }

        private static readonly ConditionalWeakTable<ControllerPointer, PointerData> PointerDictionary = [];
        private static readonly ConditionalWeakTable<IOverlayContent, ControllerPointer> ActiveBrowserPointers = [];
        private static readonly FieldInfo DesktopOwnerField = AccessTools.Field(typeof(ControllerPointer), "desktopOwner");

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPostfix]
        public static void MoveToTakeControl(object __instance, ControllerPointer pointer)
        {
            if (!IsEnabled() || __instance == null || pointer == null)
                return;

            IOverlayContent target = pointer.InteractionTarget ?? pointer.VisualTarget;
            if (target == null)
                return;

            if (target is DesktopOverlay)
            {
                if (DesktopOwnerField?.GetValue(pointer) is DesktopPointerOwnership owner)
                {
                    if (owner.Primary != pointer)
                    {
                        Vector3 hitPoint = pointer.VisualHit.Point;
                        PointerData data = PointerDictionary.GetOrCreateValue(pointer);

                        if (Vector3.Distance(hitPoint, data.LastRayHitPoint) > 0.01f)
                        {
                            data.LastRayHitPoint = hitPoint;
                            CursorJumpFix.SnapAndTransferOwnership(owner, pointer);
                        }
                    }
                }
            }
            else if (target is BrowserOverlay browser)
            {
                Vector3 hitPoint = pointer.VisualHit.Point;
                PointerData data = PointerDictionary.GetOrCreateValue(pointer);

                if (Vector3.Distance(hitPoint, data.LastRayHitPoint) > 0.01f)
                {
                    data.LastRayHitPoint = hitPoint;
                    ActiveBrowserPointers.AddOrUpdate(browser, pointer);
                }
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.DesktopPointerOwnership), "TakePress")]
        [HarmonyPrefix]
        public static bool ClickToBecomeActiveHandAndDoClick(DesktopPointerOwnership __instance, ControllerPointer hand, ref bool __result)
        {
            if (!IsEnabled())
                return true;

            CursorJumpFix.SnapAndTransferOwnership(__instance, hand);

            __result = true;
            return false;
        }

        [HarmonyPatch(typeof(ControllerPointer), "Deliver")]
        [HarmonyPrefix]
        public static void OnDeliverPrefix(ControllerPointer __instance)
        {
            if (!IsEnabled() || __instance == null)
                return;

            if ((__instance.InteractionTarget ?? __instance.VisualTarget) is BrowserOverlay browser)
                ActiveBrowserPointers.AddOrUpdate(browser, __instance);
        }

        [HarmonyPatch(typeof(ControllerPointer), "MoveHover")]
        [HarmonyPrefix]
        public static void SuppressInactiveBrowserHover(ControllerPointer __instance, IOverlayContent target, ref bool moveNative)
        {
            if (!IsEnabled() || __instance == null || target == null)
                return;

            if (target is BrowserOverlay browser)
            {
                if (ActiveBrowserPointers.TryGetValue(browser, out ControllerPointer activePointer) && activePointer != null && activePointer != __instance)
                    moveNative = false;
            }
        }

        public static bool IsEnabled()
        {
            return XConfig.TwoHandedMode.Value;
        }
    }
}
