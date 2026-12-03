using HarmonyLib;
using System;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Overlay
{
    internal class WindowToolbarKeyboard
    {
        private static BrowserOverlay toolbarOverlay;

        private const string ScriptInject = @"
            (function() {
                if (window._xsoKeyboardTimer) clearInterval(window._xsoKeyboardTimer);
                window._xsoKeyboardTimer = setInterval(function() {
                    var bar = document.querySelector('.window-toolbar-bar');
                    if (!bar) return;

                    if (document.getElementById('windowKeyboardButton')) {
                        clearInterval(window._xsoKeyboardTimer);
                        window._xsoKeyboardTimer = null;
                        return;
                    }

                    if (typeof Ui === 'undefined' || typeof Api === 'undefined') {
                        return;
                    }

                    clearInterval(window._xsoKeyboardTimer);
                    window._xsoKeyboardTimer = null;

                    var kbBtn = Ui.CreateIconActionButton(bar, {
                        id: 'windowKeyboardButton',
                        iconClass: 'bi-keyboard-fill',
                        ariaLabel: 'Toggle Keyboard',
                        tooltipKey: 'Keyboard',
                        onClick: () => Api.Send('Keyboard', null, null),
                    });

                    var btnElement = kbBtn.button || kbBtn;
                    var settingsBtn = document.getElementById('windowSettingsButton');
                    if (settingsBtn) {
                        bar.insertBefore(btnElement, settingsBtn);
                    } else {
                        bar.appendChild(btnElement);
                    }
                }, 50);
            })();";

        private const string ScriptRemove = @"
            (function() {
                if (window._xsoKeyboardTimer) {
                    clearInterval(window._xsoKeyboardTimer);
                    window._xsoKeyboardTimer = null;
                }
                var btn = document.getElementById('windowKeyboardButton');
                if (btn) btn.remove();
            })();";

        static WindowToolbarKeyboard()
        {
            XConfig.WindowToolbarKeyboard?.SettingChanged += (sender, args) =>
            {
                Logger.Info($"SettingChanged: {IsEnabled()}");
                ApplyOrRemoveToolbarKeyboard();
            };
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "OpenPage")]
        [HarmonyPostfix]
        public static void CaptureToolbarOverlay(string name, BrowserOverlay __result)
        {
            if (string.Equals(name, "WindowToolbar", StringComparison.OrdinalIgnoreCase) && __result != null)
            {
                toolbarOverlay = __result;
                ApplyOrRemoveToolbarKeyboard();
            }
        }

        public static void ApplyOrRemoveToolbarKeyboard()
        {
            IBrowserSession session = toolbarOverlay.Browser;
            if (session == null) return;

            bool enable = IsEnabled();
            string key = enable ? "WindowToolbarKeyboard_Inject" : "WindowToolbarKeyboard_Remove";

            if (enable) JsExecutor.ResetKey(session, "WindowToolbarKeyboard_Remove");
            else JsExecutor.ResetKey(session, "WindowToolbarKeyboard_Inject");

            string script = enable ? ScriptInject : ScriptRemove;
            JsExecutor.ExecuteOnce(session, key, script, delayMs: 0, logTag: "WindowToolbarKeyboard");
        }

        private static bool IsEnabled()
        {
            return XConfig.WindowToolbarKeyboard.Value;
        }
    }
}
