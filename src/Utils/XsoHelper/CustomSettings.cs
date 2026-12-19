using HarmonyLib;
using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    [HarmonyPatch]
    internal class CustomSettings
    {
        public static XSettings Settings = new();

        private static readonly PropertyInfo UserDataProp = AccessTools.Property(AccessTools.TypeByName("XSOverlay.App.InstallationPaths"), "UserData");

        private static string GetConfigDir()
        {
            try
            {
                string userData = UserDataProp?.GetValue(null) as string;

                if (!string.IsNullOrEmpty(userData))
                    return Path.Combine(userData, "config");
            }
            catch { }

            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            return Path.Combine(userProfile, "AppData", "LocalLow", "Xiexe", "XSOverlay", "config");
        }

        public static void SaveSettings()
        {
            try
            {
                string dirPath = GetConfigDir();

                if (!Directory.Exists(dirPath))
                    Directory.CreateDirectory(dirPath);

                string contents = JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(Path.Combine(dirPath, "tweakSettings.json"), contents);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed saving tweakSettings.json");
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Settings.SettingsStore), "Apply")]
        [HarmonyPostfix]
        public static void LoadWristStateSettings()
        {
            try
            {
                string dirPath = GetConfigDir();
                string filePath = Path.Combine(dirPath, "tweakSettings.json");

                if (File.Exists(filePath))
                {
                    string json = File.ReadAllText(filePath);
                    Settings = JsonSerializer.Deserialize<XSettings>(json) ?? new XSettings();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed loading tweakSettings.json");
            }
        }

        public class XSettings
        {
            public bool IsPerformanceMonitorOpened { get; set; } = false;
            public bool IsMediaPlayerOpened { get; set; } = false;
        }
    }
}
