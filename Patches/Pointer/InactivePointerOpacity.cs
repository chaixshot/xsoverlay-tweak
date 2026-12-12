using HarmonyLib;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Interaction;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Pointer
{
    [HarmonyPatch]
    internal class InactivePointerOpacity
    {
        private static readonly FieldInfo CursorField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.Overlays.Interaction.PointerArtwork"), "<cursor>P");
        private static readonly FieldInfo BeamField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.Overlays.Interaction.ControllerLaser"), "beam");
        private static readonly FieldInfo CursorsField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "cursors");
        private static readonly FieldInfo LasersField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "lasers");

        private static readonly Dictionary<object, ControllerPointer> pointerArtworkPointers = [];
        private static readonly Dictionary<object, ControllerPointer> pointerLaserPointers = [];

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateCursor")]
        [HarmonyPrefix]
        public static void TrackPointerRoles(object __instance, ControllerPointer pointer)
        {
            if (pointer == null)
                return;

            if (CursorsField?.GetValue(__instance) is IDictionary cursorsDict && cursorsDict.Contains(pointer.Hand))
            {
                object pa = cursorsDict[pointer.Hand];
                if (pa != null)
                {
                    lock (pointerArtworkPointers)
                        pointerArtworkPointers[pa] = pointer;
                }
            }

            if (LasersField?.GetValue(__instance) is IDictionary lasersDict && lasersDict.Contains(pointer.Hand))
            {
                object laser = lasersDict[pointer.Hand];
                if (laser != null)
                {
                    lock (pointerLaserPointers)
                        pointerLaserPointers[laser] = pointer;
                }
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.PointerArtwork), nameof(XSOverlay.Overlays.Interaction.PointerArtwork.Update))]
        [HarmonyPostfix]
        public static void ApplyInactivePointerOpacity(object __instance, IOverlayContent target)
        {
            if (!IsEnabled())
                return;

            ControllerPointer pointer = null;
            lock (pointerArtworkPointers)
            {
                pointerArtworkPointers.TryGetValue(__instance, out pointer);
            }

            bool isActiveHand = pointer == null || ActiveHandMonitor.IsActiveHand(pointer);
            bool isKeyboard = (target is BrowserOverlay browser && browser.IsKeyboard);

            if (!isActiveHand && !isKeyboard)
            {
                if (CursorField.GetValue(__instance) is SpriteOverlay cursor)
                {
                    SurfacePlacement placement = cursor.Placement;
                    if (placement.Visible && placement.Width > 0f)
                    {
                        placement = placement with { Opacity = XConfig.InactivePointerOpacity.Value / 100f };
                        cursor.Place(placement);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerLaser), nameof(XSOverlay.Overlays.Interaction.ControllerLaser.Update))]
        [HarmonyPostfix]
        public static void ApplyInactiveLaserOpacity(object __instance, bool visible)
        {
            if (!IsEnabled() || !visible)
                return;

            ControllerPointer pointer = null;
            lock (pointerLaserPointers)
            {
                pointerLaserPointers.TryGetValue(__instance, out pointer);
            }

            bool isActiveHand = pointer == null || ActiveHandMonitor.IsActiveHand(pointer);
            if (!isActiveHand)
            {
                if (BeamField.GetValue(__instance) is SpriteOverlay beam)
                {
                    SurfacePlacement placement = beam.Placement;
                    if (placement.Visible && placement.Width > 0f)
                    {
                        float opacityFactor = XConfig.InactivePointerOpacity.Value / 100f;
                        placement = placement with { Opacity = placement.Opacity * opacityFactor };
                        beam.Place(placement);
                    }
                }
            }
        }

        private static bool IsEnabled()
        {
            return XConfig.InactivePointerOpacity.Value < 100 && !XConfig.TwoHandedMode.Value;
        }
    }
}
