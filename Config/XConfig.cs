using System;
using System.Collections.Generic;
using System.IO;
using xsoverlay_tweak.Utils;

namespace xsoverlay_tweak.Config
{
    internal class XConfig
    {
        public static ConfigFile Config { get; private set; }
        public static string ConfigPath { get; } = Path.Combine(Path.GetDirectoryName(typeof(XConfig).Assembly.Location) ?? Path.Combine(AppContext.BaseDirectory, "mods"), "xsoverlay_tweak.cfg");

        // Cursor
        public static ConfigEntry<bool> CursorMovingInteractionFix;
        public static ConfigEntry<bool> DoubleClickConfirm;
        public static ConfigEntry<bool> HandleScrolling;
        public static ConfigEntry<float> PullTriggerClickThreshold;

        // Pointer
        public static ConfigEntry<bool> InactivePointerColor;
        public static ConfigEntry<int> InactivePointerOpacity;
        public static ConfigEntry<int> PointerScaleMultiply;
        public static ConfigEntry<int> PullTriggerPointerLock;
        public static ConfigEntry<int> PullTriggerPointerLockHaptic;
        public static ConfigEntry<bool> TwoHandedMode;

        // Wrist
        public static ConfigEntry<bool> DashboardWrist;
        public static ConfigEntry<int> fpsVRSocket;
        public static ConfigEntry<bool> HideBattery;
        public static ConfigEntry<bool> HideInvalidBattery;
        public static ConfigEntry<int> WristClipDistance;
        public static ConfigEntry<bool> WristOverPosition;
        public static ConfigEntry<bool> WristStateRestore;

        // Keyboard
        public static ConfigEntry<bool> CtrlKeySticky;
        public static ConfigEntry<bool> KeyboardHoldingIndicator;
        public static ConfigEntry<bool> LoadLayoutKeyboard;
        public static ConfigEntry<bool> StutterSpamFix;

        // Mouse Navigation
        public static ConfigEntry<bool> MouseButtonSwap;
        public static ConfigEntry<int> MouseNavigation;
        public static ConfigEntry<bool> PhysicalMouseDetector;

        // FocusedWindow
        public static ConfigEntry<int> FocusWindowElevated;
        public static ConfigEntry<int> FocusWindowHang;
        public static ConfigEntry<int> FocusWindowFullscreen;

        public sealed record FullscreenExcludeItem(string ProcessName);
        public static ConfigEntry<List<FullscreenExcludeItem>> FocusWindowFullscreenExcludes;

        // Haptic
        public static ConfigEntry<int> DoubleClickHaptic;
        public static ConfigEntry<int> GrabHaptic;
        public static ConfigEntry<int> KeyboardPressHaptic;
        public static ConfigEntry<int> OverlaySwapHaptic;
        public static ConfigEntry<bool> StickyKeyHaptic;
        public static ConfigEntry<bool> ToggleEditModeHaptic;

        // Overlay
        public static ConfigEntry<bool> DefaultCaptureOverlayTexture;
        public static ConfigEntry<bool> OverlayCurveAutoRefresh;
        public static ConfigEntry<bool> OverlayConfirmClose;
        public static ConfigEntry<bool> OverlayAttachSmooth;

        // Quality of Life
        public static ConfigEntry<int> NotificationLeashedTracker;
        public static ConfigEntry<bool> WebViewWiderScroll;
        public static ConfigEntry<bool> WindowsAccentColor;

        // Window Toolbar
        public static ConfigEntry<bool> WindowToolbarCurve;
        public static ConfigEntry<bool> WindowToolbarGesture;
        public static ConfigEntry<bool> WindowToolbarKeyboard;
        public static ConfigEntry<bool> WindowToolbarShortcutCopy;
        public static ConfigEntry<bool> WindowToolbarShortcutPaste;
        public static ConfigEntry<bool> WindowToolbarShortcutCut;
        public static ConfigEntry<bool> WindowToolbarShortcutUndo;
        public static ConfigEntry<bool> WindowToolbarShortcutRedo;
        public static ConfigEntry<bool> WindowToolbarShortcutShowDesktop;
        public static ConfigEntry<bool> WindowToolbarShortcutBack;
        public static ConfigEntry<bool> WindowToolbarShortcutForward;
        public static ConfigEntry<bool> WindowToolbarShortcutCloseWindow;
        public static ConfigEntry<bool> WindowToolbarShortcutCloseApp;
        public static ConfigEntry<bool> WindowToolbarShortcutTaskView;
        public static ConfigEntry<bool> WindowToolbarShortcutSwitchWindow;

        // Fix
        public static ConfigEntry<bool> CursorJumpFix;
        public static ConfigEntry<bool> WindowListSafety;

        // About
        public static ConfigEntry<bool> UpdateNotification;

        public static void Init()
        {
            Config = new ConfigFile(ConfigPath)
            {
                SaveOnConfigSet = false
            };

            AllConfig(Config);

            Config.WriteToDisk();
            Config.SaveOnConfigSet = true;
            Config.StartWatching();
            Logger.Info($"Loaded config from {ConfigPath}");
        }

        public static void AllConfig(ConfigFile cfg)
        {
            // Cursor
            CursorMovingInteractionFix = cfg.Bind("Cursor", "CursorMovingInteractionFix", true, "Fix where Windows cursor movement events fail to interact with elements. For example, hovering the cursor over the Windows taskbar displays a thumbnail preview, or dragging to move the system tray icon.");
            DoubleClickConfirm = cfg.Bind("Cursor", "DoubleClickConfirm", true, "Ensures that a Double Click is reliable and precise, using Double Click Delay from XSOverlay settings and Windows Double-click speed setting.");
            HandleScrolling = cfg.Bind("Cursor", "HandleScrolling", true, "Support horizontal scrolling.");
            PullTriggerClickThreshold = cfg.Bind("Cursor", "PullTriggerClickThreshold", 0.5f, "The Trigger pull threshold required to trigger a Left Click.\n\n- Uses the Trigger Value from SteamVR Input.");

            // Pointer
            InactivePointerColor = cfg.Bind("Pointer", "InactivePointerColor", true, "Highlights the inactive hand's Pointer in red for easier identification.");
            InactivePointerOpacity = cfg.Bind("Pointer", "InactivePointerOpacity", 50, "Sets the opacity level for the inactive hand's Pointer.");
            PointerScaleMultiply = cfg.Bind("Pointer", "PointerScaleMultiply", 100, "Multiplier for the Pointer scale relative to the global XSOverlay setting.");
            PullTriggerPointerLock = cfg.Bind("Pointer", "PullTriggerPointerLock", 3, "Locks/Smooths the Pointer while the Trigger is held for easier double clicking.\n\n- Uses the Trigger Value from SteamVR Input and Double Click Delay from XSOverlay settings.");
            PullTriggerPointerLockHaptic = cfg.Bind("Pointer", "PullTriggerPointerLockHaptic", 30, "Plays a haptic feedback when Pull Trigger Pointer Lock.");
            TwoHandedMode = cfg.Bind("Pointer", "TwoHandedMode", false, "Allow both hands to become active hands at the same time to perform a Click simultaneously for two-hand interaction.");

            // Wrist
            DashboardWrist = cfg.Bind("Dashboard", "DashboardWrist", true, "Keeps Wrist Overlay visible while the SteamVR Dashboard is open.");
            fpsVRSocket = cfg.Bind("Wrist", "fpsVRSocket", 0, "Attaches the fpsVR Overlay to a specific socket position of XSOverlay.");
            HideBattery = cfg.Bind("Wrist", "HideBattery", false, "Hide the Wrist Overlay battery information widget.");
            HideInvalidBattery = cfg.Bind("Wrist", "HideInvalidBattery", true, "Hide the invalid battery device from Wrist Overlay.");
            WristClipDistance = cfg.Bind("Wrist", "WristClipDistance", 60, "Wrist Overlay auto hide based on head distance.");
            WristOverPosition = cfg.Bind("Wrist", "WristOverPosition", true, "Increases the allowed positioning radius of the Wrist Overlay.");
            WristStateRestore = cfg.Bind("Wrist", "WristStateRestore", true, "Restore the last Wrist Overlay state at launch.");

            // Keyboard
            CtrlKeySticky = cfg.Bind("Keyboard", "CtrlKeySticky", true, "Added double-tap to the Ctrl key for sticky toggle.");
            KeyboardHoldingIndicator = cfg.Bind("Keyboard", "KeyboardHoldingIndicator", true, "Do Keyboard key-pressed animation while the key is being held or sticky.");
            LoadLayoutKeyboard = cfg.Bind("Keyboard", "LoadLayoutKeyboard", true, "Layout will save the current keyboard state to the selected profile.");
            StutterSpamFix = cfg.Bind("Keyboard", "StutterSpamFix", true, "Fix keyboard WebView stutter while typing made the key press stuck and spamming.");

            // Mouse
            MouseButtonSwap = cfg.Bind("Mouse", "MouseButtonSwap", true, "Detect the Windows setting 'Switch primary and secondary buttons' to auto-swap controller binding.");
            MouseNavigation = cfg.Bind("Mouse", "MouseNavigation", 0, "Custom keybindings for Mouse Forward/Back navigation.\n\n- Press 'Bindings' tab in XSOverlay settings to open\n\tSteamVR bindings menu.\n\tEdit the Current Binding, add and assign the button click mode\n\tfor 'MouseBack' and 'Forward'.\n- Mouse 4/Mouse: target at the hovering window.\n- Alt + Left/Right: target at the focused window.");
            PhysicalMouseDetector = cfg.Bind("Mouse", "PhysicalMouseDetector", true, "Relinquishes Pointer control when physical mouse movement is detected.\nPointer Click to regain control.");

            // FocusedWindow
            FocusWindowElevated = cfg.Bind("FocusedWindow", "FocusWindowElevated", 1, "Do action when the focused window is running as Administrator and XSOverlay is running as User to prevent interaction deadlock.");
            FocusWindowHang = cfg.Bind("FocusedWindow", "FocusWindowHang", 1, "Do action when the focused window is hung or not responding to prevent interaction deadlock.");
            FocusWindowFullscreen = cfg.Bind("FocusedWindow", "FocusWindowFullscreen", 1, "Do action if the current focused or game window is in fullscreen mode when toggling on Layout Mode.");
            FocusWindowFullscreenExcludes = cfg.Bind("FocusedWindow", "FocusWindowFullscreenExcludes", new List<FullscreenExcludeItem>(), "Windows excluded from Focus Window Fullscreen handling.");

            // Haptic
            DoubleClickHaptic = cfg.Bind("Haptic", "DoubleClickHaptic", 70, "Plays a haptic feedback when Double Click.");
            GrabHaptic = cfg.Bind("Haptic", "GrabHaptic", 50, "Plays a haptic feedback when grabbing any Overlay.");
            KeyboardPressHaptic = cfg.Bind("Haptic", "KeyboardPressHaptic", 30, "Plays a haptic feedback when Pointer is pressing a Keyboard key.");
            OverlaySwapHaptic = cfg.Bind("Haptic", "OverlaySwapHaptic", 30, "Plays a haptic feedback when Pointer is switching Overlay.");
            StickyKeyHaptic = cfg.Bind("Haptic", "StickyKeyHaptic", true, "Plays a haptic feedback when keyboard key is sticky.");
            ToggleEditModeHaptic = cfg.Bind("Haptic", "ToggleEditModeHaptic", true, "Plays a haptic feedback when toggle Layout Mode.");

            // Overlay
            DefaultCaptureOverlayTexture = cfg.Bind("Overlay", "DefaultCaptureOverlayTexture", true, "Initializes a Capture Overlay with a white texture to prevent new spawns from appearing invisible.");
            OverlayAttachSmooth = cfg.Bind("Overlay", "OverlayAttachSmooth", true, "When Capture Overlay is attached to the device, it will add more options to the Window Settings flyout to control Overlay movement behavior, using Position Dampening and Rotation Dampening settings to smooth its movement.");
            OverlayConfirmClose = cfg.Bind("Overlay", "OverlayConfirmClose", false, "Requires pressing the close overlay button three times to close.");
            OverlayCurveAutoRefresh = cfg.Bind("Overlay", "OverlayCurveAutoRefresh", true, "Automatically applies Overlay Curve changes to all active behaviors. For example, when the Overlay Curve setting changes, Overlay Scaling and Overlay Spawning are affected");

            // Quality of Life
            NotificationLeashedTracker = cfg.Bind("QualityOfLife", "NotificationLeashedTracker", 2, "Notification tracking using leash-like behavior instead of smooth.");
            WebViewWiderScroll = cfg.Bind("QualityOfLife", "WebViewWiderScroll", true, "Makes the WebView scrollbar wider for easier interaction.");
            WindowsAccentColor = cfg.Bind("QualityOfLife", "WindowsAccentColor", true, "Using Windows accent color as XSOverlay accent color.");

            // Window Toolbar
            WindowToolbarCurve = cfg.Bind("WindowToolbar", "WindowToolbarCurve", true, "Make Window Toolbar Overlay curve along with the target attached overlay.");
            WindowToolbarGesture = cfg.Bind("WindowToolbar", "WindowToolbarGesture", true, "When hovering over the Window Toolbar, right-click to switch to the previous Window or use thumbstick scrolling the Window list.");
            WindowToolbarKeyboard = cfg.Bind("WindowToolbar", "WindowToolbarKeyboard", true, "Add a keyboard  summon button to the Capture Overlay Toolbar.");
            WindowToolbarShortcutCopy = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCopy", true, "Add a Copy (Ctrl+C) button to the Window Toolbar.");
            WindowToolbarShortcutPaste = cfg.Bind("WindowToolbar", "WindowToolbarShortcutPaste", true, "Add a Paste (Ctrl+V) button to the Window Toolbar.");
            WindowToolbarShortcutCut = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCut", true, "Add a Cut (Ctrl+X) button to the Window Toolbar.");
            WindowToolbarShortcutUndo = cfg.Bind("WindowToolbar", "WindowToolbarShortcutUndo", true, "Add a Undo (Ctrl+Z) button to the Window Toolbar.");
            WindowToolbarShortcutRedo = cfg.Bind("WindowToolbar", "WindowToolbarShortcutRedo", true, "Add a Redo (Ctrl+Y) button to the Window Toolbar.");
            WindowToolbarShortcutShowDesktop = cfg.Bind("WindowToolbar", "WindowToolbarShortcutShowDesktop", true, "Add a Show Desktop (Win+D) button to the Window Toolbar.");
            WindowToolbarShortcutBack = cfg.Bind("WindowToolbar", "WindowToolbarShortcutBack", true, "Add a Back (Alt+Left) button to the Window Toolbar.");
            WindowToolbarShortcutForward = cfg.Bind("WindowToolbar", "WindowToolbarShortcutForward", true, "Add a Forward (Alt+Right) button to the Window Toolbar.");
            WindowToolbarShortcutCloseWindow = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCloseWindow", true, "Add a Close Window (Ctrl+W) button to the Window Toolbar.");
            WindowToolbarShortcutCloseApp = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCloseApp", true, "Add a Close Application (Alt+F4) button to the Window Toolbar.");
            WindowToolbarShortcutTaskView = cfg.Bind("WindowToolbar", "WindowToolbarShortcutTaskView", true, "Add a Task View (Win+Tab) button to the Window Toolbar.");
            WindowToolbarShortcutSwitchWindow = cfg.Bind("WindowToolbar", "WindowToolbarShortcutSwitchWindow", true, "Add a Switch Window (Alt+Tab) button to the Window Toolbar.");

            // Fix
            CursorJumpFix = cfg.Bind("Fix", "CursorJumpFix", true, "Fixes 1-frame cursor jump when switching active hand by pressing the trigger button.");
            WindowListSafety = cfg.Bind("Fix", "WindowListSafety", true, "Prevents crashes and unhandled exceptions by suppressing Windows Graphics Capture COMExceptions when querying window lists.");

            // About
            UpdateNotification = cfg.Bind("About", "UpdateNotifications", true, "Displays a notification when a new version is available.");
        }
    }
}
