using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.XsoHelper;

namespace xsoverlay_tweak.Patches.Setting
{
    [HarmonyPatch]
    internal class SettingPage
    {
        private static bool isPrepared = false;

        private const string SettingPrefix = "XSOverlayTweak.";
        private const string SettingResourceName = "xsoverlay_tweak.src.Patches.Setting.setting.js";
        private const string GitHubRepoUrl = "https://github.com/chaixshot/xsoverlay-tweak";

        private static readonly Dictionary<string, IConfigEntry> ConfigMap = BuildConfigMap();

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "Settings", StringComparison.Ordinal))
                {
                    Logger.Info("Captured Settings BrowserOverlay.");
                    TryInjectSettingJs(overlay);
                }
            };
        }

        private static void TryInjectSettingJs(BrowserOverlay overlay)
        {
            IBrowserSession session = overlay.Browser;
            if (session == null)
                return;

            string script = BuildInjectScript();
            if (string.IsNullOrEmpty(script))
                return;

            JsExecutor.Execute(session, script, delayMs: 0, logTag: "SettingPage");
        }

        [HarmonyPatch(typeof(XSOverlay.Settings.SettingsStore), nameof(XSOverlay.Settings.SettingsStore.Snapshot))]
        [HarmonyPostfix]
        private static void ProvideDefaultTweakSettingsToSnapshot(JsonObject __result)
        {
            foreach ((string key, IConfigEntry entry) in ConfigMap)
            {
                string fullKey = SettingPrefix + key;
                if (__result != null && !__result.ContainsKey(fullKey))
                    __result[fullKey] = ToJsonNode(entry.BoxedValue);
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Settings.SettingsStore), nameof(XSOverlay.Settings.SettingsStore.Set))]
        [HarmonyPrefix]
        private static bool HandleTweakSettingChangesOnSet(string name, string value, ref bool __result)
        {
            if (string.IsNullOrEmpty(name) || !name.StartsWith(SettingPrefix, StringComparison.Ordinal))
                return true;

            string key = name[SettingPrefix.Length..];

            if (TryHandleSpecialSetting(key, ref __result))
                return false;

            if (!ConfigMap.TryGetValue(key, out IConfigEntry entry))
            {
                Logger.Warning($"Unknown setting '{name}'.");
                __result = false;
                return false;
            }

            string serialized = value ?? string.Empty;

            if (entry.TrySetSerializedValue(serialized, raiseEvent: true))
            {
                XConfig.Config?.Save();
                Logger.Info($"Updated {name} = {entry.SerializedValue}");
                __result = true;
            }
            else
            {
                Logger.Warning($"Failed parsing '{serialized}' for {name}.");
                __result = false;
            }

            return false;
        }

        private static Dictionary<string, IConfigEntry> BuildConfigMap()
        {
            var map = new Dictionary<string, IConfigEntry>(StringComparer.OrdinalIgnoreCase);

            foreach (FieldInfo field in typeof(XConfig).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (typeof(IConfigEntry).IsAssignableFrom(field.FieldType) && field.GetValue(null) is IConfigEntry entry)
                {
                    map[field.Name] = entry;

                    if (!string.Equals(field.Name, entry.Key, StringComparison.OrdinalIgnoreCase))
                        map[entry.Key] = entry;
                }
            }

            return map;
        }

        private static bool TryHandleSpecialSetting(string key, ref bool result)
        {
            if (string.Equals(key, "TestWinNotification", StringComparison.OrdinalIgnoreCase))
            {
                Logger.Info("TestWinNotification requested from Settings UI.");
                if (OperatingSystem.IsWindows())
                    WindowsNotifications.WindowsNotifications.SendTestNotification();

                result = true;
                return true;
            }

            if (string.Equals(key, "CheckForUpdate", StringComparison.OrdinalIgnoreCase))
            {
                Logger.Info("CheckForUpdate requested from Settings UI.");
                Update.CheckForUpdate(true);

                result = true;
                return true;
            }

            if (string.Equals(key, "OpenGitHub", StringComparison.OrdinalIgnoreCase))
            {
                OpenGitHubInBrowser();

                result = true;
                return true;
            }

            return false;
        }

        private static void OpenGitHubInBrowser()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = GitHubRepoUrl,
                    UseShellExecute = true
                });
                Logger.Info("Opened GitHub page.");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed opening GitHub page");
            }
        }

        private static string BuildInjectScript()
        {
            using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(SettingResourceName);
            if (stream == null)
            {
                Logger.Error($"Embedded resource '{SettingResourceName}' not found.");
                return null;
            }

            using StreamReader reader = new(stream);
            string jsContent = reader.ReadToEnd();

            jsContent = jsContent
                .Replace("<<Version>>", MyPluginInfo.PLUGIN_VERSION);

            return $"(async function() {{ {jsContent} }})();";
        }

        private static JsonNode ToJsonNode(object value)
        {
            return value switch
            {
                bool b => JsonValue.Create(b),
                int i => JsonValue.Create(i),
                float f => JsonValue.Create(f),
                double d => JsonValue.Create(d),
                string s => JsonValue.Create(s),
                null => JsonValue.Create(string.Empty),
                _ => JsonSerializer.SerializeToNode(value)
            };
        }
    }
}
