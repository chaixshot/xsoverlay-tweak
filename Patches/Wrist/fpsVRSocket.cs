#nullable enable

using HarmonyLib;
using System;
using System.Numerics;
using System.Reflection;
using System.Threading.Tasks;
using Valve.VR;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Wrist
{
    [HarmonyPatch]
    internal class fpsVRSocket
    {
        private static bool isPrepared = false;

        public enum SocketPosition
        {
            Off = 0,
            Top = 1,
            Bottom = 2,
            Left = 3,
            Right = 4
        }

        private readonly record struct BoundsRect(float MinX, float MaxX, float MinY, float MaxY);
        private readonly record struct OverlayMetrics(float FpsWidthInMeters, float FpsHeightInMeters, float XsoWidthInMeters, float XsoHeightInMeters);
        private struct CachedTransform
        {
            public bool IsRelative;
            public uint? DeviceIndex;
            public Matrix4x4 Matrix;
        }
        public static SocketPosition Position
        {
            get
            {
                int value = XConfig.fpsVRSocket.Value;
                return Enum.IsDefined(typeof(SocketPosition), value) ? (SocketPosition)value : SocketPosition.Off;
            }
        }

        private const string FpsVrOverlayKey = "sb.fpsVR.ingameoverlay";
        private const long FindRetryIntervalMs = 2000;

        private static readonly Type WorkspaceType = AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace");
        private static readonly PropertyInfo WristResizeRegionsProp = AccessTools.Property(WorkspaceType, "WristResizeRegions");
        private static readonly MethodInfo IsHeldMethod = AccessTools.Method(WorkspaceType, "IsHeld");
        private static readonly FastInvokeHandler? IsHeldInvoker = IsHeldMethod != null ? HarmonyLib.MethodInvoker.GetHandler(IsHeldMethod) : null;

        private static ulong fpsVrHandle;
        private static long lastFindAttemptMs;
        private static bool loggedFindError;
        private static bool loggedAttached;
        private static BrowserOverlay? wristOverlay;
        private static CachedTransform? lastTransform;
        private static bool shouldUpdate = false;
        private static bool firstVisible = true;
        private static bool isPerformanceMonitor;
        private static bool isMediaPlayer;
        private static bool isEditMode;

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            XConfig.fpsVRSocket.SettingChanged += (sender, args) =>
            {
                ResetCachedTransform();
                Logger.Info($"Setting changed: fpsVRSocket = {XConfig.fpsVRSocket.Value}");
            };

            XConfig.HideInvalidBattery.SettingChanged += (sender, args) =>
            {
                if (!IsEnabled())
                    return;
                ResetCachedTransform();
            };

            XConfig.HideBattery.SettingChanged += (sender, args) =>
            {
                if (!IsEnabled())
                    return;
                ResetCachedTransform();
            };

            CustomAPI.OnCommandReceived += (instance, message, command, jsonData) =>
            {
                if (!IsEnabled())
                    return;

                if (string.Equals(command, "Tweak_TogglePerformanceStats", StringComparison.OrdinalIgnoreCase))
                {
                    var payload = System.Text.Json.JsonSerializer.Deserialize<CustomAPI.ToggleMediaPlayerPayload>(jsonData ?? "{}");
                    isPerformanceMonitor = payload.Visible;
                    ResetCachedTransform();
                }

                if (string.Equals(command, "Tweak_ToggleMediaPlayer", StringComparison.OrdinalIgnoreCase))
                {
                    var payload = System.Text.Json.JsonSerializer.Deserialize<CustomAPI.ToggleMediaPlayerPayload>(jsonData ?? "{}");
                    isMediaPlayer = payload.Visible;
                    ResetCachedTransform();
                }
            };

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "Wrist", StringComparison.OrdinalIgnoreCase))
                    wristOverlay = overlay;
            };

            XSOverlayHelper.OnToggleLayoutMode += async (enabled) =>
            {
                if (!IsEnabled())
                    return;

                isEditMode = enabled;

                if (!isEditMode)
                    await Task.Delay(400);

                ResetCachedTransform();
            };
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "TrackWrist")]
        [HarmonyPostfix]
        public static void PositionFpsVrOverlayOnWristTrack(object __instance)
        {
            if (!IsEnabled() || wristOverlay == null)
                return;

            if (!IsWristHeld(__instance) && !shouldUpdate)
                return;

            SurfacePlacement placement = wristOverlay.Placement;
            bool isVisible = placement.Visible && placement.Opacity == 1f && wristOverlay.FrameWidth > 0 && wristOverlay.FrameHeight > 0;

            if (!isVisible)
            {
                firstVisible = true;
                return;
            }

            if (firstVisible)
            {
                shouldUpdate = true;
                firstVisible = false;
            }

            CVROverlay? overlay = OpenVR.Overlay;
            if (overlay == null || !EnsureFpsVrHandle(overlay))
                return;

            if (!TryGetOverlayMetrics(overlay, wristOverlay, placement, out OverlayMetrics metrics))
                return;

            BoundsRect bounds = GetVisibleBounds(__instance);
            (float xOffset, float yOffset) = ComputeLocalOffset(placement, metrics, bounds);

            Matrix4x4 targetWorld = Matrix4x4.CreateTranslation(xOffset, yOffset, 0f) * placement.Transform;
            ApplyOverlayTransform(overlay, placement, targetWorld);

            shouldUpdate = false;
        }

        private static void ResetCachedTransform()
        {
            lastTransform = null;
            shouldUpdate = true;
            firstVisible = true;
        }

        private static bool IsWristHeld(object workspace)
        {
            if (workspace == null || wristOverlay == null || IsHeldInvoker == null)
                return false;

            return (IsHeldInvoker(workspace, wristOverlay) as bool?) ?? false;
        }

        private static bool EnsureFpsVrHandle(CVROverlay overlay)
        {
            if (fpsVrHandle != 0)
                return true;

            long now = Environment.TickCount64;
            if (now - lastFindAttemptMs < FindRetryIntervalMs)
                return false;

            lastFindAttemptMs = now;

            ulong handle = 0;
            EVROverlayError err = overlay.FindOverlay(FpsVrOverlayKey, ref handle);
            if (err == EVROverlayError.None && handle != 0)
            {
                fpsVrHandle = handle;
                loggedFindError = false;

                if (!loggedAttached)
                {
                    loggedAttached = true;
                    Logger.Info($"Attached to '{FpsVrOverlayKey}' (handle={handle}, position={Position}).");
                }
                return true;
            }

            if (!loggedFindError)
            {
                loggedFindError = true;
                Logger.Warning($"'{FpsVrOverlayKey}' not found yet ({err}). Will keep polling.");
            }
            return false;
        }

        private static bool TryGetOverlayMetrics(CVROverlay overlay, BrowserOverlay wristView, SurfacePlacement placement, out OverlayMetrics metrics)
        {
            metrics = default;

            uint fpsWidth = 0;
            uint fpsHeight = 0;
            EVROverlayError err = overlay.GetOverlayTextureSize(fpsVrHandle, ref fpsWidth, ref fpsHeight);
            if (HandleOverlayError(err) || fpsWidth == 0 || fpsHeight == 0)
                return false;

            float fpsWidthInMeters = 0f;
            err = overlay.GetOverlayWidthInMeters(fpsVrHandle, ref fpsWidthInMeters);
            if (HandleOverlayError(err) || fpsWidthInMeters <= 0f)
                return false;

            float fpsHeightInMeters = fpsWidthInMeters * ((float)fpsHeight / fpsWidth);
            float xsoWidthInMeters = placement.Width;
            float xsoHeightInMeters = xsoWidthInMeters * ((float)wristView.FrameHeight / wristView.FrameWidth);

            metrics = new OverlayMetrics(fpsWidthInMeters, fpsHeightInMeters, xsoWidthInMeters, xsoHeightInMeters);
            return true;
        }

        private static void ApplyOverlayTransform(CVROverlay overlay, SurfacePlacement placement, Matrix4x4 targetWorld)
        {
            if (placement.Parent is TrackedPose parent && parent.Valid && parent.DeviceIndex is uint deviceIndex)
            {
                if (!Matrix4x4.Invert(parent.Transform, out Matrix4x4 invParent))
                    return;

                Matrix4x4 relative = targetWorld * invParent;
                CachedTransform candidate = new()
                {
                    IsRelative = true,
                    DeviceIndex = deviceIndex,
                    Matrix = relative
                };

                if (IsSameTransform(lastTransform, candidate))
                    return;

                HmdMatrix34_t hmdMatrix = ToHmdMatrix34(relative);
                EVROverlayError err = overlay.SetOverlayTransformTrackedDeviceRelative(fpsVrHandle, deviceIndex, ref hmdMatrix);
                if (!HandleOverlayError(err))
                    lastTransform = candidate;
            }
            else
            {
                CachedTransform candidate = new()
                {
                    IsRelative = false,
                    DeviceIndex = null,
                    Matrix = targetWorld
                };

                if (IsSameTransform(lastTransform, candidate))
                    return;

                HmdMatrix34_t hmdMatrix = ToHmdMatrix34(targetWorld);
                EVROverlayError err = overlay.SetOverlayTransformAbsolute(
                    fpsVrHandle,
                    ETrackingUniverseOrigin.TrackingUniverseStanding,
                    ref hmdMatrix);

                if (!HandleOverlayError(err))
                    lastTransform = candidate;
            }
        }

        private static bool IsSameTransform(CachedTransform? previous, CachedTransform current)
        {
            return previous.HasValue
                   && previous.Value.IsRelative == current.IsRelative
                   && previous.Value.DeviceIndex == current.DeviceIndex
                   && previous.Value.Matrix == current.Matrix;
        }

        private static bool HandleOverlayError(EVROverlayError err)
        {
            if (err == EVROverlayError.None)
                return false;

            if (err == EVROverlayError.UnknownOverlay || err == EVROverlayError.InvalidHandle)
            {
                fpsVrHandle = 0;
                loggedAttached = false;
                ResetCachedTransform();
            }

            Logger.Error($"OpenVR overlay error: {err}");
            return true;
        }

        private static BoundsRect GetVisibleBounds(object workspace)
        {
            static float Clamp01(float v) => Math.Clamp(v, 0f, 1f);

            if (WristResizeRegionsProp?.GetValue(workspace) is ResizeHandleRegion[] regions && regions.Length > 0)
            {
                float minX = 1f, maxX = 0f, minY = 1f, maxY = 0f;

                foreach (ResizeHandleRegion region in regions)
                {
                    minX = Math.Min(minX, region.X);
                    minY = Math.Min(minY, region.Y);
                    maxX = Math.Max(maxX, region.X + region.Width);
                    maxY = Math.Max(maxY, region.Y + region.Height);
                }

                minX = Clamp01(minX);
                maxX = Clamp01(maxX);
                minY = Clamp01(minY);
                maxY = Clamp01(maxY);

                if (maxX > minX && maxY > minY)
                    return new BoundsRect(minX, maxX, minY, maxY);
            }

            return new BoundsRect(0f, 1f, 0f, 1f);
        }

        private static (float xOffset, float yOffset) ComputeLocalOffset(SurfacePlacement placement, OverlayMetrics metrics, BoundsRect bounds)
        {
            if (wristOverlay == null)
                return (0f, 0f);

            // Get the real runtime physical sizes directly from the active XSOverlay instance metrics
            float xsoWidthInMeters = metrics.XsoWidthInMeters;
            float xsoHeightInMeters = metrics.XsoHeightInMeters;

            float fpsHeightInMeters = metrics.FpsHeightInMeters;
            float fpsWidthInMeters = metrics.FpsWidthInMeters;

            switch (Position)
            {
                case SocketPosition.Top:
                    {
                        float fpsHeight = (fpsHeightInMeters / 2f) - 0.03f;

                        if (isEditMode)
                            fpsHeight += 0.03f;
                        else if (isPerformanceMonitor)
                            fpsHeight += 0.01f;

                        return (0f, (xsoHeightInMeters / 2f) + fpsHeight);
                    }
                case SocketPosition.Bottom:
                    {
                        float xsoHeight = (xsoHeightInMeters / 2f) - 0.01f;
                        bool hasBattery = !HideInvalidBattery.IsEnabled() || !HideInvalidBattery.Devices.Count.Equals(0);

                        if (!hasBattery)
                            xsoHeight -= 0.02f;

                        if (isMediaPlayer)
                            xsoHeight += 0.02f;
                        else if (isPerformanceMonitor && !hasBattery)
                            xsoHeight += 0.013f;

                        return (0f, -xsoHeight);
                    }
                case SocketPosition.Left:
                    {
                        float xOffset = -((xsoWidthInMeters / 2f) + (fpsWidthInMeters / 2f));
                        return (xOffset, 0f);
                    }
                case SocketPosition.Right:
                    {
                        float xOffset = (xsoWidthInMeters / 2f) + (fpsWidthInMeters / 2f);
                        return (xOffset, 0f);
                    }
                default:
                    return (0f, 0f);
            }
        }

        private static HmdMatrix34_t ToHmdMatrix34(Matrix4x4 m)
        {
            return new HmdMatrix34_t
            {
                m0 = m.M11,
                m1 = m.M21,
                m2 = m.M31,
                m3 = m.M41,
                m4 = m.M12,
                m5 = m.M22,
                m6 = m.M32,
                m7 = m.M42,
                m8 = m.M13,
                m9 = m.M23,
                m10 = m.M33,
                m11 = m.M43
            };
        }

        private static bool IsEnabled()
        {
            return XConfig.fpsVRSocket.Value != 0;
        }
    }
}
