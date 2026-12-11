using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using XSOverlay.UI.Localization;

namespace xsoverlay_tweak.Utils.EventBridge
{
    [HarmonyPatch]
    public static class LocalizationHelper
    {
        private static readonly Dictionary<string, string> CustomTranslations = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<object> KnownHostCommandsInstances = new();

        public static void Add(string key, string value = null)
        {
            if (string.IsNullOrEmpty(key))
                return;

            CustomTranslations[key] = value ?? key;
            NotifyHostCommandsInstances();
        }

        public static void Add(IEnumerable<string> keys)
        {
            if (keys == null)
                return;

            bool added = false;
            foreach (string key in keys)
            {
                if (!string.IsNullOrEmpty(key))
                {
                    CustomTranslations[key] = key;
                    added = true;
                }
            }

            if (added)
                NotifyHostCommandsInstances();
        }

        public static void Add(IDictionary<string, string> entries)
        {
            if (entries == null || entries.Count == 0)
                return;

            bool added = false;
            foreach (var kvp in entries)
            {
                if (!string.IsNullOrEmpty(kvp.Key))
                {
                    CustomTranslations[kvp.Key] = kvp.Value ?? kvp.Key;
                    added = true;
                }
            }

            if (added)
                NotifyHostCommandsInstances();
        }

        private static void NotifyHostCommandsInstances()
        {
            foreach (object hostCommands in KnownHostCommandsInstances)
            {
                InjectIntoHostCommands(hostCommands);
            }
        }

        [HarmonyPatch(typeof(LocalizationCatalog), nameof(LocalizationCatalog.Load))]
        [HarmonyPostfix]
        public static void OnLocalizationCatalogLoad(Dictionary<string, string> __result)
        {
            if (__result == null)
                return;

            foreach (var kvp in CustomTranslations)
            {
                __result[kvp.Key] = kvp.Value;
            }
        }

        [HarmonyPatch("XSOverlay.App.HostCommands", "Connect")]
        [HarmonyPostfix]
        public static void OnHostCommandsConnect(object __instance)
        {
            if (__instance == null)
                return;

            KnownHostCommandsInstances.Add(__instance);
            InjectIntoHostCommands(__instance);
        }

        private static void InjectIntoHostCommands(object hostCommands)
        {
            try
            {
                FieldInfo wordsField = AccessTools.Field(hostCommands.GetType(), "words");
                if (wordsField?.GetValue(hostCommands) is IDictionary<string, string> wordsMap)
                {
                    foreach (var kvp in CustomTranslations)
                    {
                        wordsMap[kvp.Key] = kvp.Value;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed injecting custom translations into HostCommands.words");
            }
        }
    }
}
