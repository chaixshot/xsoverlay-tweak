using HarmonyLib;
using System;
using System.Reflection;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;

namespace xsoverlay_tweak.Utils.EventBridge
{
    [HarmonyPatch]
    public class ActiveHandMonitor
    {
        private static readonly FieldInfo DesktopOwnerField = AccessTools.Field(typeof(ControllerPointer), "desktopOwner");

        public static TrackedRole ActiveHand { get; private set; } = TrackedRole.RightHand;
        public static ControllerPointer ActivePointer { get; private set; }

        public static event Action<TrackedRole> ActiveHandChanged;

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "Update")]
        [HarmonyPrefix]
        public static void MonitorActiveHand(ControllerPointer __instance, IXrRuntime runtime, bool unified)
        {
            if (__instance == null)
                return;

            TrackedRole newRole = ActiveHand;
            ControllerPointer newPointer = ActivePointer;

            if (DesktopOwnerField?.GetValue(__instance) is DesktopPointerOwnership owner && owner.Primary != null)
            {
                newPointer = owner.Primary;
                newRole = owner.Primary.Hand;
            }
            else
            {
                string actionName = (__instance.Hand == TrackedRole.LeftHand) ? "/actions/xsoverlay/in/TriggerDepthLeft" : "/actions/xsoverlay/in/TriggerDepthRight";
                ActionValue triggerAction = runtime.GetAction(actionName, unified ? null : new TrackedRole?(__instance.Hand));

                if (triggerAction.Active && triggerAction.Value.X > 0.3f)
                {
                    newPointer = __instance;
                    newRole = __instance.Hand;
                }
            }

            SetActiveHand(newRole, newPointer);
        }

        public static bool IsActiveHand(ControllerPointer pointer)
        {
            if (pointer == null)
                return false;
            return IsActiveHand(pointer.Hand);
        }

        public static bool IsActiveHand(TrackedRole role)
        {
            return ActiveHand == role;
        }

        private static void SetActiveHand(TrackedRole role, ControllerPointer pointer)
        {
            if (ActiveHand != role || ActivePointer != pointer)
            {
                ActiveHand = role;
                ActivePointer = pointer;
                try
                {
                    ActiveHandChanged?.Invoke(role);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Error in ActiveHandChanged subscribers");
                }
            }
        }
    }
}
