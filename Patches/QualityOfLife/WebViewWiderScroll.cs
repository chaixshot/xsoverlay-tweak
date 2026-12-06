using HarmonyLib;
using System;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.QualityOfLife
{
    [HarmonyPatch]
    internal class WebViewWiderScroll
    {
        private static bool isisPrepared = false;

        private const string StyleId = "xso-tweak-scrollbar";
        private static BrowserOverlay settingsOverlay;

        private const string CssJs = @"
            (function() {
                if (!document.head)
                    return;
                const id = '" + StyleId + @"';
                let style = document.getElementById(id);
                if (!style) {
                    style = document.createElement('style');
                    style.id = id;
                    document.head.appendChild(style);
                }
                style.textContent = `
                    ::-webkit-scrollbar {
                        width: 17px !important;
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

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isisPrepared)
                return;
            isisPrepared = true;

            XConfig.WebViewWiderScroll.SettingChanged += (sender, args) =>
            {
                ApplyOrRemoveWiderScroll();
            };
            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "Settings", StringComparison.OrdinalIgnoreCase))
                {
                    settingsOverlay = overlay;
                    ApplyOrRemoveWiderScroll();
                }
            };
        }


        public static void ApplyOrRemoveWiderScroll()
        {
            IBrowserSession session = settingsOverlay?.Browser;
            if (session == null)
                return;

            bool enable = IsEnabled();
            string key = enable ? "WiderScroll_Inject" : "WiderScroll_Remove";

            if (enable) JsExecutor.ResetKey(session, "WiderScroll_Remove");
            else JsExecutor.ResetKey(session, "WiderScroll_Inject");

            string script = enable ? CssJs : UndoJs;
            JsExecutor.ExecuteOnce(session, key, script, delayMs: 500, logTag: "WebViewWiderScroll");
        }

        private static bool IsEnabled()
        {
            return XConfig.WebViewWiderScroll.Value;
        }
    }
}
