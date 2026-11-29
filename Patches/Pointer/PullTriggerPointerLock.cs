using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using UnityEngine;
using XSOverlay;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;


namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch(typeof(Raycaster))]
    internal class PullTriggerPointerLock
    {
        public class RaycasterState
        {
            public bool IsLocking = false;
            public bool IsReleasing = false;
            public bool IsDown = false;
            public bool WasSmooth = false;
            public bool WasClicked = false;
            public bool WasLocked = false;
            public Vector3 InitialLockDirection = new();
            public Coroutine ReleaseingCoroutine;
        }
        public static readonly ConditionalWeakTable<Raycaster, RaycasterState> InstanceState = new();

        private static readonly Func<Raycaster, float> GetTriggerAxis = AccessTools.MethodDelegate<Func<Raycaster, float>>(AccessTools.Method(typeof(Raycaster), "GetTriggerAxis"));
        private static readonly Action<MouseInputDevice, int, Vector2, float> StartClickFreezePeriod = AccessTools.MethodDelegate<Action<MouseInputDevice, int, Vector2, float>>(AccessTools.Method(typeof(MouseInputDevice), "StartClickFreezePeriod"));
        private static readonly Action<MouseInputDevice> ClearClickFreeze = AccessTools.MethodDelegate<Action<MouseInputDevice>>(AccessTools.Method(typeof(MouseInputDevice), "ClearClickFreeze"));

        private static readonly AccessTools.FieldRef<Raycaster, Vector3> getRawRayDirection = AccessTools.FieldRefAccess<Raycaster, Vector3>("RawRayDirection");

        private const float ANGLE_THRESHOLD = 1f;

        private static Vector3 GetCurrentRayDirection(Raycaster instance)
        {
            Vector3 rawDir = getRawRayDirection(instance);
            if (rawDir != Vector3.zero)
                return rawDir;

            return instance.transform.forward;
        }

        [HarmonyPatch("Start")]
        [HarmonyPostfix]
        public static void Initiation(Raycaster __instance)
        {
            if (!EventBridge.IsRaycasterHand(__instance)) return;

            InstanceState.Add(__instance, new());

            XConfig.PullTriggerPointerLock.SettingChanged += (sender, args) =>
            {
                if (InstanceState.TryGetValue(__instance, out RaycasterState Data))
                {
                    if (Data.ReleaseingCoroutine != null)
                        __instance.StopCoroutine(Data.ReleaseingCoroutine);

                    Data.IsReleasing = true;
                    Data.ReleaseingCoroutine = __instance.StartCoroutine(ReleaseingDelay(__instance));
                }
            };
        }

        [HarmonyPatch("PreparePointerFrame")]
        [HarmonyPostfix]
        public static void ListenTriggerAxis(
            Raycaster __instance,
            MouseInputDevice ___InputDevice,
            bool ___PressTargetDownSent,
            int ___PressedMouseButton,
            bool ___IsWebViewTouchEventDown,
            int ___capturedPressWindowId,
            Vector2 ___CapturedPressDesktopCoordinate
        )
        {
            if (!IsEnable()) return;
            if (!EventBridge.IsActiveHand(__instance)) return;
            if (!InstanceState.TryGetValue(__instance, out RaycasterState Data)) return;

            Unity_Overlay hovering = __instance.HoveringOverlay;
            if (hovering == null || hovering.IsHeld || hovering.IsLocked || __instance.HeldOverlay != null)
            {
                // Force reset state if hovering state was invalidated mid-pull
                if (Data.IsLocking || Data.WasSmooth)
                {
                    if (Data.ReleaseingCoroutine != null)
                        __instance.StopCoroutine(Data.ReleaseingCoroutine);
                    Data.ReleaseingCoroutine = __instance.StartCoroutine(ReleaseingDelay(__instance));
                }
                return;
            }

            bool isDesktopOrCapture = EventBridge.IsOverlayDesktpOrWindowCapture(hovering);
            bool isWebViewLock = XConfig.PullTriggerPointerLock.Value == 2 && EventBridge.IsOverlayWebView(hovering);
            bool isWebViewSmooth = XConfig.PullTriggerPointerLock.Value == 4 && EventBridge.IsOverlayWebView(hovering);
            bool holdingTouch = ___PressedMouseButton != -1;

            if (!isDesktopOrCapture && !isWebViewLock && !isWebViewSmooth) return;
            if (EventBridge.IsOverlayKeyboard(hovering)) return;

            float axisValue = GetTriggerAxis(__instance);
            Data.IsDown = ___PressTargetDownSent || holdingTouch || ___IsWebViewTouchEventDown;

            if (IsSmoothMode())
            {
                Data.IsDown = Data.IsDown || axisValue >= XConfig.PullTriggerClickThreshold.Value;

                if (axisValue > 0f) // Start Pull
                {
                    if (Data.IsReleasing && Data.ReleaseingCoroutine != null)
                        __instance.StopCoroutine(Data.ReleaseingCoroutine);

                    float currentSetting = Mathf.Clamp01(XSettingsManager.Instance.Settings.PointerSmoothing);
                    if (currentSetting <= 0f)
                        XSettingsManager.Instance.Settings.PointerSmoothing = 0.1f;

                    if (!Data.WasSmooth)
                        AdvancedHaptics.Rumble(__instance.HapticDeviceName == Raycaster.HapticDevice.Left, 0.001f, 40f, XConfig.PullTriggerPointerLockHaptic.Value / 100f);

                    Data.WasSmooth = true;
                    Data.IsReleasing = false;
                }
                else if (Data.WasSmooth && !Data.IsReleasing) // Releasing Pull
                {
                    AdvancedHaptics.Rumble(__instance.HapticDeviceName == Raycaster.HapticDevice.Left, 0.001f, 40f, XConfig.PullTriggerPointerLockHaptic.Value / 100f);

                    Data.IsReleasing = true;
                    Data.ReleaseingCoroutine = __instance.StartCoroutine(ReleaseingDelay(__instance));
                }
            }
            else if (IsLockMode())
            {
                if (axisValue > 0f && !Data.IsDown) // Start Pull
                {
                    if (Data.IsReleasing && Data.ReleaseingCoroutine != null)
                        __instance.StopCoroutine(Data.ReleaseingCoroutine);

                    if (!Data.IsLocking)
                    {
                        Data.InitialLockDirection = GetCurrentRayDirection(__instance);
                        Data.WasLocked = true;

                        AdvancedHaptics.Rumble(__instance.HapticDeviceName == Raycaster.HapticDevice.Left, 0.001f, 40f, XConfig.PullTriggerPointerLockHaptic.Value / 100f);
                        StartClickFreezePeriod(___InputDevice, ___capturedPressWindowId, ___CapturedPressDesktopCoordinate, float.PositiveInfinity);
                    }

                    Data.IsReleasing = false;
                    Data.IsLocking = true;
                }
                else if (Data.IsLocking && !Data.IsReleasing) // Releasing Pull
                {
                    if (!Data.IsDown)
                    {
                        AdvancedHaptics.Rumble(__instance.HapticDeviceName == Raycaster.HapticDevice.Left, 0.001f, 40f, XConfig.PullTriggerPointerLockHaptic.Value / 100f);
                        ClearClickFreeze(___InputDevice);
                    }

                    Data.IsDown = false;
                    Data.IsReleasing = true;
                    Data.ReleaseingCoroutine = __instance.StartCoroutine(ReleaseingDelay(__instance));
                }
            }
        }

        [HarmonyPatch("SendCapturedPressClick"), HarmonyPatch("SendCapturedPressDown")]
        [HarmonyPrefix]
        public static void ListenClickInput(Raycaster __instance, bool __result)
        {
            if (!__result) return;

            if (InstanceState.TryGetValue(__instance, out RaycasterState Data))
                Data.WasClicked = true;
        }

        #region Lock Mode
        [HarmonyPatch("UpdateRaycaster")]
        [HarmonyPostfix]
        public static void LockMovingThreadhold(Raycaster __instance, MouseInputDevice ___InputDevice)
        {
            if (!IsLockMode()) return;
            if (EventBridge.IsOverlayKeyboard(__instance.HoveringOverlay)) return;

            if (InstanceState.TryGetValue(__instance, out RaycasterState Data))
                if (Data.WasLocked)
                {
                    Vector3 currentDir = GetCurrentRayDirection(__instance);
                    float angleDelta = Vector3.Angle(currentDir, Data.InitialLockDirection);
                    if (!Data.WasClicked && angleDelta > ANGLE_THRESHOLD)
                    {
                        Data.WasLocked = false;
                        ClearClickFreeze(___InputDevice);
                    }
                }

        }

        [HarmonyPatch("SetVisualCursorTransform"), HarmonyPatch("SendNativeHoverPointer")]
        [HarmonyPrefix]
        public static bool FreezeWebViewOverlayPointer(Raycaster __instance)
        {
            if (!IsLockMode()) return true;
            if (EventBridge.IsOverlayKeyboard(__instance.HoveringOverlay)) return true;
            if (!EventBridge.IsOverlayWebView(__instance.HoveringOverlay)) return true;

            if (InstanceState.TryGetValue(__instance, out RaycasterState Data))
                return !Data.WasLocked;

            return true;
        }
        #endregion


        #region Smooth Mode
        [HarmonyPatch("CheckOverlayIntersection")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> CustomSmoothValue(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = [.. instructions];
            bool patched = false;

            MethodInfo customGetSmoothing = AccessTools.Method(typeof(PullTriggerPointerLock), nameof(GetCustomPointerSmoothing), [typeof(float), typeof(Raycaster)]);

            // Look for the assignment to local variable 'pointerSmoothing' right before the zero check: if (pointerSmoothing == 0f)
            for (int i = 0; i < codes.Count - 3; i++)
            {
                if (codes[i + 3].opcode == OpCodes.Ldc_R4 && (float)codes[i + 3].operand == 0f
                    && (codes[i + 1].opcode == OpCodes.Stloc || codes[i + 1].opcode == OpCodes.Stloc_S
                        || codes[i + 1].opcode == OpCodes.Stloc_1 || codes[i + 1].opcode == OpCodes.Stloc_2 || codes[i + 1].opcode == OpCodes.Stloc_3))
                {
                    // Insert before stloc: Stack currently has original float on top
                    // Push 'this' (Raycaster instance)
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Ldarg_0));
                    // Call custom smoothing modifier
                    codes.Insert(i + 2, new CodeInstruction(OpCodes.Call, customGetSmoothing));

                    patched = true;
                    break;
                }
            }

            if (!patched)
                Plugin.Logger.LogError("[XSOverlay Tweak] PointerSmoothing transpiler patch failed! Target IL sequence not found.");

            return codes;
        }

        private static float GetCustomPointerSmoothing(float originalSmoothing, Raycaster instance)
        {
            if (!IsSmoothMode() || instance == null || EventBridge.IsOverlayKeyboard(instance.HoveringOverlay))
                return originalSmoothing;

            if (InstanceState.TryGetValue(instance, out RaycasterState data))
                if (data.WasSmooth)
                    return data.IsDown ? 5.0f : 20.0f;

            return originalSmoothing;
        }
        #endregion

        private static IEnumerator ReleaseingDelay(Raycaster instance)
        {
            if (InstanceState.TryGetValue(instance, out RaycasterState Data))
            {
                yield return new WaitForSecondsRealtime(Data.WasClicked ? XSettingsManager.Instance.Settings.DoubleClickDelay : 0f);

                Data.IsLocking = false;
                Data.IsReleasing = false;
                Data.IsDown = false;
                Data.WasSmooth = false;
                Data.WasClicked = false;
                Data.WasLocked = false;
            }
        }

        private static bool IsSmoothMode() => XConfig.PullTriggerPointerLock.Value is 3 or 4;
        private static bool IsLockMode() => XConfig.PullTriggerPointerLock.Value is 1 or 2;
        private static bool IsEnable() => XConfig.PullTriggerPointerLock.Value != 0;
    }
}