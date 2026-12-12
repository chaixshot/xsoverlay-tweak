using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Settings;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.QualityOfLife
{
    [HarmonyPatch]
    internal class NotificationLeashedTracker
    {
        private static bool isPrepared = false;

        private static readonly Type WorkspaceType = AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace");
        private static readonly PropertyInfo NotificationDisplayedProp = AccessTools.Property(WorkspaceType, "NotificationDisplayed");

        private const float MoveDistanceThreshold = 0.20f;
        private const float PitchThresholdDeg = 20f;
        private const float YawThresholdDeg = 10f;
        private const float StopDistance = 0.0001f;
        private const float UnlockHeightDistance = 0.005f;
        private const float DefaultFrameDelta = 1f / 120f;
        private const float RadToDeg = 180f / MathF.PI;

        private static Vector3 anchorPos;
        private static Quaternion anchorRot = Quaternion.Identity;
        private static Vector3 anchorRight = Vector3.UnitX;
        private static Vector3 anchorUp = Vector3.UnitY;
        private static Vector3 anchorForward = -Vector3.UnitZ;

        private static bool hasAnchor;
        private static bool isMoving;
        private static bool forceUpdate;
        private static bool lockHeight;
        private static bool wasDisplayed;

        private static Vector3 cachedOffset = new(0f, 0f, 0.6f);
        private static float cachedScale = 0.25f;
        private static float cachedDampening = 15f;

        private static BrowserOverlay notificationOverlay;


        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            XConfig.NotificationLeashedTracker.SettingChanged += (sender, args) =>
            {
                ResetState();
                Logger.Info($"Setting changed: {XConfig.NotificationLeashedTracker.Value}");
            };

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "Notification", StringComparison.OrdinalIgnoreCase))
                    notificationOverlay = overlay;
            };
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "TrackReadouts")]
        [HarmonyPrefix]
        public static bool UpdateNotificationLeashedTracker(object __instance)
        {
            if (!IsEnabled() || notificationOverlay == null)
            {
                wasDisplayed = false;
                return true;
            }

            UpdateDisplayState(__instance);

            if (!wasDisplayed || notificationOverlay.FrameWidth <= 0 || notificationOverlay.FrameHeight <= 0)
                return true;

            SurfacePlacement placement = notificationOverlay.Placement;

            TrackedPose headPose = XSOverlayHelper.Runtime.GetPose(TrackedRole.Head);
            if (!headPose.Valid)
                return true;


            Matrix4x4 headMatrix = headPose.Transform;
            Vector3 headPos = headMatrix.Translation;
            Quaternion headRot = ExtractRotation(headMatrix);
            Vector3 headRight = SafeNormalize(new Vector3(headMatrix.M11, headMatrix.M12, headMatrix.M13), Vector3.UnitX);
            Vector3 headUp = SafeNormalize(new Vector3(headMatrix.M21, headMatrix.M22, headMatrix.M23), Vector3.UnitY);
            Vector3 headForward = SafeNormalize(new Vector3(-headMatrix.M31, -headMatrix.M32, -headMatrix.M33), -Vector3.UnitZ);

            bool isNewNotification = !hasAnchor;
            if (!hasAnchor)
            {
                CaptureAnchor(headPos, headRot, headRight, headUp, headForward);
                hasAnchor = true;
            }

            Vector3 offset = cachedOffset;
            Vector3 targetPos = anchorPos + (anchorRight * offset.X) + (anchorUp * offset.Y) + (anchorForward * offset.Z);

            Vector3 currentPos;
            Quaternion rot;

            if (isNewNotification)
            {
                currentPos = targetPos;
                rot = ComputeLookRotation(currentPos, headPos, ExtractRotation(placement.Transform));
            }
            else if (isMoving)
            {
                currentPos = placement.Transform.Translation;
                float t = Math.Clamp(Math.Max(0.01f, cachedDampening) * DefaultFrameDelta, 0f, 1f);
                float distance = StepPosition(ref currentPos, targetPos, headPos.Y + offset.Y, t);

                if (distance <= StopDistance)
                    isMoving = false;

                if (XConfig.NotificationLeashedTracker.Value == 1 && !forceUpdate && distance <= UnlockHeightDistance)
                    lockHeight = false;

                rot = ComputeLookRotation(currentPos, headPos, ExtractRotation(placement.Transform));
            }
            else // When in place within threshold, freeze transform statically
            {
                currentPos = placement.Transform.Translation;
                rot = ExtractRotation(placement.Transform);
            }

            Matrix4x4 updated = Matrix4x4.CreateFromQuaternion(rot);
            updated.Translation = currentPos;

            notificationOverlay.Place(placement with
            {
                Transform = updated,
                Width = cachedScale,
                Visible = true
            });

            if (ShouldMove(headPos, headRot, offset))
            {
                CaptureAnchor(headPos, headRot, headRight, headUp, headForward);
                isMoving = true;
                forceUpdate = false;
            }

            return false;
        }

        [HarmonyPatch(typeof(XSOverlay.Settings.SettingsStore), MethodType.Constructor, [typeof(string)])]
        [HarmonyPostfix]
        public static void OnSettingsStoreCreated(SettingsStore __instance)
        {
            UpdateCachedSettings(__instance);

            __instance.Changed += (settingName) =>
            {
                if (settingName is "NotificationScale" or "NotificationPositionX" or "NotificationPositionY" or "NotificationPositionZ" or "PositionDampening" || settingName == null)
                    UpdateCachedSettings(__instance);
            };
        }
        private static void UpdateCachedSettings(SettingsStore store)
        {
            cachedOffset = GetNotificationOffset(store);
            cachedScale = store.NotificationScale;
            cachedDampening = store.PositionDampening;
        }

        private static void ResetState()
        {
            hasAnchor = false;
            isMoving = false;
            forceUpdate = false;
            lockHeight = false;
            wasDisplayed = false;
        }
        private static void UpdateDisplayState(object workspace)
        {
            bool displayed = NotificationDisplayedProp?.GetValue(workspace) is bool b && b;
            if (displayed && !wasDisplayed)
            {
                hasAnchor = false;
                forceUpdate = true;
                lockHeight = true;
                isMoving = false;
            }
            wasDisplayed = displayed;
        }

        private static float StepPosition(ref Vector3 currentPos, Vector3 targetPos, float lockedY, float t)
        {
            if (lockHeight)
            {
                Vector3 flatCurrent = new(currentPos.X, lockedY, currentPos.Z);
                Vector3 flatTarget = new(targetPos.X, lockedY, targetPos.Z);
                Vector3 nextFlat = Vector3.Lerp(flatCurrent, flatTarget, t);
                currentPos = new Vector3(nextFlat.X, lockedY, nextFlat.Z);
                return Vector3.Distance(currentPos, flatTarget);
            }

            // Blend radial direction and distance around the anchor origin
            Vector3 relCur = currentPos - anchorPos;
            Vector3 relTarget = targetPos - anchorPos;
            float lenCur = relCur.Length();
            float lenTarget = relTarget.Length();

            if (lenCur > 1E-5f && lenTarget > 1E-5f)
            {
                Vector3 dir = SafeNormalize(Vector3.Lerp(relCur / lenCur, relTarget / lenTarget, t), relTarget / lenTarget);
                float radius = float.Lerp(lenCur, lenTarget, t);
                currentPos = anchorPos + (dir * radius);
            }
            else
            {
                currentPos = Vector3.Lerp(currentPos, targetPos, t);
            }

            return Vector3.Distance(currentPos, targetPos);
        }

        private static Quaternion ComputeLookRotation(Vector3 currentPos, Vector3 headPos, Quaternion fallback)
        {
            Vector3 awayFromHead = currentPos - headPos;
            if (awayFromHead.LengthSquared() <= 1E-7f || Vector3.Cross(awayFromHead, Vector3.UnitY).LengthSquared() <= 1E-7f)
                return fallback;

            Matrix4x4 look = Matrix4x4.CreateWorld(currentPos, Vector3.Normalize(awayFromHead), Vector3.UnitY);
            return ExtractRotation(look);
        }

        private static bool ShouldMove(Vector3 headPos, Quaternion headRot, Vector3 offset)
        {
            if (forceUpdate || Vector3.Distance(anchorPos, headPos) > MoveDistanceThreshold)
                return true;

            Quaternion deltaRot = Quaternion.Normalize(Quaternion.Conjugate(anchorRot) * headRot);
            Vector3 euler = ToPitchYawRollDegrees(deltaRot);

            float maxPitch = (Math.Abs(offset.Y) + 1f) * PitchThresholdDeg;
            float maxYaw = (Math.Abs(offset.X) + 1f) * YawThresholdDeg;

            return Math.Abs(euler.X) > maxPitch || Math.Abs(euler.Y) > maxYaw;
        }

        private static void CaptureAnchor(Vector3 pos, Quaternion rot, Vector3 right, Vector3 up, Vector3 forward)
        {
            anchorPos = pos;
            anchorRot = rot;
            anchorRight = right;
            anchorUp = up;
            anchorForward = forward;
        }

        private static Vector3 GetNotificationOffset(SettingsStore settings)
        {
            Dictionary<string, float> offsets = settings.NotificationOffsets;
            if (offsets == null)
                return new Vector3(0f, 0f, 0.6f);

            return new Vector3(
                offsets.TryGetValue("x", out float x) ? x : 0f,
                offsets.TryGetValue("y", out float y) ? y : 0f,
                offsets.TryGetValue("z", out float z) ? z : 0.6f);
        }

        private static Vector3 ToPitchYawRollDegrees(Quaternion q)
        {
            float sinPitch = Math.Clamp(2f * ((q.W * q.X) - (q.Y * q.Z)), -1f, 1f);
            float pitch = MathF.Asin(sinPitch) * RadToDeg;

            float sinYawCosPitch = 2f * ((q.W * q.Y) + (q.Z * q.X));
            float cosYawCosPitch = 1f - (2f * ((q.X * q.X) + (q.Y * q.Y)));
            float yaw = MathF.Atan2(sinYawCosPitch, cosYawCosPitch) * RadToDeg;

            float sinRollCosPitch = 2f * ((q.W * q.Z) + (q.X * q.Y));
            float cosRollCosPitch = 1f - (2f * ((q.X * q.X) + (q.Z * q.Z)));
            float roll = MathF.Atan2(sinRollCosPitch, cosRollCosPitch) * RadToDeg;

            return new Vector3(pitch, yaw, roll);
        }

        private static Quaternion ExtractRotation(Matrix4x4 matrix)
        {
            matrix.Translation = Vector3.Zero;
            return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(matrix));
        }

        private static Vector3 SafeNormalize(Vector3 value, Vector3 fallback)
        {
            return value.LengthSquared() > 1E-7f ? Vector3.Normalize(value) : fallback;
        }

        private static bool IsEnabled()
        {
            return XConfig.NotificationLeashedTracker.Value != 0;
        }
    }
}