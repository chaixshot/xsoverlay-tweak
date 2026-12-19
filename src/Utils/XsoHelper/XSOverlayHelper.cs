using HarmonyLib;
using System;
using System.Reflection;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using XSOverlay.Settings;
using XSOverlay.XR;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    [HarmonyPatch]
    internal class XSOverlayHelper
    {
        public static SettingsStore Settings;
        public static IXrRuntime Runtime;
        public static object Workspace;

        private static readonly FieldInfo FrozenSourceField = AccessTools.Field(typeof(ControllerPointer), "frozenSource");
        private static readonly FieldInfo FrozenUntilField = AccessTools.Field(typeof(ControllerPointer), "frozenUntil");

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

        public static System.Drawing.Color GetAccentColor()
        {
            try
            {
                var accent = Settings?.AccentColor;
                if (accent != null)
                {
                    float r = accent.TryGetValue("r", out float rv) ? rv : (accent.TryGetValue("R", out float rv2) ? rv2 : 0f);
                    float g = accent.TryGetValue("g", out float gv) ? gv : (accent.TryGetValue("G", out float gv2) ? gv2 : 0.7f);
                    float b = accent.TryGetValue("b", out float bv) ? bv : (accent.TryGetValue("B", out float bv2) ? bv2 : 1f);

                    if (r > 1f || g > 1f || b > 1f)
                    {
                        r /= 255f;
                        g /= 255f;
                        b /= 255f;
                    }

                    int red = (int)Math.Clamp(r * 255f, 0f, 255f);
                    int green = (int)Math.Clamp(g * 255f, 0f, 255f);
                    int blue = (int)Math.Clamp(b * 255f, 0f, 255f);

                    return System.Drawing.Color.FromArgb(255, red, green, blue);
                }
            }
            catch
            {
                // Fallback
            }
            return System.Drawing.Color.FromArgb(255, 0, 180, 255);
        }

        public static void ReloadAllPages()
        {
            try
            {
                if (Workspace == null)
                {
                    Logger.Warning("Workspace is not ready yet.");
                    return;
                }

                FieldInfo viewsField = AccessTools.Field(Workspace.GetType(), "views");
                if (viewsField?.GetValue(Workspace) is System.Collections.IDictionary viewsDict)
                {
                    Logger.Info($"[Reload] Refreshing {viewsDict.Count} UI pages...");
                    foreach (System.Collections.DictionaryEntry entry in viewsDict)
                    {
                        if (entry.Value is BrowserOverlay overlay && overlay.Browser is IBrowserSession session)
                        {
                            string address = session.Address;
                            if (!string.IsNullOrEmpty(address))
                            {
                                Logger.Info($"[Reload] Refreshing page '{entry.Key}'");
                                session.Navigate(address);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed reloading UI pages");
            }
        }

        public static void FreezePointer(ControllerPointer instance)
        {
            if ((instance?.VisualTarget ?? instance?.InteractionTarget) is DesktopOverlay desktopOverlay)
            {
                FrozenSourceField?.SetValue(instance, new int?(desktopOverlay.Capture.SourceId));
                FrozenUntilField?.SetValue(instance, double.PositiveInfinity);
            }
        }

        public static void UnfreezePointer(ControllerPointer instance)
        {
            FrozenSourceField?.SetValue(instance, null);
            FrozenUntilField?.SetValue(instance, double.NegativeInfinity);
        }

        public static float GetTriggerValue(ControllerPointer pointer, bool unified = false)
        {
            if (pointer == null)
                return 0f;

            if (Runtime == null)
                return 0f;

            string actionName = (pointer.Hand == TrackedRole.LeftHand) ? "/actions/xsoverlay/in/TriggerDepthLeft" : "/actions/xsoverlay/in/TriggerDepthRight";
            ActionValue triggerAction = Runtime.GetAction(actionName, unified ? null : new TrackedRole?(pointer.Hand));
            return triggerAction.Active ? triggerAction.Value.X : 0f;
        }

    }
}
