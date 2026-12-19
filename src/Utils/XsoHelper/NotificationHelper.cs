using HarmonyLib;
using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    [HarmonyPatch]
    internal class NotificationHelper
    {
        private static object hostCommandsInstance;
        private static MethodInfo publishNotificationMethod;
        private static readonly ConcurrentQueue<string> queuedNotifications = new();

        [HarmonyPatch("XSOverlay.App.HostCommands", "Connect")]
        [HarmonyPostfix]
        public static void OnHostCommandsConnect(object __instance)
        {
            CaptureHostCommands(__instance);
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PrepareStartup")]
        [HarmonyPostfix]
        public static void OnWorkspacePrepareStartup(object __instance)
        {
            FieldInfo hostCommandsField = AccessTools.Field(__instance.GetType(), "hostCommands");
            object hostCommands = hostCommandsField?.GetValue(__instance);
            if (hostCommands != null)
                CaptureHostCommands(hostCommands);
        }

        [HarmonyPatch("XSOverlay.App.HostCommands", "Update")]
        [HarmonyPostfix]
        public static void OnHostCommandsUpdate(object __instance)
        {
            if (hostCommandsInstance == null && __instance != null)
                CaptureHostCommands(__instance);

            if (!queuedNotifications.IsEmpty)
                FlushQueue();
        }

        public static void CaptureHostCommands(object instance)
        {
            if (instance != null && hostCommandsInstance == null)
            {
                hostCommandsInstance = instance;
                publishNotificationMethod = AccessTools.Method(instance.GetType(), "PublishNotification", [typeof(string), typeof(bool)]); Logger.Info("Captured HostCommands instance.");
                FlushQueue();
            }
        }

        public static void Send(string title, string content = "", float timeout = 5f, string icon = "default", string audioPath = "default", float volume = 0.5f, string sourceApp = null, float? height = null, bool useBase64Icon = false)
        {
            var notif = new
            {
                type = 1,
                title = title ?? string.Empty,
                content = content ?? string.Empty,
                timeout = timeout,
                height = height ?? (float)CalculateHeight(content),
                sourceApp = string.IsNullOrWhiteSpace(sourceApp) ? MyPluginInfo.PLUGIN_NAME : sourceApp,
                volume = volume,
                audioPath = audioPath ?? "default",
                icon = icon ?? "default",
                useBase64Icon = useBase64Icon,
                opacity = 1f
            };

            string jsonPayload = JsonSerializer.Serialize(notif);
            queuedNotifications.Enqueue(jsonPayload);
        }

        private static void FlushQueue()
        {
            if (hostCommandsInstance == null || publishNotificationMethod == null)
                return;

            while (queuedNotifications.TryDequeue(out string payload))
            {
                try
                {
                    publishNotificationMethod.Invoke(hostCommandsInstance, [payload, false]);
                }
                catch (Exception ex)
                {

                    Logger.Error(ex, "Failed to send queued notification.");
                }
            }
        }

        private static int CalculateHeight(string content)
        {
            if (string.IsNullOrEmpty(content))
                return 100;

            return content.Length switch
            {
                <= 100 => 100,
                <= 200 => 150,
                <= 300 => 200,
                _ => 250
            };
        }
    }
}
