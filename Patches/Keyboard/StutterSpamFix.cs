using HarmonyLib;
using System.Collections.Generic;
using System.Diagnostics;
using WindowsInput.Native;
using XSOverlay;
using XSOverlay.Websockets.API;

namespace xsoverlay_tweak.Patches.Keyboard
{
    [HarmonyPatch]
    internal class StutterSpamFix
    {
        private static long lastPointerClickTicks = 0;
        private static long lastKeyboardEventTicks = 0;
        private static string lastKeyboardJson = "";

        private static readonly AccessTools.FieldRef<InputManager, HashSet<VirtualKeyCode>> heldKeysRef = AccessTools.FieldRefAccess<InputManager, HashSet<VirtualKeyCode>>("_heldKeys");
        private static readonly AccessTools.FieldRef<InputManager, HashSet<VirtualKeyCode>> webHeldKeysRef = AccessTools.FieldRefAccess<InputManager, HashSet<VirtualKeyCode>>("_webHeldKeys");
        private static readonly AccessTools.FieldRef<InputManager, HashSet<VirtualKeyCode>> stickyKeysRef = AccessTools.FieldRefAccess<InputManager, HashSet<VirtualKeyCode>>("_stickyKeys");
        private static readonly AccessTools.FieldRef<InputManager, HashSet<VirtualKeyCode>> webStickyKeysRef = AccessTools.FieldRefAccess<InputManager, HashSet<VirtualKeyCode>>("_webStickyKeys");

        [HarmonyPatch(typeof(Raycaster), "SendWebViewPressDown")]
        [HarmonyPostfix]
        public static void TrackWebViewPressStart(Raycaster __instance, bool __result)
        {
            if (!IsEnable() || !__result) return;
            lastPointerClickTicks = Stopwatch.GetTimestamp();
        }

        [HarmonyPatch(typeof(Raycaster), "CompleteCapturedWebViewPress")]
        [HarmonyPostfix]
        public static void ReleaseKeysOnWebViewPressComplete(Raycaster __instance, bool __result)
        {
            if (!IsEnable()) return;
            lastPointerClickTicks = Stopwatch.GetTimestamp();
            ReleaseNonModifierHeldKeys();
        }

        [HarmonyPatch(typeof(Raycaster), "CancelActiveWebViewPress")]
        [HarmonyPostfix]
        public static void ReleaseKeysOnWebViewPressCancel()
        {
            if (!IsEnable()) return;
            lastPointerClickTicks = Stopwatch.GetTimestamp();
            ReleaseNonModifierHeldKeys();
        }

        [HarmonyPatch(typeof(Raycaster), "PublishWebViewCursorInput")]
        [HarmonyPostfix]
        public static void TrackCursorInputAndReleaseKeys(string phase)
        {
            if (!IsEnable()) return;

            switch (phase)
            {
                case "down":
                    lastPointerClickTicks = Stopwatch.GetTimestamp();
                    break;
                case "up":
                case "cancel":
                    lastPointerClickTicks = Stopwatch.GetTimestamp();
                    ReleaseNonModifierHeldKeys();
                    break;
            }
        }

        [HarmonyPatch(typeof(Raycaster), "ApplyPointerPressUpdate")]
        [HarmonyPostfix]
        public static void TrackPointerPressUpdate()
        {
            if (!IsEnable()) return;
            lastPointerClickTicks = Stopwatch.GetTimestamp();
        }

        [HarmonyPatch(typeof(Raycaster), "SendCapturedPressClick")]
        [HarmonyPostfix]
        public static void TrackCapturedPressClick()
        {
            if (!IsEnable()) return;
            lastPointerClickTicks = Stopwatch.GetTimestamp();
        }

        [HarmonyPatch(typeof(ApiHandler), "OnSendKeyboardEvent")]
        [HarmonyPrefix]
        public static bool BlockStaleOrSpamKeyboardEvents(string jsonData)
        {
            if (!IsEnable()) return true;

            // Block if no physical pointer interaction has occurred
            if (lastPointerClickTicks == 0)
                return false;

            long now = Stopwatch.GetTimestamp();

            // Time since last physical pointer interaction (allows 150ms for low FPS in GPU-heavy worlds)
            double pointerElapsedMs = (now - lastPointerClickTicks) * 1000.0 / Stopwatch.Frequency;
            if (pointerElapsedMs > 150.0)
                return false;

            // Debounce duplicate WebView API flushes arriving within < 20ms for identical key payload
            double eventElapsedMs = (now - lastKeyboardEventTicks) * 1000.0 / Stopwatch.Frequency;
            if (jsonData == lastKeyboardJson && eventElapsedMs < 20.0)
                return false;

            lastKeyboardEventTicks = now;
            lastKeyboardJson = jsonData;

            return true;
        }

        private static void ReleaseNonModifierHeldKeys()
        {
            InputManager manager = InputManager.Instance;
            if (manager == null) return;

            try
            {
                HashSet<VirtualKeyCode> heldKeys = heldKeysRef(manager);
                HashSet<VirtualKeyCode> webHeldKeys = webHeldKeysRef(manager);
                HashSet<VirtualKeyCode> stickyKeys = stickyKeysRef(manager);
                HashSet<VirtualKeyCode> webStickyKeys = webStickyKeysRef(manager);

                List<VirtualKeyCode> toRelease = [];

                if (heldKeys != null)
                {
                    foreach (VirtualKeyCode key in heldKeys)
                    {
                        bool isSticky = (stickyKeys != null && stickyKeys.Contains(key)) || (webStickyKeys != null && webStickyKeys.Contains(key));
                        if (!IsModifierKey(key) && !isSticky)
                            toRelease.Add(key);
                    }
                }

                if (webHeldKeys != null)
                {
                    foreach (VirtualKeyCode key in webHeldKeys)
                    {
                        bool isSticky = (stickyKeys != null && stickyKeys.Contains(key)) || (webStickyKeys != null && webStickyKeys.Contains(key));
                        if (!IsModifierKey(key) && !isSticky && !toRelease.Contains(key))
                            toRelease.Add(key);
                    }
                }

                foreach (VirtualKeyCode key in toRelease)
                {
                    InputManager.sim.Keyboard.KeyUp(key);
                    heldKeys?.Remove(key);
                    webHeldKeys?.Remove(key);
                }
            }
            catch { }
        }

        private static bool IsModifierKey(VirtualKeyCode code)
        {
            switch (code)
            {
                case VirtualKeyCode.SHIFT:
                case VirtualKeyCode.LSHIFT:
                case VirtualKeyCode.RSHIFT:
                case VirtualKeyCode.CONTROL:
                case VirtualKeyCode.LCONTROL:
                case VirtualKeyCode.RCONTROL:
                case VirtualKeyCode.MENU:
                case VirtualKeyCode.LMENU:
                case VirtualKeyCode.RMENU:
                case VirtualKeyCode.LWIN:
                case VirtualKeyCode.RWIN:
                case VirtualKeyCode.CAPITAL:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsEnable()
        {
            return XConfig.StutterSpamFix.Value;
        }
    }
}
