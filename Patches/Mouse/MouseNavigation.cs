using HarmonyLib;
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Mouse
{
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

        private static long lastTriggerTick;
        private static bool backLeftPressedLast;
        private static bool backRightPressedLast;
        private static bool fwdLeftPressedLast;
        private static bool fwdRightPressedLast;

        private static bool isInitialized;


        [HarmonyPrepare]
        public static void Prepare() // Execute before XSOverlay started to make sure new action.json will load.
        {
            if (isInitialized)
                return;
            isInitialized = true;

            ApplySteamVRActionBinding();
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "TrackReadouts")]
        [HarmonyPostfix]
        public static void CheckMouseNavigationActions()
        {
            if (!IsEnabled())
                return;

            long now = Environment.TickCount64;
            if (now - lastTriggerTick < 22)
                return; // ~45 FPS limit (22ms)
            lastTriggerTick = now;

            // MouseBack Left
            ActionValue backLeft = XSOverlayHelper.Runtime.GetAction("/actions/xsoverlay/in/MouseBack", TrackedRole.LeftHand);
            if (backLeft.Active)
            {
                bool pressed = backLeft.Value.X > 0.5f;
                if (pressed && !backLeftPressedLast)
                {
                    SimulateBackNavigation();
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.LeftHand, 7000, XSOverlayHelper.Settings.HapticsStrength);
                }
                backLeftPressedLast = pressed;
            }

            // MouseBack Right
            ActionValue backRight = XSOverlayHelper.Runtime.GetAction("/actions/xsoverlay/in/MouseBack", TrackedRole.RightHand);
            if (backRight.Active)
            {
                bool pressed = backRight.Value.X > 0.5f;
                if (pressed && !backRightPressedLast)
                {
                    SimulateBackNavigation();
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.RightHand, 7000, XSOverlayHelper.Settings.HapticsStrength);
                }
                backRightPressedLast = pressed;
            }

            // MouseForward Left
            ActionValue fwdLeft = XSOverlayHelper.Runtime.GetAction("/actions/xsoverlay/in/MouseForward", TrackedRole.LeftHand);
            if (fwdLeft.Active)
            {
                bool pressed = fwdLeft.Value.X > 0.5f;
                if (pressed && !fwdLeftPressedLast)
                {
                    SimulateForwardNavigation();
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.LeftHand, 7000, XSOverlayHelper.Settings.HapticsStrength);
                }
                fwdLeftPressedLast = pressed;
            }

            // MouseForward Right
            ActionValue fwdRight = XSOverlayHelper.Runtime.GetAction("/actions/xsoverlay/in/MouseForward", TrackedRole.RightHand);
            if (fwdRight.Active)
            {
                bool pressed = fwdRight.Value.X > 0.5f;
                if (pressed && !fwdRightPressedLast)
                {
                    SimulateForwardNavigation();
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.RightHand, 7000, XSOverlayHelper.Settings.HapticsStrength);
                }
                fwdRightPressedLast = pressed;
            }
        }

        private static void SimulateBackNavigation()
        {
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

        public static void ApplySteamVRActionBinding()
        {
            try
            {
                string actionsPaths = Path.Combine(AppContext.BaseDirectory, "..", "..", "XSOverlay_Data", "StreamingAssets", "SteamVR", "actions.json");
                string filePath = Path.GetFullPath(actionsPaths);
                if (!File.Exists(filePath))
                    return;

                string json = File.ReadAllText(filePath);

                if (JsonNode.Parse(json) is not JsonObject root)
                    return;

                string[] paths = ["/actions/xsoverlay/in/MouseBack", "/actions/xsoverlay/in/MouseForward"];
                string[] labels = ["Mouse Back", "Mouse Forward"];

                if (AreActionsAndLocalizationsExist(root, paths))
                    return;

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
