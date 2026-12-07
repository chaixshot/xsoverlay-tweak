using HarmonyLib;
using System;
using System.Reflection;
using XSOverlay.Settings;
using XSOverlay.XR;

namespace xsoverlay_tweak.Utils.EventBridge
{
    [HarmonyPatch]
    internal class XSOverlayHelper
    {
        public static SettingsStore Settings;
        public static IXrRuntime Runtime;
        public static object Workspace;

        public static event Action<bool> OnToggleLayoutMode;


        [HarmonyPatch(typeof(XSOverlay.Settings.SettingsStore), MethodType.Constructor, [typeof(string)])]
        [HarmonyPostfix]
        public static void OnSettingsStoreCreated(SettingsStore __instance)
        {
            Settings = __instance ?? new SettingsStore("");
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PrepareStartup")]
        [HarmonyPostfix]
        public static void CaptureWorkspace(object __instance)
        {
            Workspace = __instance;
            Type workspaceType = AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace");
            FieldInfo runtimeField = AccessTools.Field(workspaceType, "<runtime>P");
            Runtime = runtimeField?.GetValue(__instance) as IXrRuntime;

            if (Settings == null && workspaceType != null)
            {
                FieldInfo settingsField = AccessTools.Field(workspaceType, "<settings>P");
                Settings = settingsField?.GetValue(__instance) as SettingsStore;
            }
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "SetEditMode")]
        [HarmonyPostfix]
        public static void ListenForToggleLayoutMode(bool enabled)
        {
            OnToggleLayoutMode?.Invoke(enabled);
        }
    }
}
