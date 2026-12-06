using HarmonyLib;
using System;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;

namespace xsoverlay_tweak.Utils
{
    [HarmonyPatch]
    internal class Notification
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
            if (__instance != null)
            {
                FieldInfo hostCommandsField = AccessTools.Field(__instance.GetType(), "hostCommands");
                object hostCommands = hostCommandsField?.GetValue(__instance);
                if (hostCommands != null)
                    CaptureHostCommands(hostCommands);
            }
        }

        public static void CaptureHostCommands(object instance)
        {
            if (instance != null && hostCommandsInstance == null)
            {
                hostCommandsInstance = instance;
                publishNotificationMethod = AccessTools.Method(
                    instance.GetType(),
                    "PublishNotification",
                    [typeof(string), typeof(bool)]
                );
                Logger.Info("Captured HostCommands instance.");
                FlushQueue();
            }
        }

        public static void Send(string title, string content = "", float timeout = 5f, string icon = "default", string audioPath = "default", float volume = 0.5f)
        {
            var notif = new
            {
                type = 1,
                title = title ?? string.Empty,
                content = content ?? string.Empty,
                timeout = timeout,
                height = (float)CalculateHeight(content),
                sourceApp = MyPluginInfo.PLUGIN_NAME,
                volume = volume,
                audioPath = audioPath ?? "default",
                icon = icon ?? "default",
                opacity = 1f
            };

            string jsonPayload = JsonSerializer.Serialize(notif);

            if (hostCommandsInstance != null && publishNotificationMethod != null)
            {
                try
                {
                    publishNotificationMethod.Invoke(hostCommandsInstance, [jsonPayload, false]);
                }
                catch (Exception ex)
                {
                    Logger.Error(ex, "Failed to send notification directly.");
                }
            }
            else
            {
                queuedNotifications.Enqueue(jsonPayload);
            }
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
            if (string.IsNullOrEmpty(content)) return 100;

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
