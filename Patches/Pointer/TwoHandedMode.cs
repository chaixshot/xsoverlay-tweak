using HarmonyLib;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Patches.Fix;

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
        private static readonly FieldInfo DesktopOwnerField = AccessTools.Field(typeof(ControllerPointer), "desktopOwner");

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPostfix]
        public static void MoveToTakeControl(object __instance, ControllerPointer pointer)
        {
            if (!IsEnabled() || __instance == null || pointer == null)
                return;

            if (pointer.InteractionTarget is DesktopOverlay || pointer.VisualTarget is DesktopOverlay)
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
                            CursorJump.SnapAndTransferOwnership(owner, pointer);
                        }
                    }
                }
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.DesktopPointerOwnership), "TakePress")]
        [HarmonyPrefix]
        public static bool ClickToBecomeActiveHandAndDoClick(DesktopPointerOwnership __instance, ControllerPointer hand, ref bool __result)
        {
            if (!IsEnabled())
                return true;

            CursorJump.SnapAndTransferOwnership(__instance, hand);

            __result = true;
            return false;
        }

        public static bool IsEnabled()
        {
            return XConfig.TwoHandedMode.Value;
        }
    }
}
