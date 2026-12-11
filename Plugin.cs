using HarmonyLib;
using System;
using System.Reflection;
using System.Threading.Tasks;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak
{
    public class Plugin
    {
        private static readonly Harmony harmony = new(MyPluginInfo.PLUGIN_GUID);

        public static void Awake()
        {
            try
            {
                // Plugin startup logic
                Logger.Info("Awake entered.");

                XConfig.Init();

                harmony.CreateClassProcessor(typeof(GlobalizeJsModule)).Patch();

                harmony.CreateClassProcessor(typeof(CustomAPI)).Patch();
                harmony.CreateClassProcessor(typeof(CustomSettings)).Patch();

                harmony.CreateClassProcessor(typeof(Clicker)).Patch();
                harmony.CreateClassProcessor(typeof(XSOverlayHelper)).Patch();
                harmony.CreateClassProcessor(typeof(BrowserRefreshMonitor)).Patch();
                harmony.CreateClassProcessor(typeof(ActiveHandMonitor)).Patch();
                harmony.CreateClassProcessor(typeof(LocalizationHelper)).Patch();
                harmony.CreateClassProcessor(typeof(WindowToolbarHelper)).Patch();

                // Cursor
                harmony.CreateClassProcessor(typeof(Patches.Cursor.CursorMovingInteractionFix)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Cursor.DoubleClickConfirm)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Cursor.HandleScrolling)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Cursor.PullTriggerClickThreshold)).Patch();

                // Pointer
                harmony.CreateClassProcessor(typeof(Patches.Pointer.InactivePointerColor)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Pointer.InactivePointerOpacity)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Pointer.PointerScaleMultiply)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Pointer.PullTriggerPointerLock)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Pointer.TwoHandedMode)).Patch();

                // Wrist
                harmony.CreateClassProcessor(typeof(Patches.Wrist.DashboardWrist)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Wrist.fpsVRSocket)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Wrist.HideInvalidBattery)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Wrist.WristClipDistance)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Wrist.WristOverPosition)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Wrist.WristStateRestore)).Patch();

                // Keyboard
                harmony.CreateClassProcessor(typeof(Patches.Keyboard.CtrlKeySticky)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Keyboard.KeyboardHoldingIndicator)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Keyboard.LoadLayoutKeyboard)).Patch(); //# Official Feature, missing buttons state
                harmony.CreateClassProcessor(typeof(Patches.Keyboard.StutterSpamFix)).Patch();

                // Mouse
                harmony.CreateClassProcessor(typeof(Patches.Mouse.MouseButtonSwap)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Mouse.MouseNavigation)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Mouse.PhysicalMouseDetector)).Patch();

                // FocusedWindow
                harmony.CreateClassProcessor(typeof(Patches.FocusedWindow.FocusWindowElevated)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.FocusedWindow.FocusWindowHang)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.FocusedWindow.FocusWindowFullscreen)).Patch();

                // Haptic
                harmony.CreateClassProcessor(typeof(Patches.Haptic.DoubleClickHaptic)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Haptic.GrabHaptic)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Haptic.KeyboardPressHaptic)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Haptic.OverlaySwapHaptic)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Haptic.StickyKeyHaptic)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Haptic.ToggleEditModeHaptic)).Patch();

                // Overaly
                harmony.CreateClassProcessor(typeof(Patches.Overlay.DefaultCaptureOverlayTexture)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Overlay.OverlayAttachSmooth)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Overlay.OverlayConfirmClose)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Overlay.OverlayCurveAutoRefresh)).Patch();

                // Quality of Life
                harmony.CreateClassProcessor(typeof(Patches.QualityOfLife.NotificationLeashedTracker)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.QualityOfLife.WebViewWiderScroll)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.QualityOfLife.WindowsAccentColor)).Patch();

                // Window Toolbar
                harmony.CreateClassProcessor(typeof(Patches.Toolbar.WindowToolbarCurve)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Toolbar.WindowToolbarGesture)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Toolbar.WindowToolbarKeyboard)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Toolbar.WindowToolbarShortcuts)).Patch();

                // Notification
                harmony.CreateClassProcessor(typeof(Notification)).Patch();

                // Fix
                harmony.CreateClassProcessor(typeof(Patches.Fix.CursorJump)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Fix.CursorOverlay)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Fix.WindowListSafety)).Patch();

                harmony.CreateClassProcessor(typeof(Patches.Setting.SettingPage)).Patch();

                foreach (MethodBase method in harmony.GetPatchedMethods())
                {
                    Logger.Info($"Patched: {method.DeclaringType?.FullName}.{method.Name}");
                }

                if (XConfig.UpdateNotification.Value)
                    Task.Run(() => Update.CheckForUpdate(false));

                Logger.Info($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded on .NET 10 XSOverlay!");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Exception in Awake");
            }
        }
    }
}
