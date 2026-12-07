using HarmonyLib;
using System;
using System.Numerics;
using System.Reflection;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using XSOverlay.Platform;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;

namespace xsoverlay_tweak.Patches.Fix
{
    [HarmonyPatch]
    internal class CursorJump
    {
        private static readonly FieldInfo FrozenSourceField = AccessTools.Field(typeof(ControllerPointer), "frozenSource");
        private static readonly MethodInfo LoseDesktopControlMethod = AccessTools.Method(typeof(ControllerPointer), "LoseDesktopControl");
        private static readonly FieldInfo PrimaryField = AccessTools.Field(typeof(DesktopPointerOwnership), "primary");

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.DesktopPointerOwnership), "TakePress")]
        [HarmonyPrefix]
        public static void OnTakePressPrefix(DesktopPointerOwnership __instance, ControllerPointer hand)
        {
            if (!IsEnabled() || __instance == null || hand == null)
                return;

            SnapAndTransferOwnership(__instance, hand);
        }

        public static void SnapAndTransferOwnership(DesktopPointerOwnership owner, ControllerPointer newHand)
        {
            if (owner == null || newHand == null)
                return;

            ControllerPointer oldPrimary = owner.Primary;
            if (oldPrimary != null && oldPrimary != newHand)
            {
                LoseDesktopControlMethod?.Invoke(oldPrimary, null);
                FrozenSourceField?.SetValue(oldPrimary, null);
            }

            FrozenSourceField?.SetValue(newHand, null);
            PrimaryField?.SetValue(owner, newHand);

            IOverlayContent target = newHand.InteractionTarget ?? newHand.VisualTarget;
            if (target is DesktopOverlay desktop && target.Input is IDesktopMouseTarget desktopMouse)
            {
                try
                {
                    Vector2 uv = newHand.VisualHit.Uv;
                    int overlayX = (int)(uv.X * target.FrameWidth);
                    int overlayY = (int)(uv.Y * target.FrameHeight);
                    ValueTuple<int, int> pt = desktopMouse.DesktopPoint(overlayX, overlayY);
                    desktopMouse.DesktopMouse(MouseAction.Move, pt.Item1, pt.Item2, MouseButton.Left);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Error snapping cursor position in SnapAndTransferOwnership patch");
                }
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.CursorJumpFix.Value;
        }
    }
}
