#pragma warning disable CA1416
using HarmonyLib;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using XSOverlay.Graphics;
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
        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);


        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;

        private static Vector2 lastDesktopCoordinates = Vector2.Zero;
        private static bool subscribed = false;

        private static bool isLoading = false;
        private static bool isCheckmark = false;
        private static float loadProgress = 0f;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PrepareStartup")]
        [HarmonyPostfix]
        public static void Init()
        {
            if (subscribed)
                return;
            subscribed = true;

            Clicker.OnClick += (ControllerPointer instance, Vector2 desktopCoordinate, int button, bool holdingTouch, bool isDoubleClickWin, bool isDoubleClickXSO) =>
            {
                if (!IsEnabled())
                    return;

                if (isDoubleClickWin || isDoubleClickXSO)
                {
                    if (instance?.InteractionTarget?.Input is XSOverlay.Platform.IDesktopMouseTarget desktopMouse)
                        desktopMouse.DesktopMouse(XSOverlay.Platform.MouseAction.Move, (int)lastDesktopCoordinates.X, (int)lastDesktopCoordinates.Y, XSOverlay.Platform.MouseButton.Left);

                    if (isDoubleClickWin)
                        Task.Run(async () =>
                        {
                            isCheckmark = true;
                            await Task.Delay(300);
                            isCheckmark = false;
                        });
                    else
                        ExtraDoubleClickAsync(instance, button, holdingTouch);
                }
                else if (!holdingTouch)
                    lastDesktopCoordinates = desktopCoordinate;
            };
        }

        [HarmonyPatch(typeof(DesktopCursor), "Map")]
        [HarmonyPrefix]
        public static void ChangeCursorOverlayTexture(ref DesktopCursorImage image)
        {
            if (!IsEnabled() || (!isLoading && !isCheckmark))
                return;

            try
            {
                image = isCheckmark ? CreateCheckmarkCursor() : CreateLoadingCursor(loadProgress);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed overriding cursor image in DesktopCursor.Map");
            }
        }

        private static async void ExtraDoubleClickAsync(ControllerPointer instance, int button, bool holdingTouch)
        {
            int totalDelay = Clicker.WinDoubleClickTime;
            int stepMs = 16;
            int elapsed = 0;

            isLoading = true;
            loadProgress = 0f;

            while (elapsed < totalDelay)
            {
                await Task.Delay(stepMs);
                elapsed += stepMs;
                loadProgress = Math.Clamp((float)elapsed / totalDelay, 0f, 1f);

                if (instance?.InteractionTarget?.Input is XSOverlay.Platform.IDesktopMouseTarget desktopMouse)
                    desktopMouse.DesktopMouse(XSOverlay.Platform.MouseAction.Move, (int)lastDesktopCoordinates.X, (int)lastDesktopCoordinates.Y, XSOverlay.Platform.MouseButton.Left);
            }

            isLoading = false;
            isCheckmark = true;


            float strength = Math.Clamp(XConfig.DoubleClickHaptic.Value / 100f, 0f, 1f);
            HapticFeedback.Pulse(XSOverlayHelper.Runtime, instance.Hand, 3000, strength);

            if (!holdingTouch)
            {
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
            }
            else
            {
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
            }

            await Task.Delay(300);
            isCheckmark = false;
        }

        private static DesktopCursorImage CreateLoadingCursor(float progress)
        {
            int size = 32;
            using Bitmap bmp = new(size, size);
            using Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using Pen bgPen = new(Color.FromArgb(120, 0, 0, 0), 4);
            g.DrawEllipse(bgPen, 4, 4, size - 8, size - 8);

            using Pen progPen = new(Color.FromArgb(255, 0, 180, 255), 4);
            float sweepAngle = Math.Clamp(progress * 360f, 0f, 360f);
            g.DrawArc(progPen, 4, 4, size - 8, size - 8, -90f, sweepAngle);

            return BitmapToCursorImage(bmp, size / 2, size / 2);
        }

        private static DesktopCursorImage CreateCheckmarkCursor()
        {
            int size = 32;
            using Bitmap bmp = new(size, size);
            using Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            using Brush bgBrush = new SolidBrush(Color.FromArgb(200, 0, 200, 100));
            g.FillEllipse(bgBrush, 2, 2, size - 4, size - 4);

            using Pen checkPen = new(Color.White, 3);
            checkPen.StartCap = LineCap.Round;
            checkPen.EndCap = LineCap.Round;
            g.DrawLine(checkPen, 9, 16, 14, 21);
            g.DrawLine(checkPen, 14, 21, 23, 11);

            return BitmapToCursorImage(bmp, size / 2, size / 2);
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

            for (int i = 0; i < pixels.Length; i += 4)
            {
                byte b = pixels[i];
                byte r = pixels[i + 2];
                pixels[i] = r;
                pixels[i + 2] = b;
            }

            return new DesktopCursorImage(w, h, hotX, hotY, pixels, new Size(w, h));
        }

        public static bool IsEnabled()
        {
            return XConfig.DoubleClickConfirm.Value && XSOverlayHelper.Settings.InputMethod == 1;
        }
    }
}
