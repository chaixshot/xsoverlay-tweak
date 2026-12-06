using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using XSOverlay.Capture;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Overlay
{
    [HarmonyPatch]
    internal class WindowToolbarGesture
    {
        private static bool isisPrepared = false;

        private static readonly FieldInfo CaptureField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "capture");
        private static readonly FieldInfo DesktopsField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "desktops");
        private static PropertyInfo sourcePropCache;
        private static PropertyInfo SourceProp(object obj) => sourcePropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Source") : null);

        private static PropertyInfo getSourcesPropCache;
        private static PropertyInfo GetSourcesProp(object obj) => getSourcesPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Sources") : null);

        private static MethodInfo changeCaptureMethodCache;
        private static MethodInfo ChangeCaptureMethod(object workspace, object window) =>
            changeCaptureMethodCache ??= (workspace != null && window != null
                ? (AccessTools.Method(workspace.GetType(), "ChangeCapture", [window.GetType(), typeof(CaptureSource), typeof(bool)])
                   ?? AccessTools.Method(workspace.GetType(), "ChangeCapture"))
                : null);

        private static BrowserOverlay toolbarOverlay;
        private static bool scrollWasActiveLastFrame;

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isisPrepared)
                return;
            isisPrepared = true;

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "WindowToolbar", StringComparison.OrdinalIgnoreCase))
                    toolbarOverlay = overlay;
            };
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPostfix]
        public static void HandleWindowToolbarScrolling(object __instance, ControllerPointer pointer)
        {
            if (!IsEnabled())
                return;

            IOverlayContent hovered = pointer.Hovered;
            if (hovered is BrowserOverlay browser && browser == toolbarOverlay)
            {
                ActionValue scrollAction = XSOverlayHelper.Runtime.GetAction("/actions/xsoverlay/in/Scroll", pointer.Hand);
                if (scrollAction.Active)
                {
                    float scrollY = scrollAction.Value.Y;
                    bool scrollActiveNow = Math.Abs(scrollY) > 0.4f;

                    if (scrollActiveNow && !scrollWasActiveLastFrame)
                    {
                        object captureObj = CaptureField?.GetValue(__instance);

                        if (DesktopsField?.GetValue(__instance) is IDictionary desktops && desktops.Count > 0 && captureObj != null)
                        {
                            if (GetSourcesProp(captureObj)?.GetValue(captureObj) is IEnumerable sourcesEnum)
                            {
                                List<CaptureSource> sources = [];
                                foreach (var s in sourcesEnum)
                                    if (s is CaptureSource cs && (cs.IsApplication || cs.IsDesktop)) sources.Add(cs);

                                if (sources.Count > 1)
                                {
                                    foreach (DictionaryEntry entry in desktops)
                                    {
                                        object desktopWindow = entry.Value;
                                        if (desktopWindow != null)
                                        {
                                            CaptureSource currentSource = SourceProp(desktopWindow)?.GetValue(desktopWindow) as CaptureSource;

                                            if (currentSource != null)
                                            {
                                                int index = sources.FindIndex(s => s.Id == currentSource.Id);
                                                if (index < 0) index = 0;

                                                if (scrollY > 0)
                                                    index = (index + 1) % sources.Count;
                                                else
                                                    index = (index - 1 + sources.Count) % sources.Count;

                                                CaptureSource nextSource = sources[index];
                                                Logger.Info($"Switching capture window to source ID: {nextSource.Id} ({nextSource.Title})");

                                                ChangeCaptureMethod(__instance, desktopWindow)?.Invoke(__instance, [desktopWindow, nextSource, true]);
                                                break;
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }

                    scrollWasActiveLastFrame = scrollActiveNow;
                }
                else
                    scrollWasActiveLastFrame = false;
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.WindowToolbarGesture.Value;
        }
    }
}
