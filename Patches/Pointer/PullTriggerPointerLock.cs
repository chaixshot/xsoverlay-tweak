using HarmonyLib;
using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch]
    internal class PullTriggerPointerLock
    {
        private class LockState
        {
            public bool IsLocked = false;
            public bool HasReleasedAfterBreak = true;
            public Vector3 InitialLockDirection = Vector3.Zero;
            public bool WasPulled = false;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);

        private static readonly FieldInfo FrozenSourceField = AccessTools.Field(typeof(ControllerPointer), "frozenSource");
        private static readonly FieldInfo FrozenUntilField = AccessTools.Field(typeof(ControllerPointer), "frozenUntil");
        private static readonly FieldInfo FrozenPointField = AccessTools.Field(typeof(ControllerPointer), "frozenPoint");
        private static readonly FieldInfo HeldField = AccessTools.Field(typeof(ControllerPointer), "held");

        private static readonly ConditionalWeakTable<ControllerPointer, LockState> InstanceState = [];

        private const float ANGLE_THRESHOLD = 1.0f;

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "Update")]
        [HarmonyPrefix]
        public static void HandleSmoothMode(ControllerPointer __instance, IXrRuntime runtime, ref float strength)
        {
            if (!IsEnabled() || !IsSmoothMode())
                return;

            bool isPulled = IsTriggerPulled(__instance, runtime);
            LockState state = InstanceState.GetOrCreateValue(__instance);

            if (isPulled)
            {
                strength = 50f;
                if (!state.WasPulled)
                {
                    state.WasPulled = true;
                    float hapticStrength = Math.Clamp(XConfig.PullTriggerPointerLockHaptic.Value / 100f, 0f, 1f);
                    if (hapticStrength > 0f)
                        HapticFeedback.Pulse(runtime, __instance.Hand, 2000, hapticStrength);
                }
            }
            else
            {
                if (state.WasPulled)
                {
                    state.WasPulled = false;
                    float hapticStrength = Math.Clamp(XConfig.PullTriggerPointerLockHaptic.Value / 100f, 0f, 1f);
                    if (hapticStrength > 0f)
                        HapticFeedback.Pulse(runtime, __instance.Hand, 2000, hapticStrength);
                }
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "Update")]
        [HarmonyPostfix]
        public static void HandleDesktopLockMode(ControllerPointer __instance, IXrRuntime runtime)
        {
            if (!IsEnabled() || !IsLockMode())
                return;

            IOverlayContent target = __instance.VisualTarget ?? __instance.InteractionTarget;
            bool isDesktop = target is DesktopOverlay;

            if (!isDesktop)
                return;
            DesktopOverlay desktopOverlay = target as DesktopOverlay;

            bool isPulled = IsTriggerPulled(__instance, runtime);
            bool isNativeClicked = (HeldField?.GetValue(__instance) as bool?) ?? false;

            LockState state = InstanceState.GetOrCreateValue(__instance);

            if (!isPulled)
            {
                state.HasReleasedAfterBreak = true;
                if (state.IsLocked)
                {
                    state.IsLocked = false;
                    FrozenSourceField?.SetValue(__instance, null);
                    FrozenUntilField?.SetValue(__instance, double.NegativeInfinity);

                    float hapticStrength = Math.Clamp((XConfig.PullTriggerPointerLockHaptic.Value) / 100f, 0f, 1f);
                    HapticFeedback.Pulse(runtime, __instance.Hand, 2000, hapticStrength);
                }
            }
            else if (state.IsLocked)
            {
                if (IsAngleExceeded(__instance, runtime, state) || isNativeClicked)
                {
                    state.IsLocked = false;
                    state.HasReleasedAfterBreak = false;
                    FrozenSourceField?.SetValue(__instance, null);
                    FrozenUntilField?.SetValue(__instance, double.NegativeInfinity);

                    float hapticStrength = Math.Clamp((XConfig.PullTriggerPointerLockHaptic.Value) / 100f, 0f, 1f);
                    HapticFeedback.Pulse(runtime, __instance.Hand, 2000, hapticStrength);
                }
            }
            else if (isPulled && state.HasReleasedAfterBreak && !isNativeClicked && !state.IsLocked)
            {
                state.IsLocked = true;
                TrackedPose aimPose = runtime.GetAimPose(__instance.Hand);
                if (aimPose.Valid)
                {
                    state.InitialLockDirection = OverlayIntersection.AimDirection(aimPose.Transform);
                }

                FrozenSourceField?.SetValue(__instance, new int?(desktopOverlay.Capture.SourceId));
                FrozenUntilField?.SetValue(__instance, double.PositiveInfinity);

                if (GetCursorPos(out POINT pt))
                {
                    ValueTuple<int, int> cursorPt = new(pt.X, pt.Y);
                    FrozenPointField?.SetValue(__instance, cursorPt);
                }

                float hapticStrength = Math.Clamp((XConfig.PullTriggerPointerLockHaptic.Value) / 100f, 0f, 1f);
                HapticFeedback.Pulse(runtime, __instance.Hand, 2000, hapticStrength);
            }
        }

        private static bool IsTriggerPulled(ControllerPointer instance, IXrRuntime runtime)
        {
            if (instance == null || runtime == null) return false;

            string actionName = (instance.Hand == TrackedRole.LeftHand) ? "/actions/xsoverlay/in/TriggerDepthLeft" : "/actions/xsoverlay/in/TriggerDepthRight";
            ActionValue triggerAction = runtime.GetAction(actionName, new TrackedRole?(instance.Hand));
            float triggerValue = triggerAction.Active ? triggerAction.Value.X : 0f;

            return triggerValue >= 0.1f;
        }

        private static bool IsAngleExceeded(ControllerPointer instance, IXrRuntime runtime, LockState state)
        {
            if (instance == null || runtime == null || state == null) return false;

            TrackedPose aimPose = runtime.GetAimPose(instance.Hand);
            if (!aimPose.Valid) return false;

            Vector3 currentDir = OverlayIntersection.AimDirection(aimPose.Transform);
            float angleDelta = MathF.Acos(Math.Clamp(Vector3.Dot(currentDir, state.InitialLockDirection), -1f, 1f)) * (180f / MathF.PI);

            return angleDelta > ANGLE_THRESHOLD;
        }

        private static bool IsSmoothMode() => XConfig.PullTriggerPointerLock.Value is 3 or 4;
        private static bool IsLockMode() => XConfig.PullTriggerPointerLock.Value is 1 or 2;
        private static bool IsEnabled() => XConfig.PullTriggerPointerLock.Value != 0;
    }
}
