using HarmonyLib;
using System;
using System.Collections;
using System.Reflection;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;

namespace xsoverlay_tweak.Utils.EventBridge
{
    [HarmonyPatch]
    internal class BrowserRefreshMonitor
    {
        private static bool isPrepared = false;

        public static event Action<string, BrowserOverlay, IBrowserSession> PageLoaded;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PrepareStartup")]
        [HarmonyPostfix]
        public static void InitWorkspaceEvents(object __instance)
        {
            if (isPrepared)
                return;
            isPrepared = true;

            try
            {
                Type remoteSessionType = AccessTools.TypeByName("XSOverlay.Browser.Cef.RemoteBrowserSession");
                if (remoteSessionType != null)
                {
                    Harmony harmony = new(MyPluginInfo.PLUGIN_GUID);

                    MethodInfo receiveMethod = AccessTools.Method(remoteSessionType, "Receive");
                    if (receiveMethod != null)
                    {
                        harmony.Patch(receiveMethod, postfix: new HarmonyMethod(typeof(BrowserRefreshMonitor), nameof(OnRemoteBrowserReceive)));
                        Logger.Info("Successfully patched RemoteBrowserSession.Receive for browser refresh monitoring.");
                    }

                    MethodInfo navigateMethod = AccessTools.Method(remoteSessionType, "Navigate", [typeof(string)]);
                    if (navigateMethod != null)
                    {
                        harmony.Patch(navigateMethod, postfix: new HarmonyMethod(typeof(BrowserRefreshMonitor), nameof(OnSessionNavigate)));
                        Logger.Info("Successfully patched RemoteBrowserSession.Navigate for browser refresh monitoring.");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed patching RemoteBrowserSession methods");
            }
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "OpenPage")]
        [HarmonyPostfix]
        public static void OnOpenPage(string name, BrowserOverlay __result)
        {
            if (__result?.Browser is IBrowserSession session)
            {
                void OnFrame()
                {
                    session.FrameArrived -= OnFrame;
                    PageLoaded?.Invoke(name, __result, session);
                }

                session.FrameArrived -= OnFrame;
                session.FrameArrived += OnFrame;
            }
        }

        public static void OnSessionNavigate(IBrowserSession __instance, string address)
        {
            if (__instance == null)
                return;

            void OnFrame()
            {
                __instance.FrameArrived -= OnFrame;
                TriggerPageLoadedForSession(__instance);
            }

            __instance.FrameArrived -= OnFrame;
            __instance.FrameArrived += OnFrame;
        }

        // Intercept CEF browser messages for page loading & reload completion
        public static void OnRemoteBrowserReceive(IBrowserSession __instance, object message)
        {
            if (__instance == null || message == null)
                return;

            try
            {
                Type msgType = message.GetType();
                PropertyInfo opProp = AccessTools.Property(msgType, "Op");
                PropertyInfo cProp = AccessTools.Property(msgType, "C");

                if (opProp != null && cProp != null)
                {
                    byte opVal = Convert.ToByte(opProp.GetValue(message));
                    if (opVal == 14) // BrowserOp.Navigation
                    {
                        int cVal = Convert.ToInt32(cProp.GetValue(message));
                        bool loading = cVal != 0;

                        if (!loading) // Page reload/navigation finished: trigger PageLoaded for this session
                            TriggerPageLoadedForSession(__instance);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error in RemoteBrowserSession.Receive patch");
            }
        }

        public static void TriggerPageLoadedForSession(IBrowserSession session)
        {
            if (session == null)
                return;

            try
            {
                object workspace = XSOverlayHelper.Workspace;
                if (workspace == null)
                    return;

                FieldInfo viewsField = AccessTools.Field(workspace.GetType(), "views");
                if (viewsField?.GetValue(workspace) is IDictionary viewsDict)
                {
                    foreach (DictionaryEntry entry in viewsDict)
                    {
                        if (entry.Key is string name && entry.Value is BrowserOverlay overlay && overlay.Browser == session)
                        {
                            PageLoaded?.Invoke(name, overlay, session);
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error in TriggerPageLoadedForSession");
            }
        }
    }
}
