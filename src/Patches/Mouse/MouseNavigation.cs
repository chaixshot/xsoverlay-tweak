using HarmonyLib;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using XSOverlay.Graphics;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.XsoHelper;

namespace xsoverlay_tweak.Patches.Mouse
{
    [HarmonyPatch]
    internal class MouseNavigation
    {
        [DllImport("user32.dll")]
        private static extern void mouse_event(uint dwFlags, int dx, int dy, uint dwData, int dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, int dwExtraInfo);

        private const uint MOUSEEVENTF_XDOWN = 0x0080;
        private const uint MOUSEEVENTF_XUP = 0x0100;
        private const uint XBUTTON1 = 0x0001;
        private const uint XBUTTON2 = 0x0002;

        private const byte VK_MENU = 0x12;
        private const byte VK_LEFT = 0x25;
        private const byte VK_RIGHT = 0x27;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private static readonly (string ActionPath, TrackedRole Role, Action Navigate)[] NavBindings =
        [
            ("/actions/xsoverlay/in/MouseBack", TrackedRole.LeftHand, SimulateBackNavigation),
            ("/actions/xsoverlay/in/MouseBack", TrackedRole.RightHand, SimulateBackNavigation),
            ("/actions/xsoverlay/in/MouseForward", TrackedRole.LeftHand, SimulateForwardNavigation),
            ("/actions/xsoverlay/in/MouseForward", TrackedRole.RightHand, SimulateForwardNavigation),
        ];
        private static readonly bool[] NavPressedLast = new bool[NavBindings.Length];

        private static bool isLeftArrow;
        private static bool isRightArrow;

        private static bool isInitialized;

        [HarmonyPrepare]
        public static void Prepare() // Execute before XSOverlay started to make sure new action.json will load.
        {
            if (isInitialized)
                return;
            isInitialized = true;

            ApplySteamVRActionBinding();
        }

        [HarmonyPatch(typeof(XSOverlay.Graphics.DesktopCursor), nameof(XSOverlay.Graphics.DesktopCursor.Map))]
        [HarmonyPrefix]
        public static void ChangeCursorOverlayTexture(ref DesktopCursorImage image)
        {
            if (!IsEnabled() || (!isLeftArrow && !isRightArrow))
                return;

            try
            {
                image = isLeftArrow ? CreateLeftArrowCursor() : CreateRightArrowCursor();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed overriding cursor image in MouseNavigation.ChangeCursorOverlayTexture");
            }
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPostfix]
        public static void CheckMouseNavigationActions(ControllerPointer pointer)
        {
            if (!IsEnabled() || pointer == null)
                return;

            IOverlayContent target = pointer.Hovered ?? pointer.VisualTarget;
            if (target is not DesktopOverlay)
                return;

            for (int i = 0; i < NavBindings.Length; i++)
            {
                var (actionPath, role, navigate) = NavBindings[i];
                ActionValue action = XSOverlayHelper.Runtime.GetAction(actionPath, role);
                if (!action.Active)
                    continue;

                bool pressed = action.Value.X > 0.5f;
                if (pressed && !NavPressedLast[i])
                {
                    navigate();
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, role, 7000, XSOverlayHelper.Settings.HapticsStrength);
                }

                NavPressedLast[i] = pressed;
            }
        }

        private static void SimulateBackNavigation()
        {
            DisplayLeftArrow();

            if (XConfig.MouseNavigation.Value == 2)
            {
                keybd_event(VK_MENU, 0, 0, 0);
                keybd_event(VK_LEFT, 0, 0, 0);
                keybd_event(VK_LEFT, 0, KEYEVENTF_KEYUP, 0);
                keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, 0);
            }
            else
            {
                mouse_event(MOUSEEVENTF_XDOWN, 0, 0, XBUTTON1, 0);
                mouse_event(MOUSEEVENTF_XUP, 0, 0, XBUTTON1, 0);
            }
        }

        private static void SimulateForwardNavigation()
        {
            DisplayRightArrow();

            if (XConfig.MouseNavigation.Value == 2)
            {
                keybd_event(VK_MENU, 0, 0, 0);
                keybd_event(VK_RIGHT, 0, 0, 0);
                keybd_event(VK_RIGHT, 0, KEYEVENTF_KEYUP, 0);
                keybd_event(VK_MENU, 0, KEYEVENTF_KEYUP, 0);
            }
            else
            {
                mouse_event(MOUSEEVENTF_XDOWN, 0, 0, XBUTTON2, 0);
                mouse_event(MOUSEEVENTF_XUP, 0, 0, XBUTTON2, 0);
            }
        }

        private static async void DisplayLeftArrow()
        {
            isLeftArrow = true;
            isRightArrow = false;
            await Task.Delay(300);
            isLeftArrow = false;
        }

        private static async void DisplayRightArrow()
        {
            isRightArrow = true;
            isLeftArrow = false;
            await Task.Delay(300);
            isRightArrow = false;
        }

        private static DesktopCursorImage CreateLeftArrowCursor()
        {
            int size = 32;
            using Bitmap bmp = new(size, size);
            using Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            Color accent = XSOverlayHelper.GetAccentColor();
            using Brush bgBrush = new SolidBrush(Color.FromArgb(200, accent.R, accent.G, accent.B));
            g.FillEllipse(bgBrush, 2, 2, size - 4, size - 4);

            using Pen outlinePen = new(Color.Black, 5);
            outlinePen.StartCap = LineCap.Round;
            outlinePen.EndCap = LineCap.Round;
            g.DrawLine(outlinePen, 20, 16, 11, 16);
            g.DrawLine(outlinePen, 11, 16, 16, 11);
            g.DrawLine(outlinePen, 11, 16, 16, 21);

            using Pen arrowPen = new(Color.White, 3);
            arrowPen.StartCap = LineCap.Round;
            arrowPen.EndCap = LineCap.Round;
            g.DrawLine(arrowPen, 20, 16, 11, 16);
            g.DrawLine(arrowPen, 11, 16, 16, 11);
            g.DrawLine(arrowPen, 11, 16, 16, 21);

            return BitmapToCursorImage(bmp, size / 2, size / 2);
        }

        private static DesktopCursorImage CreateRightArrowCursor()
        {
            int size = 32;
            using Bitmap bmp = new(size, size);
            using Graphics g = Graphics.FromImage(bmp);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            Color accent = XSOverlayHelper.GetAccentColor();
            using Brush bgBrush = new SolidBrush(Color.FromArgb(200, accent.R, accent.G, accent.B));
            g.FillEllipse(bgBrush, 2, 2, size - 4, size - 4);

            using Pen outlinePen = new(Color.Black, 5);
            outlinePen.StartCap = LineCap.Round;
            outlinePen.EndCap = LineCap.Round;
            g.DrawLine(outlinePen, 12, 16, 21, 16);
            g.DrawLine(outlinePen, 21, 16, 16, 11);
            g.DrawLine(outlinePen, 21, 16, 16, 21);

            using Pen arrowPen = new(Color.White, 3);
            arrowPen.StartCap = LineCap.Round;
            arrowPen.EndCap = LineCap.Round;
            g.DrawLine(arrowPen, 12, 16, 21, 16);
            g.DrawLine(arrowPen, 21, 16, 16, 11);
            g.DrawLine(arrowPen, 21, 16, 16, 21);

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

            return new DesktopCursorImage(w, h, hotX, hotY, pixels, new Size(w, h));
        }

        public static void ApplySteamVRActionBinding()
        {
            try
            {
                string[] candidatePaths = [
                    Path.Combine(AppContext.BaseDirectory, "..", "..", "XSOverlay_Data", "StreamingAssets", "SteamVR", "actions.json"),
                    Path.Combine(AppContext.BaseDirectory, "..", "..", "SharedAssets", "SteamVR", "actions.json"),
                    Path.Combine(AppContext.BaseDirectory, "SharedAssets", "SteamVR", "actions.json")
                ];

                foreach (string relativePath in candidatePaths)
                {
                    string filePath = Path.GetFullPath(relativePath);
                    if (!File.Exists(filePath))
                        continue;

                    string json = File.ReadAllText(filePath);

                    if (JsonNode.Parse(json) is not JsonObject root)
                        continue;

                    string[] paths = ["/actions/xsoverlay/in/MouseBack", "/actions/xsoverlay/in/MouseForward"];
                    string[] labels = ["Mouse Back", "Mouse Forward"];

                    if (AreActionsAndLocalizationsExist(root, paths))
                        continue;

                    JsonArray localization = root["localization"] as JsonArray;
                    JsonObject langObject = (localization?.Count > 0 ? localization[0] as JsonObject : null);

                    bool modified = false;
                    for (int i = 0; i < paths.Length; i++)
                    {
                        string path = paths[i];
                        string label = labels[i];

                        if (root["actions"] is JsonArray actionsArr)
                        {
                            bool exists = false;
                            foreach (var node in actionsArr)
                            {
                                if (node is JsonObject obj && obj["name"]?.ToString() == path)
                                {
                                    exists = true;
                                    break;
                                }
                            }
                            if (!exists)
                            {
                                actionsArr.Add(new JsonObject
                                {
                                    ["name"] = path,
                                    ["type"] = "boolean",
                                    ["requirement"] = "optional"
                                });
                                modified = true;
                            }
                        }

                        if (langObject != null && langObject[path] == null)
                        {
                            langObject[path] = label;
                            modified = true;
                        }
                    }

                    if (modified)
                        File.WriteAllText(filePath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed applying SteamVR action binding");
            }
        }

        private static bool AreActionsAndLocalizationsExist(JsonObject root, string[] paths)
        {
            JsonArray localization = root["localization"] as JsonArray;
            JsonObject langObject = (localization?.Count > 0 ? localization[0] as JsonObject : null);

            bool hasAllActions = true;
            if (root["actions"] is JsonArray actions)
            {
                foreach (string path in paths)
                {
                    bool exists = false;
                    foreach (var node in actions)
                    {
                        if (node is JsonObject obj && obj["name"]?.ToString() == path)
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (!exists)
                    {
                        hasAllActions = false;
                        break;
                    }
                }
            }
            else
            {
                hasAllActions = false;
            }

            bool hasAllLocalizations = true;
            if (langObject != null)
            {
                foreach (string path in paths)
                {
                    if (langObject[path] == null)
                    {
                        hasAllLocalizations = false;
                        break;
                    }
                }
            }
            else
            {
                hasAllLocalizations = false;
            }

            return hasAllActions && hasAllLocalizations;
        }

        private static bool IsEnabled()
        {
            return XConfig.MouseNavigation.Value != 0;
        }
    }
}
