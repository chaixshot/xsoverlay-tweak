#pragma warning disable CA1416
using HarmonyLib;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using XSOverlay.Graphics;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Cursor
{
    [HarmonyPatch]
    internal class DoubleClickConfirm
    {
        private class DoubleClickState
        {
            public Vector2 LastDesktopCoordinates = Vector2.Zero;
            public bool IsLoading = false;
            public bool IsCheckmark = false;
            public float LoadProgress = 0f;
            public Vector3 InitialLockDirection = Vector3.Zero;
            public int FreezeSessionId = 0;
        }

        private static readonly ConditionalWeakTable<ControllerPointer, DoubleClickState> InstanceState = [];

        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;

        private static bool isPrepared = false;

        private static readonly FieldInfo PressedDesktopPointField = AccessTools.Field(typeof(ControllerPointer), "pressedDesktopPoint");
        private static readonly FieldInfo HeldField = AccessTools.Field(typeof(ControllerPointer), "held");
        private static readonly FieldInfo TriggerField = AccessTools.Field(typeof(ControllerPointer), "trigger");
        private static readonly FieldInfo FrozenSourceField = AccessTools.Field(typeof(ControllerPointer), "frozenSource");
        private static readonly FieldInfo FrozenUntilField = AccessTools.Field(typeof(ControllerPointer), "frozenUntil");

        private static DesktopCursorImage cachedCheckmarkCursor;
        private static readonly DesktopCursorImage[] cachedLoadingCursors = new DesktopCursorImage[21];

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            Clicker.OnClick += async (ControllerPointer instance, Vector2 desktopCoordinate, int button, bool isDoubleClickWin, bool isDoubleClickXSO) =>
            {
                if (!IsEnabled() || instance == null)
                    return;

                DoubleClickState state = InstanceState.GetOrCreateValue(instance);

                if (isDoubleClickWin)
                {
                    Interlocked.Increment(ref state.FreezeSessionId);
                    SnapAndMovePointer(instance, state);
                    DisplayCheckmark(state);
                }
                else if (isDoubleClickXSO)
                {
                    Interlocked.Increment(ref state.FreezeSessionId);
                    PerformDoubleClickXSO(instance, button);
                }
                else
                {
                    state.LastDesktopCoordinates = desktopCoordinate;

                    FreezePointerForDoubleClick(instance, state);
                }
            };
        }

        [HarmonyPatch(typeof(XSOverlay.Graphics.DesktopCursor), nameof(XSOverlay.Graphics.DesktopCursor.Map))]
        [HarmonyPrefix]
        public static void ChangeCursorOverlayTexture(ref DesktopCursorImage image)
        {
            if (!IsEnabled())
                return;

            bool loading = false;
            bool checkmark = false;
            float progress = 0f;

            foreach (var kvp in InstanceState)
            {
                if (kvp.Value.IsLoading)
                {
                    loading = true;
                    progress = kvp.Value.LoadProgress;
                }
                if (kvp.Value.IsCheckmark)
                {
                    checkmark = true;
                }
            }

            if (!loading && !checkmark)
                return;

            try
            {
                image = checkmark ? CreateCheckmarkCursor() : CreateLoadingCursor(progress);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed overriding cursor image in DesktopCursor.Map");
            }
        }

        private static async void PerformDoubleClickXSO(ControllerPointer instance, int button)
        {
            if (instance == null)
                return;

            DoubleClickState state = InstanceState.GetOrCreateValue(instance);

            { // Play loading for waiting Windows' double click time to end
                int totalDelay = Clicker.WinDoubleClickTime;
                int stepMs = 16;
                int elapsed = 0;

                state.IsLoading = true;
                state.LoadProgress = 0f;

                IXrRuntime runtime = XSOverlayHelper.Runtime;
                if (runtime != null)
                {
                    TrackedPose aimPose = runtime.GetAimPose(instance.Hand);
                    if (aimPose.Valid)
                        state.InitialLockDirection = OverlayIntersection.AimDirection(aimPose.Transform);
                }

                while (elapsed < totalDelay)
                {
                    await Task.Delay(stepMs);
                    elapsed += stepMs;
                    state.LoadProgress = Math.Clamp((float)elapsed / totalDelay, 0f, 1f);

                    if (runtime != null && state.InitialLockDirection != Vector3.Zero && IsAngleExceeded(instance, runtime, state.InitialLockDirection))
                    {
                        state.IsLoading = false;
                        return;
                    }

                    SnapAndMovePointer(instance, state);
                }

                state.IsLoading = false;
            }

            float strength = Math.Clamp(XConfig.DoubleClickHaptic.Value / 100f, 0f, 1f);
            HapticFeedback.Pulse(XSOverlayHelper.Runtime, instance.Hand, 10000, strength);

            bool holdingTouch = (HeldField?.GetValue(instance) is true) || (TriggerField?.GetValue(instance) is true) || instance?.Feedback == PointerFeedback.Hold;
            if (holdingTouch) // Click-Release-Click and Hold
                switch (button)
                {
                    case 0: // Left (Hold & Double Click)
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        break;
                    case 1: // Middle
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        break;
                    case 2: // Right
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        break;
                }
            else // Double-Click
                switch (button)
                {
                    case 0: // Left
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, 0);
                        break;
                    case 1: // Middle
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_MIDDLEUP, 0, 0, 0, 0);
                        break;
                    case 2: // Right
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                        mouse_event(MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                        break;
                }

            DisplayCheckmark(state);
        }

        private static async void DisplayCheckmark(DoubleClickState state)
        {
            state.IsCheckmark = true;
            await Task.Delay(300);
            state.IsCheckmark = false;
        }

        /// <summary>
        /// Freezes pointer for the duration of the Windows double-click delay time.
        /// </summary>
        /// <param name="instance"></param>
        /// <param name="state"></param>
        private static async void FreezePointerForDoubleClick(ControllerPointer instance, DoubleClickState state)
        {
            float xsoDelayMs = XSOverlayHelper.Settings.DoubleClickDelay * 1000f;
            if (xsoDelayMs >= Clicker.WinDoubleClickTime)
                return;

            // Track the current session ID to allow breaking out when a double-click or new click occurs
            int currentSession = Interlocked.Increment(ref state.FreezeSessionId);

            FreezePointer(instance);

            IXrRuntime runtime = XSOverlayHelper.Runtime;
            if (runtime != null)
            {
                TrackedPose aimPose = runtime.GetAimPose(instance.Hand);
                if (aimPose.Valid)
                    state.InitialLockDirection = OverlayIntersection.AimDirection(aimPose.Transform);
            }

            int elapsed = 0;
            int stepMs = 16;
            int totalDelay = Clicker.WinDoubleClickTime;

            // Poll periodically until double-click window expires, pointer moves too far, or session is canceled
            while (elapsed < totalDelay)
            {
                await Task.Delay(stepMs);
                elapsed += stepMs;

                if (state.FreezeSessionId != currentSession)
                    break;

                if (runtime != null && state.InitialLockDirection != Vector3.Zero && IsAngleExceeded(instance, runtime, state.InitialLockDirection))
                    break;
            }

            // Only restore normal pointer state if this freeze session was not canceled or superseded
            if (state.FreezeSessionId == currentSession)
                UnfreezePointer(instance);
        }

        private static void FreezePointer(ControllerPointer instance)
        {
            if ((instance?.VisualTarget ?? instance?.InteractionTarget) is DesktopOverlay desktopOverlay)
            {
                FrozenSourceField?.SetValue(instance, new int?(desktopOverlay.Capture.SourceId));
                FrozenUntilField?.SetValue(instance, double.PositiveInfinity);
            }
        }

        private static void UnfreezePointer(ControllerPointer instance)
        {
            FrozenSourceField?.SetValue(instance, null);
            FrozenUntilField?.SetValue(instance, double.NegativeInfinity);
        }

        private static void SnapAndMovePointer(ControllerPointer instance, DoubleClickState state)
        {
            ValueTuple<int, int> snappedPoint = new((int)state.LastDesktopCoordinates.X, (int)state.LastDesktopCoordinates.Y);
            PressedDesktopPointField?.SetValue(instance, snappedPoint);
            if (instance?.InteractionTarget?.Input is XSOverlay.Platform.IDesktopMouseTarget desktopMouse)
                desktopMouse.DesktopMouse(XSOverlay.Platform.MouseAction.Move, snappedPoint.Item1, snappedPoint.Item2, XSOverlay.Platform.MouseButton.Left);
        }

        private static bool IsAngleExceeded(ControllerPointer instance, IXrRuntime runtime, Vector3 initialLockDirection)
        {
            if (instance == null || runtime == null)
                return false;

            TrackedPose aimPose = runtime.GetAimPose(instance.Hand);
            if (!aimPose.Valid)
                return false;

            Vector3 currentDir = OverlayIntersection.AimDirection(aimPose.Transform);
            float angleDelta = MathF.Acos(Math.Clamp(Vector3.Dot(currentDir, initialLockDirection), -1f, 1f)) * (180f / MathF.PI);

            return angleDelta > 1.0f;
        }

        private static DesktopCursorImage CreateLoadingCursor(float progress)
        {
            int index = Math.Clamp((int)(progress * 20f), 0, 20);
            if (cachedLoadingCursors[index] != null)
                return cachedLoadingCursors[index]!;

            float quantizedProgress = index / 20f;
            int size = 32;
            using Bitmap bmp = new(size, size);
            using Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using (Pen bgPen = new(Color.FromArgb(120, 0, 0, 0), 4))
            {
                g.DrawEllipse(bgPen, 4, 4, size - 8, size - 8);
            }

            float sweepAngle = Math.Clamp(quantizedProgress * 360f, 0f, 360f);
            Color accent = XSOverlayHelper.GetAccentColor();

            using (Pen outlinePen = new(Color.Black, 5))
            {
                outlinePen.StartCap = LineCap.Round;
                outlinePen.EndCap = LineCap.Round;
                g.DrawArc(outlinePen, 4, 4, size - 8, size - 8, -90f, sweepAngle);
            }

            using (Pen progPen = new(accent, 3))
            {
                progPen.StartCap = LineCap.Round;
                progPen.EndCap = LineCap.Round;
                g.DrawArc(progPen, 4, 4, size - 8, size - 8, -90f, sweepAngle);
            }

            cachedLoadingCursors[index] = BitmapToCursorImage(bmp, size / 2, size / 2);
            return cachedLoadingCursors[index]!;
        }

        private static DesktopCursorImage CreateCheckmarkCursor()
        {
            if (cachedCheckmarkCursor != null)
                return cachedCheckmarkCursor;

            int size = 32;
            using Bitmap bmp = new(size, size);
            using Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            Color accent = XSOverlayHelper.GetAccentColor();
            using (Brush bgBrush = new SolidBrush(Color.FromArgb(200, accent.R, accent.G, accent.B)))
            {
                g.FillEllipse(bgBrush, 2, 2, size - 4, size - 4);
            }

            using (Pen outlinePen = new(Color.Black, 5))
            {
                outlinePen.StartCap = LineCap.Round;
                outlinePen.EndCap = LineCap.Round;
                g.DrawLine(outlinePen, 9, 16, 14, 21);
                g.DrawLine(outlinePen, 14, 21, 23, 11);
            }

            using (Pen checkPen = new(Color.White, 3))
            {
                checkPen.StartCap = LineCap.Round;
                checkPen.EndCap = LineCap.Round;
                g.DrawLine(checkPen, 9, 16, 14, 21);
                g.DrawLine(checkPen, 14, 21, 23, 11);
            }

            cachedCheckmarkCursor = BitmapToCursorImage(bmp, size / 2, size / 2);
            return cachedCheckmarkCursor;
        }

        private static DesktopCursorImage BitmapToCursorImage(Bitmap bmp, int hotX, int hotY)
        {
            int w = bmp.Width;
            int h = bmp.Height;
            byte[] pixels = new byte[w * h * 4];

            System.Drawing.Imaging.BitmapData data = bmp.LockBits(
                new Rectangle(0, 0, w, h),
                System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);

            Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            bmp.UnlockBits(data);

            return new DesktopCursorImage(w, h, hotX, hotY, pixels, new Size(w, h));
        }

        public static bool IsEnabled()
        {
            return XConfig.DoubleClickConfirm.Value && XSOverlayHelper.Settings.InputMethod == 1;
        }
    }
}
