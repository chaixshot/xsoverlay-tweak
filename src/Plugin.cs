using HarmonyLib;
using System;
using System.Reflection;
using System.Threading.Tasks;
using xsoverlay_plugin_loader;
using xsoverlay_tweak;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;

[assembly: AssemblyVersion(MyPluginInfo.PLUGIN_VERSION)]
[assembly: AssemblyFileVersion(MyPluginInfo.PLUGIN_VERSION)]
[assembly: AssemblyInformationalVersion(MyPluginInfo.PLUGIN_VERSION)]

namespace xsoverlay_tweak
{
    public class MyPluginInfo
    {
        public const string PLUGIN_GUID = "xsoverlay_tweak";
        public const string PLUGIN_NAME = "XSOverlay Tweak";
        public const string PLUGIN_VERSION = "1.4.4";
    }

    [XSOverlayPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
    public class Plugin
    {
        public static Plugin Instance { get; private set; }
        private static readonly Harmony harmony = new(MyPluginInfo.PLUGIN_GUID);

        public void Awake()
        {
            try
            {
                Instance = this;

                Logger.OnFunctionKeyPressed = key =>
                {
                    if (key == ConsoleKey.F5)
                        Utils.XsoHelper.XSOverlayHelper.ReloadAllPages();
                };
                Logger.Info("Awake entered.");

                XConfig.Init();

                // XsoHelper
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.ActiveHandMonitor)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.BrowserRefreshMonitor)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.ClickMonitor)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.CustomAPI)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.CustomSettings)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.JsModuleGlobalizer)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.LocalizationHelper)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.NotificationHelper)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.WindowToolbarHelper)).Patch();
                harmony.CreateClassProcessor(typeof(Utils.XsoHelper.XSOverlayHelper)).Patch();

                // Cursor
                harmony.CreateClassProcessor(typeof(Patches.Cursor.CursorMovingInteractionFix)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Cursor.CursorOverlayScale)).Patch();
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
                harmony.CreateClassProcessor(typeof(Patches.Wrist.HideBattery)).Patch();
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

                //Windows Notifications
                harmony.CreateClassProcessor(typeof(Patches.WindowsNotifications.WindowsNotifications)).Patch();

                // Window Toolbar
                harmony.CreateClassProcessor(typeof(Patches.WindowToolbar.WindowToolbarCurve)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.WindowToolbar.WindowToolbarGesture)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.WindowToolbar.WindowToolbarKeyboard)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.WindowToolbar.WindowToolbarShortcuts)).Patch();

                // Fix
                harmony.CreateClassProcessor(typeof(Patches.Fix.CursorJumpFix)).Patch();
                harmony.CreateClassProcessor(typeof(Patches.Fix.WindowListSafetyFix)).Patch();

                harmony.CreateClassProcessor(typeof(Patches.Setting.SettingPage)).Patch();

                foreach (MethodBase method in harmony.GetPatchedMethods())
                {
                    Logger.Info($"Patched: {method.DeclaringType?.FullName}.{method.Name}");
                }

                if (XConfig.UpdateNotification.Value)
                    Task.Run(() => Update.CheckForUpdate(false));

                Logger.Info($"Plugin {MyPluginInfo.PLUGIN_GUID} is loaded!");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Exception in Awake");
            }
        }

        public static void Start()
        {

        }
    }
}
