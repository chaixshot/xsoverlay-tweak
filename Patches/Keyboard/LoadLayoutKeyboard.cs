using HarmonyLib;
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Keyboard
{
    [HarmonyPatch]
    internal class LoadLayoutKeyboard
    {
        private static bool isInitialized = false;
        private static object hostCommandsInstance;
        private static readonly FieldInfo ViewsField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "views");
        private static readonly PropertyInfo KeyboardPinnedProp = AccessTools.Property(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "KeyboardPinned");
        private static readonly PropertyInfo KeyboardLockedProp = AccessTools.Property(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "KeyboardLocked");
        private static readonly MethodInfo ToggleMethod = AccessTools.Method(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "Toggle", [typeof(string), typeof(bool)]);
        private static readonly MethodInfo PublishKeyboardStateMethod = AccessTools.Method(AccessTools.TypeByName("XSOverlay.App.HostCommands"), "PublishKeyboardOverlayState");

        [HarmonyPatch("XSOverlay.App.HostCommands", "Connect")]
        [HarmonyPostfix]
        public static void CaptureHostCommands(object __instance)
        {
            if (__instance != null)
                hostCommandsInstance = __instance;
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Layouts.LayoutStore), "Save")]
        [HarmonyPostfix]
        public static void SaveLayoutKeyboardState(int index)
        {
            if (!IsEnabled())
                return;

            string layoutsDir = GetLayoutsPath();
            string filePath = Path.Combine(layoutsDir, $"Layout_{index}.json");
            if (File.Exists(filePath))
            {
                if (JsonNode.Parse(File.ReadAllBytes(filePath)) is JsonObject json)
                {
                    bool isPinned = (KeyboardPinnedProp?.GetValue(XSOverlayHelper.Workspace) as bool?) ?? false;
                    bool isLocked = (KeyboardLockedProp?.GetValue(XSOverlayHelper.Workspace) as bool?) ?? false;
                    bool isEnabledState = IsKeyboardVisible(XSOverlayHelper.Workspace);

                    JsonObject keyboardObj = json["keyboard"] as JsonObject ?? [];
                    keyboardObj["isPinned"] = isPinned;
                    keyboardObj["isLocked"] = isLocked;
                    keyboardObj["isEnabled"] = isEnabledState;
                    json["keyboard"] = keyboardObj;

                    File.WriteAllText(filePath, json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
                }
            }
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "RestoreLayout")]
        [HarmonyPostfix]
        public static async void RestoreLayoutKeyboardState(object __instance, int index)
        {
            if (!IsEnabled())
                return;

            if (!isInitialized) // Wait briefly for native layout restoration to complete and views to update
                await Task.Delay(1500);

            string path = Path.Combine(GetLayoutsPath(), $"Layout_{index}.json");
            if (File.Exists(path))
            {
                if (JsonNode.Parse(File.ReadAllBytes(path)) is JsonObject json && json["keyboard"] is JsonObject keyboardObj)
                {
                    bool isPinned = keyboardObj["isPinned"]?.GetValue<bool>() ?? false;
                    bool isLocked = keyboardObj["isLocked"]?.GetValue<bool>() ?? false;
                    bool isEnabled = keyboardObj["isEnabled"]?.GetValue<bool>() ?? false;
                    bool currentEnabled = IsKeyboardVisible(__instance);

                    if (KeyboardPinnedProp?.CanWrite == true) KeyboardPinnedProp.SetValue(__instance, isPinned);
                    if (KeyboardLockedProp?.CanWrite == true) KeyboardLockedProp.SetValue(__instance, isLocked);

                    if (isEnabled != currentEnabled)
                        ToggleMethod?.Invoke(__instance, ["Keyboard", false]);

                    // Notify Virtual Keyboard WebUI to update button state UI
                    if (hostCommandsInstance != null)
                        PublishKeyboardStateMethod?.Invoke(hostCommandsInstance, null);
                }
            }

            isInitialized = true;
        }

        private static bool IsKeyboardVisible(object workspace)
        {
            if (ViewsField?.GetValue(workspace) is IDictionary views)
            {
                if (views.Contains("Keyboard"))
                {
                    object browserOverlay = views["Keyboard"];
                    return GetPlacementVisible(browserOverlay);
                }
            }
            return false;
        }

        private static bool GetPlacementVisible(object browserOverlay)
        {
            if (browserOverlay == null) return false;
            PropertyInfo placementProp = AccessTools.Property(browserOverlay.GetType(), "Placement");
            object placement = placementProp?.GetValue(browserOverlay);
            PropertyInfo visibleProp = AccessTools.Property(placement?.GetType(), "Visible");

            if (visibleProp != null && placement != null)
                return (bool)visibleProp.GetValue(placement);
            return false;
        }

        private static string GetLayoutsPath()
        {
            string localLow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "LocalLow", "Xiexe", "XSOverlay", "layouts");
            if (!Directory.Exists(localLow))
                localLow = Path.Combine(AppContext.BaseDirectory, "..", "..", "layouts");
            return localLow;
        }

        public static bool IsEnabled()
        {
            return XConfig.LoadLayoutKeyboard.Value;
        }
    }
}
