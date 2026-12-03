using HarmonyLib;
using System;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Keyboard
{
    internal class KeyboardHoldingIndicator
    {
        private const string StyleId = "KeyboardHoldingIndicator";
        private static BrowserOverlay keyboardOverlay;

        private const string CssJs = @"
            (function() {
                if (!document.head) return;
                const id = '" + StyleId + @"';
                let style = document.getElementById(id);
                if (!style) {
                    style = document.createElement('style');
                    style.id = id;
                    document.head.appendChild(style);
                }
                style.textContent = `
                    /* Key Active & Sticky Shrink Effect */
                    #keyboard-container .key.active,
                    #keyboard-container .key.sticky,
                    #keyboard-container .key.pressed {
                        box-shadow: 0 0 0 2px var(--theme-accent) !important;
                        transform: scale(0.9) !important;
                        scale: 0.9 !important;
                        z-index: 105 !important;
                    }

                    /* Faster press animation */
                    #keyboard-container .keyboard-control {
                        transition: all 0.025s ease-out !important;
                    }

                    /* Override high specificity on button click/press/sticky */
                    #keyboard-container .keyboard-control:active,
                    #keyboard-container .keyboard-control.active,
                    #keyboard-container .keyboard-control.pressed,
                    #keyboard-container .key.active,
                    #keyboard-container .key.sticky {
                        transform: scale(0.9) !important;
                        scale: 0.9 !important;
                        background-color: color-mix(in srgb, var(--theme-hi) 60%, var(--theme-dark)) !important;
                    }
                `;
            })();";

        private const string UndoJs = @"
            (function() {
                const style = document.getElementById('" + StyleId + @"');
                if (style) {
                    style.remove();
                }
            })();";

        static KeyboardHoldingIndicator()
        {
            XConfig.KeyboardHoldingIndicator?.SettingChanged += (sender, args) =>
            {
                ApplyOrRemoveKeyboardHoldingStyle();
            };
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "OpenPage")]
        [HarmonyPostfix]
        public static void CaptureKeyboardOverlay(string name, BrowserOverlay __result)
        {
            if (string.Equals(name, "Keyboard", StringComparison.OrdinalIgnoreCase))
            {
                keyboardOverlay = __result;
                ApplyOrRemoveKeyboardHoldingStyle();
            }
        }

        public static void ApplyOrRemoveKeyboardHoldingStyle()
        {
            if (keyboardOverlay == null)
                return;

            IBrowserSession session = keyboardOverlay.Browser;
            bool enable = IsEnabled();
            string key = enable ? "KeyboardHolding_Css" : "KeyboardHolding_Undo";

            if (enable)
                JsExecutor.ResetKey(session, "KeyboardHolding_Undo");
            else
                JsExecutor.ResetKey(session, "KeyboardHolding_Css");

            string script = enable ? CssJs : UndoJs;
            JsExecutor.ExecuteOnce(session, key, script, delayMs: 500, logTag: "KeyboardHoldingIndicator");
        }

        private static bool IsEnabled()
        {
            return XConfig.KeyboardHoldingIndicator.Value;
        }
    }
}
