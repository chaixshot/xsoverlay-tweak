using HarmonyLib;
using System;
using System.Runtime.CompilerServices;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Cursor
{
    [HarmonyPatch]
    internal class HandleScrolling
    {
        private static readonly ConditionalWeakTable<ControllerPointer, ScrollMotion> HorizontalScrollMotions = [];

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPostfix]
        public static void HandleHorizontalScrolling(ControllerPointer pointer)
        {
            if (!IsEnabled() || pointer == null)
                return;

            IOverlayContent overlayContent = pointer.VisualTarget ?? pointer.InteractionTarget;
            if (overlayContent == null || overlayContent.Input == null)
            {
                if (HorizontalScrollMotions.TryGetValue(pointer, out ScrollMotion motion))
                    motion.Reset();
                return;
            }

            ActionValue scrollAction = XSOverlayHelper.Runtime.GetAction("/actions/xsoverlay/in/Scroll", pointer.Hand);
            if (!scrollAction.Active)
            {
                if (HorizontalScrollMotions.TryGetValue(pointer, out ScrollMotion motion))
                    motion.Reset();
                return;
            }

            float scrollX = scrollAction.Value.X;
            float scrollY = scrollAction.Value.Y;

            // Prevent vertical and horizontal from scrolling at the same time (prioritize dominant axis)
            if (Math.Abs(scrollX) > Math.Abs(scrollY) && Math.Abs(scrollX) > 0.02f)
            {
                float scrollSpeed = XSOverlayHelper.Settings?.ScrollSpeed ?? 0.5f;

                ScrollMotion motion = HorizontalScrollMotions.GetOrCreateValue(pointer);
                int ticks = motion.Sample(scrollX, scrollSpeed, 0.016f, overlayContent is XSOverlay.Overlays.Content.Desktop.DesktopOverlay);

                if (ticks != 0)
                    overlayContent.Input.Mouse(XSOverlay.Platform.MouseAction.Wheel, 0, 0, XSOverlay.Platform.MouseButton.Left, 1, ticks, 0, 0U);
            }
            else
            {
                if (HorizontalScrollMotions.TryGetValue(pointer, out ScrollMotion motion))
                    motion.Reset();
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.HandleScrolling.Value;
        }
    }
}
