using HarmonyLib;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Mouse
{
    [HarmonyPatch]
    internal class PhysicalMouseDetector
    {
        private static bool isPrepared = false;

        public static bool IsPhysicalMovement = false;
        public static readonly MouseInputDetector mouseDetector = new();

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            mouseDetector.PhysicalMouseMoved += (x, y) =>
            {
                if (IsEnabled())
                    SetPhysicalMovement(true);
            };

            XConfig.PhysicalMouseDetector.SettingChanged += (sender, args) =>
            {
                SetPhysicalMovement(false);
            };

            // Clear physical movement flag when entering edit/layout mode
            XSOverlayHelper.OnToggleLayoutMode += (enabled) =>
            {
                if (enabled && IsPhysicalMovement)
                    SetPhysicalMovement(false);
            };
        }

        public static void SetPhysicalMovement(bool value)
        {
            IsPhysicalMovement = value;
            mouseDetector.Enabled = !value && IsEnabled();
        }

        // Block desktop cursor updates while physical mouse movement has taken over
        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "UpdateDesktopCursors")]
        [HarmonyPrefix]
        public static bool BlockDesktopCursorOverlayPostion()
        {
            return !IsPhysicalMovement;
        }

        [HarmonyPatch(typeof(XSOverlay.Platform.Windows.DesktopMouseControl), "Moved"), HarmonyPatch(typeof(XSOverlay.Platform.Windows.DesktopMouseControl), "Observe")]
        [HarmonyPrefix]
        public static bool BlockSeningNewCursorPostion()
        {
            return !IsPhysicalMovement;
        }

        [HarmonyPatch(typeof(XSOverlay.Platform.Windows.DesktopMouseControl), "ShouldMove")]
        [HarmonyPrefix]
        public static bool BlockShouldMove(ref bool __result)
        {
            if (IsPhysicalMovement)
            {
                __result = false;
                return false;
            }
            return true;
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "Deliver")]
        [HarmonyPostfix]
        public static void ClickToRegainControl(string phase)
        {
            if (IsEnabled() && IsPhysicalMovement && phase == "down")
                SetPhysicalMovement(false);
        }

        private static bool IsEnabled()
        {
            return XConfig.PhysicalMouseDetector.Value;
        }
    }
}