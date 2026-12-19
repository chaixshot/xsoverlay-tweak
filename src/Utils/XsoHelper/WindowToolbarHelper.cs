using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Valve.VR;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.UI.Hosting;
using XSOverlay.XR;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    [HarmonyPatch]
    internal static class WindowToolbarHelper
    {
        private static bool isPrepared = false;
        private static readonly Dictionary<string, int> ButtonCounts = [with(StringComparer.OrdinalIgnoreCase)];

        private static BrowserOverlay toolbarOverlay;
        private static int cachedNativeWidth = -1;
        private static int cachedNativeHeight = -1;
        private static float lastAppliedWidth = -1f;

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "WindowToolbar", StringComparison.OrdinalIgnoreCase) && overlay != null)
                {
                    toolbarOverlay = overlay;
                    ApplyToolbarLayout();
                }
            };
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "PlaceWindowAttachments")]
        [HarmonyPostfix]
        public static void AdjustWindowToolbarOverlayWidthPerFrame(object __instance)
        {
            if (toolbarOverlay == null || !toolbarOverlay.Placement.Visible)
                return;

            int frameWidth = toolbarOverlay.FrameWidth;
            int frameHeight = toolbarOverlay.FrameHeight;

            var (nativeWidth, nativeHeight) = GetNativeDimensions();

            if (frameWidth <= nativeWidth || frameHeight <= 0)
                return;

            float scale = (float)frameWidth / (float)nativeWidth;

            try
            {
                SurfacePlacement currentPlacement = toolbarOverlay.Placement;
                float adjustedWidth = currentPlacement.Width * scale;

                // Adjust Y position downward so the top edge aligns flush with the parent window
                float unpatchedHeight = currentPlacement.Width * ((float)frameHeight / (float)frameWidth);
                float expectedHeight = currentPlacement.Width * ((float)nativeHeight / (float)nativeWidth);
                float deltaY = 0.5f * (expectedHeight - unpatchedHeight);

                Matrix4x4 adjustedTransform = Matrix4x4.CreateTranslation(0f, -deltaY, 0f) * currentPlacement.Transform;

                SurfacePlacement updatedPlacement = new(
                    adjustedTransform,
                    adjustedWidth,
                    currentPlacement.Opacity,
                    currentPlacement.Curvature,
                    currentPlacement.Visible,
                    currentPlacement.Tint,
                    currentPlacement.OpaqueCapture,
                    currentPlacement.SortOrder,
                    currentPlacement.Parent,
                    currentPlacement.TexelAspect
                );

                toolbarOverlay.Place(updatedPlacement);

                // Only call OpenVR native interop if the width actually changed
                if (Math.Abs(adjustedWidth - lastAppliedWidth) > 0.001f)
                {
                    lastAppliedWidth = adjustedWidth;
                    CVROverlay vrOverlay = OpenVR.Overlay;
                    if (vrOverlay != null && toolbarOverlay.Handle != 0)
                        vrOverlay.SetOverlayWidthInMeters(toolbarOverlay.Handle, adjustedWidth);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed adjusting WindowToolbar overlay physical width in PlaceWindowAttachments postfix");
            }
        }

        public static (int width, int height) GetNativeDimensions()
        {
            if (cachedNativeWidth > 0 && cachedNativeHeight > 0)
            {
                return (cachedNativeWidth, cachedNativeHeight);
            }

            int width = 468;
            int height = 136;
            if (SystemPages.All.TryGetValue("WindowToolbar", out SystemPage sysPage))
            {
                width = sysPage.Width;
                height = sysPage.Height;
            }
            cachedNativeWidth = width;
            cachedNativeHeight = height;
            return (width, height);
        }

        public static void SetButtonCount(string source, int count)
        {
            if (string.IsNullOrEmpty(source))
                return;

            ButtonCounts[source] = Math.Max(0, count);
            ApplyToolbarLayout();
        }

        public static void ApplyToolbarLayout()
        {
            IBrowserSession session = toolbarOverlay?.Browser;
            if (session == null)
                return;

            int totalExtra = ButtonCounts.Values.Sum();

            var (nativeWidth, _) = GetNativeDimensions();

            int baseBarWidth = nativeWidth - 16;
            int baseSurfaceWidth = nativeWidth;
            int addedWidth = totalExtra * 50;

            int newBarWidth = baseBarWidth + addedWidth;
            int newSurfaceWidth = baseSurfaceWidth + addedWidth;

            string script = $@"
                (function() {{
                    var bar = document.querySelector('.window-toolbar-bar');
                    var surface = document.getElementById('uiContainer');
                    if (bar) bar.style.width = '{newBarWidth}px';
                    if (surface) surface.style.width = '{newSurfaceWidth}px';
                    document.body.style.width = '{newSurfaceWidth}px';
                    document.documentElement.style.width = '{newSurfaceWidth}px';
                }})();";

            JsExecutor.Execute(session, script, delayMs: 0, logTag: "WindowToolbarHelper");

            // Invalidate cache
            cachedNativeWidth = -1;
            cachedNativeHeight = -1;
            lastAppliedWidth = -1f;
        }
    }
}
