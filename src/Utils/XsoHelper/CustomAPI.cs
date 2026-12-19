using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    [HarmonyPatch]
    internal class CustomAPI
    {
        private static bool isPrepared = false;

        public static event Action<object, object, string, string> OnCommandReceived;

        private static PropertyInfo senderPropCache;
        public static PropertyInfo SenderProp(object obj) => senderPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Sender") : null);

        private static PropertyInfo commandPropCache;
        private static PropertyInfo CommandProp(object obj) => commandPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Command") : null);

        private static PropertyInfo jsonDataPropCache;
        private static PropertyInfo JsonDataProp(object obj) => jsonDataPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "JsonData") : null);

        private static FieldInfo unhandledFieldCache;
        private static FieldInfo UnhandledField(object hostCommands) => unhandledFieldCache ??= (hostCommands != null ? AccessTools.Field(hostCommands.GetType(), "unhandled") : null);

        private static MethodInfo replyMethodCache;
        public static MethodInfo ReplyMethod(object hostCommands) => replyMethodCache ??= (hostCommands != null ? AccessTools.Method(hostCommands.GetType(), "Reply", [typeof(string), typeof(string), typeof(object), typeof(string), typeof(string)]) : null);

        public class ToggleMediaPlayerPayload
        {
            public bool Visible { get; set; }
            public bool ByClick { get; set; }
        }

        public class ShortcutPayload
        {
            public string Action { get; set; }
        }

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "Wrist", StringComparison.OrdinalIgnoreCase))
                {
                    InjectWristCustomAPI(overlay);
                }
            };
        }

        [HarmonyPatch("XSOverlay.App.HostCommands", "Dispatch")]
        [HarmonyPrefix]
        public static void HandleCustomApiCommandsOnDispatch(object __instance, object message)
        {
            try
            {
                string command = CommandProp(message)?.GetValue(message) as string;
                string jsonData = JsonDataProp(message)?.GetValue(message) as string;

                if (string.IsNullOrEmpty(command))
                    return;

                switch (command.ToLowerInvariant())
                {
                    case "tweak_togglemediaplayer":
                    case "tweak_toggleperformancestats":
                    case "tweak_windowtoolbarshortcut":
                    case "tweak_requestwindowprocesses":
                    case "tweak_requestnotificationapps":
                        {
                            if (UnhandledField(__instance)?.GetValue(__instance) is HashSet<string> unhandled)
                                lock (unhandled) { unhandled.Add(command); }
                            OnCommandReceived?.Invoke(__instance, message, command, jsonData);
                            break;
                        }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed handling dispatch command");
            }
        }

        public static void InjectWristCustomAPI(BrowserOverlay overlay)
        {
            IBrowserSession session = overlay?.Browser;
            if (session == null)
                return;

            string jsCode = @"
                (function hookWristEvents() {
                    if (window.toolbarContext && typeof window.toolbarContext.onToggleMediaPlayer === 'function') {
                        const ctx = window.toolbarContext;

                        const sendMediaState = (byClick) => {
                            try {
                                const isShown = ctx.state?.ShowMediaPlayer;
                                const payload = JSON.stringify({
                                    Visible: !!isShown,
                                    ByClick: !!byClick
                                });
                                ctx.api.Send('Tweak_ToggleMediaPlayer', payload, null);
                            } catch (e) {
                                console.error('[Tweak Wrist Hook Error]', e);
                            }
                        };

                        if (!ctx.onToggleMediaPlayer._tweakHooked) {
                            const originalToggle = ctx.onToggleMediaPlayer;
                            ctx.onToggleMediaPlayer = function(override) {
                                originalToggle.apply(this, arguments);
                                sendMediaState(true);
                            };
                            ctx.onToggleMediaPlayer._tweakHooked = true;
                        }

                        if (typeof ctx.onThemeMediaPlayer === 'function' && !ctx.onThemeMediaPlayer._tweakHooked) {
                            const originalTheme = ctx.onThemeMediaPlayer;
                            ctx.onThemeMediaPlayer = function(useMediaTheme, sendApiEvent) {
                                const wasShown = ctx.state?.ShowMediaPlayer;
                                originalTheme.apply(this, arguments);
                                const isNowShown = ctx.state?.ShowMediaPlayer;

                                if (wasShown !== isNowShown || (useMediaTheme && isNowShown)) {
                                    sendMediaState(false);
                                }
                            };
                            ctx.onThemeMediaPlayer._tweakHooked = true;
                        }
                    } else {
                        setTimeout(hookWristEvents, 50);
                    }

                    const checkPerformanceButton = () => {
                        const ctx = window.toolbarContext;
                        if (ctx && ctx.state && ctx.state.MiniToolbar && ctx.state.MiniToolbar.PerformanceStats && ctx.api) {
                            const perfBtn = ctx.state.MiniToolbar.PerformanceStats;
                            if (!perfBtn._tweakPerformanceHooked) {
                                perfBtn.addEventListener('click', (e) => {
                                    setTimeout(function () { perfBtn.blur(); }, 150);
                                    try {
                                        const isShown = ctx.state?.ShowPerformanceMonitor;
                                        const payload = JSON.stringify({
                                            Visible: !isShown,
                                            ByClick: true
                                        });
                                        ctx.api.Send('Tweak_TogglePerformanceStats', payload, null);
                                    } catch (err) {
                                        console.error('[Tweak Perf Hook Error]', err);
                                    }
                                }, false);
                                perfBtn._tweakPerformanceHooked = true;
                            }
                        } else {
                            setTimeout(checkPerformanceButton, 50);
                        }
                    };
                    checkPerformanceButton();
                })();";

            JsExecutor.Execute(session, jsCode, delayMs: 0, logTag: "CustomAPI");
        }
    }
}
