using HarmonyLib;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using XSOverlay.Settings;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.QualityOfLife
{
    [HarmonyPatch(typeof(XSOverlay.Settings.SettingsStore))]
    [SupportedOSPlatform("windows")]
    internal partial class WindowsAccentColor
    {
        private record struct RgbColor(float R, float G, float B);

        private static RgbColor? originalAccentColor;
        private static bool applyingAccentColor;
        private static bool configSubscribed;

        [HarmonyPatch(MethodType.Constructor, [typeof(string)])]
        [HarmonyPostfix]
        public static void ApplyAccentColorOnSettingsStoreConstructor(SettingsStore __instance)
        {
            SubscribeConfigChanged(__instance);

            __instance.Changed += settingName => OnSettingChanged(__instance, settingName);

            if (IsEnabled())
                ApplyWindowsAccentColor(__instance);
        }

        private static void SubscribeConfigChanged(SettingsStore store)
        {
            if (configSubscribed || XConfig.WindowsAccentColor == null)
                return;

            configSubscribed = true;
            XConfig.WindowsAccentColor.SettingChanged += (_, _) =>
            {
                if (IsEnabled())
                    ApplyWindowsAccentColor(store);
                else if (originalAccentColor.HasValue)
                {
                    ApplyRgb(store, originalAccentColor.Value);
                    originalAccentColor = null;
                }
            };
        }

        private static void OnSettingChanged(SettingsStore store, string settingName)
        {
            if (applyingAccentColor || !IsEnabled())
                return;

            if (settingName is "AccentColorR" or "AccentColorG" or "AccentColorB")
                originalAccentColor = ReadCurrentAccentColor(store);
        }

        private static void ApplyWindowsAccentColor(SettingsStore store)
        {
            (byte R, byte G, byte B)? windowsColor = GetWindowsAccentColor();
            if (!windowsColor.HasValue)
                return;

            originalAccentColor ??= ReadCurrentAccentColor(store);

            RgbColor target = new(
                windowsColor.Value.R / 255f,
                windowsColor.Value.G / 255f,
                windowsColor.Value.B / 255f);

            ApplyRgb(store, target);
        }

        private static void ApplyRgb(SettingsStore store, RgbColor color)
        {
            applyingAccentColor = true;
            try
            {
                store.Set("AccentColorR", color.R.ToString("0.####", CultureInfo.InvariantCulture));
                store.Set("AccentColorG", color.G.ToString("0.####", CultureInfo.InvariantCulture));
                store.Set("AccentColorB", color.B.ToString("0.####", CultureInfo.InvariantCulture));
            }
            finally
            {
                applyingAccentColor = false;
            }
        }

        private static RgbColor ReadCurrentAccentColor(SettingsStore store)
        {
            Dictionary<string, float> current = store.AccentColor;
            if (current == null)
                return new RgbColor(1f, 1f, 1f);

            return new RgbColor(
                current.TryGetValue("r", out float r) ? r : 1f,
                current.TryGetValue("g", out float g) ? g : 1f,
                current.TryGetValue("b", out float b) ? b : 1f);
        }

        [LibraryImport("dwmapi.dll")]
        private static partial int DwmGetColorizationColor(out uint pcrColorization, [MarshalAs(UnmanagedType.Bool)] out bool pfOpaqueBlend);

        private static (byte R, byte G, byte B)? GetWindowsAccentColor()
        {
            try
            {
                using RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM");
                if (key?.GetValue("AccentColor") is int accentColorDword)
                {
                    // Registry stores ABGR on Windows 10/11
                    byte r = (byte)(accentColorDword & 0xFF);
                    byte g = (byte)((accentColorDword >> 8) & 0xFF);
                    byte b = (byte)((accentColorDword >> 16) & 0xFF);
                    return (r, g, b);
                }

                int hr = DwmGetColorizationColor(out uint colorizationColor, out bool opaqueBlend);
                if (hr == 0)
                {
                    // DWM returns ARGB
                    byte r = (byte)((colorizationColor >> 16) & 0xFF);
                    byte g = (byte)((colorizationColor >> 8) & 0xFF);
                    byte b = (byte)(colorizationColor & 0xFF);
                    return (r, g, b);
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"Failed to read Windows accent color: {ex.Message}");
            }

            return null;
        }

        private static bool IsEnabled()
        {
            return XConfig.WindowsAccentColor.Value;
        }
    }
}