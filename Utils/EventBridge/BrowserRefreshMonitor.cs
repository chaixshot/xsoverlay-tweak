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
        private static bool isInitialized = false;

        public static event Action<string, BrowserOverlay, IBrowserSession> PageLoaded;

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PrepareStartup")]
        [HarmonyPostfix]
        public static void InitWorkspaceEvents(object __instance)
        {
            if (isInitialized)
                return;
            isInitialized = true;

            try
            {
                EventInfo navEvent = AccessTools.Event(__instance.GetType(), "NavigationChanged");
                if (navEvent != null)
                {
                    MethodInfo handlerMethod = typeof(BrowserRefreshMonitor).GetMethod(nameof(HandleNavigationChanged), BindingFlags.NonPublic | BindingFlags.Static);
                    MethodInfo addMethod = navEvent.GetAddMethod(true);
                    if (handlerMethod != null && addMethod != null)
                    {
                        Delegate handler = Delegate.CreateDelegate(navEvent.EventHandlerType, handlerMethod);
                        addMethod.Invoke(__instance, [handler]);
                        Logger.Info("Successfully subscribed to OverlayWorkspace.NavigationChanged event.");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed subscribing to NavigationChanged event");
            }

            try
            {
                Type remoteSessionType = AccessTools.TypeByName("XSOverlay.Browser.Cef.RemoteBrowserSession");
                if (remoteSessionType != null)
                {
                    MethodInfo receiveMethod = AccessTools.Method(remoteSessionType, "Receive");
                    if (receiveMethod != null)
                    {
                        Harmony harmony = new Harmony(MyPluginInfo.PLUGIN_GUID);
                        harmony.Patch(receiveMethod, prefix: new HarmonyMethod(typeof(BrowserRefreshMonitor), nameof(OnRemoteBrowserReceive)));
                        Logger.Info("Successfully patched RemoteBrowserSession.Receive for browser refresh monitoring.");
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed patching RemoteBrowserSession.Receive");
            }
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "OpenPage")]
        [HarmonyPostfix]
        public static void OnOpenPage(string name, BrowserOverlay __result)
        {
            if (__result?.Browser is IBrowserSession session)
            {
                JsExecutor.ClearSession(session);
                PageLoaded?.Invoke(name, __result, session);
            }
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

                        if (loading)
                        {
                            // Page reload/navigation started: clear ExecuteOnce keys so scripts can re-inject
                            JsExecutor.ClearSession(__instance);
                        }
                        else
                        {
                            // Page reload/navigation finished: trigger PageLoaded for this session
                            TriggerPageLoadedForSession(__instance);
                        }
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

        private static void HandleNavigationChanged(string sender, NavigationState navigation)
        {
            if (GetSessionForSender(sender) is IBrowserSession session)
            {
                if (navigation.Loading)
                {
                    JsExecutor.ClearSession(session);
                    return;
                }
            }

            if (navigation.Loading)
                return; // Wait until page finishes loading / refreshing

            try
            {
                object workspace = XSOverlayHelper.Workspace;
                if (workspace == null)
                    return;
                Type wsType = workspace.GetType();

                FieldInfo viewsField = AccessTools.Field(wsType, "views");
                if (viewsField?.GetValue(workspace) is IDictionary viewsDict)
                {
                    foreach (DictionaryEntry entry in viewsDict)
                    {
                        if (entry.Key is string name && entry.Value is BrowserOverlay overlay && overlay.Browser is IBrowserSession currentSession)
                        {
                            if (string.Equals(name, sender, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentSession.Address, navigation.Url, StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(currentSession.Navigation.Url, navigation.Url, StringComparison.OrdinalIgnoreCase))
                            {
                                PageLoaded?.Invoke(name, overlay, currentSession);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "HandleNavigationChanged error");
            }
        }

        private static IBrowserSession GetSessionForSender(string sender)
        {
            try
            {
                object workspace = XSOverlayHelper.Workspace;
                if (workspace == null)
                    return null;

                FieldInfo viewsField = AccessTools.Field(workspace.GetType(), "views");
                if (viewsField?.GetValue(workspace) is IDictionary viewsDict)
                {
                    foreach (DictionaryEntry entry in viewsDict)
                    {
                        if (entry.Key is string name && string.Equals(name, sender, StringComparison.OrdinalIgnoreCase) && entry.Value is BrowserOverlay overlay)
                        {
                            return overlay.Browser;
                        }
                    }
                }
            }
            catch { }
            return null;
        }
    }
}
