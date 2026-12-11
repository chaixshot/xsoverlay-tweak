using HarmonyLib;
using System;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Wrist
{
    [HarmonyPatch]
    internal class WristStateRestore
    {
        private static bool isPrepared = false;

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            CustomAPI.OnCommandReceived += (instance, message, command, jsonData) =>
            {
                if (!IsEnabled())
                    return;

                if (string.Equals(command, "Tweak_TogglePerformanceStats", StringComparison.OrdinalIgnoreCase))
                {
                    var payload = System.Text.Json.JsonSerializer.Deserialize<CustomAPI.ToggleMediaPlayerPayload>(jsonData ?? "{}");
                    CustomSettings.Settings.IsPerformanceMonitorOpened = payload.Visible;
                    CustomSettings.SaveSettings();
                }

                if (string.Equals(command, "Tweak_ToggleMediaPlayer", StringComparison.OrdinalIgnoreCase))
                {
                    var payload = System.Text.Json.JsonSerializer.Deserialize<CustomAPI.ToggleMediaPlayerPayload>(jsonData ?? "{}");
                    if (payload.ByClick)
                    {
                        CustomSettings.Settings.IsMediaPlayerOpened = payload.Visible;
                        CustomSettings.SaveSettings();
                    }
                }
            };

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "Wrist", StringComparison.OrdinalIgnoreCase))
                    RestoreWristState(overlay);
            };
        }

        public static void RestoreWristState(BrowserOverlay overlay)
        {
            if (!IsEnabled())
                return;

            IBrowserSession session = overlay.Browser;
            if (session == null)
                return;

            string perfOpen = CustomSettings.Settings.IsPerformanceMonitorOpened ? "true" : "false";
            string mediaOpen = CustomSettings.Settings.IsMediaPlayerOpened ? "true" : "false";

            string jsCode = $@"
                (function restoreWristToolbarState() {{
                    if (window.toolbarContext) {{
                        const ctx = window.toolbarContext;

                        if ({perfOpen} && !ctx.state?.ShowPerformanceMonitor) {{
                            if (ctx.state?.MiniToolbar?.PerformanceStats) {{
                                ctx.state.MiniToolbar.PerformanceStats.click();
                            }} else if (ctx.api?.Send) {{
                                ctx.api.Send('TogglePerformanceStats', null, null);
                            }}
                        }}

                        if ({mediaOpen} && !ctx.state?.ShowMediaPlayer) {{
                            if (typeof ctx.onToggleMediaPlayer === 'function') {{
                                ctx.onToggleMediaPlayer();
                            }} else if (ctx.state?.MiniToolbar?.MediaPlayer) {{
                                ctx.state.MiniToolbar.MediaPlayer.click();
                            }}
                        }}
                    }} else {{
                        setTimeout(restoreWristToolbarState, 50);
                    }}
                }})();";

            JsExecutor.Execute(session, jsCode, delayMs: 0, logTag: "WristStateRestore");
        }

        private static bool IsEnabled()
        {
            return XConfig.WristStateRestore.Value;
        }
    }
}
