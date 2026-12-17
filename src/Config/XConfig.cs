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

        // Windows Notifications
        public static ConfigEntry<bool> WinNotifications;
        public static ConfigEntry<bool> WinNotificationDynamicTimeout;
        public static ConfigEntry<float> WinNotificationDefaultTimeout;
        public static ConfigEntry<int> WinNotificationReadingSpeed;
        public static ConfigEntry<float> WinNotificationMinTimeout;
        public static ConfigEntry<float> WinNotificationMaxTimeout;
        public static ConfigEntry<int> WinNotificationFilterMode;
        public sealed record NotificationAppItem(string AppName, string AppId = "");
        public static ConfigEntry<List<NotificationAppItem>> WinNotificationAppList;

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
        public static ConfigEntry<bool> CursorOverlayScale;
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
            CursorMovingInteractionFix = cfg.Bind("Cursor", "CursorMovingInteractionFix", true, "Fixes Windows cursor movement events so hover actions (like taskbar thumbnail previews or system tray dragging) work properly.");
            DoubleClickConfirm = cfg.Bind("Cursor", "DoubleClickConfirm", true, "Ensures double-clicking is reliable and precise, using double-click delay settings from XSOverlay and Windows.");
            HandleScrolling = cfg.Bind("Cursor", "HandleScrolling", true, "Enables horizontal scrolling support using controller thumbsticks or gestures.");
            PullTriggerClickThreshold = cfg.Bind("Cursor", "PullTriggerClickThreshold", 0.5f, "The trigger pull threshold required to trigger a Left Click.\n\n- Uses the Trigger Value from SteamVR Input.");

            // Pointer
            InactivePointerColor = cfg.Bind("Pointer", "InactivePointerColor", true, "Highlights the inactive hand's laser pointer in red for easier identification.");
            InactivePointerOpacity = cfg.Bind("Pointer", "InactivePointerOpacity", 50, "Sets the opacity level for the inactive hand's laser pointer.");
            PointerScaleMultiply = cfg.Bind("Pointer", "PointerScaleMultiply", 100, "Multiplier for pointer and cursor scale relative to the global XSOverlay setting.");
            PullTriggerPointerLock = cfg.Bind("Pointer", "PullTriggerPointerLock", 3, "Locks or smooths the pointer while holding the trigger to prevent hand movement jitter during double clicking.\n\n- Uses the Trigger Value from SteamVR Input and Double Click Delay from XSOverlay settings.");
            PullTriggerPointerLockHaptic = cfg.Bind("Pointer", "PullTriggerPointerLockHaptic", 30, "Plays haptic feedback when Trigger Pointer Lock or Smoothing is active.");
            TwoHandedMode = cfg.Bind("Pointer", "TwoHandedMode", false, "Allows both hand pointers to stay active simultaneously for dual-handed interaction.");

            // Wrist
            DashboardWrist = cfg.Bind("Dashboard", "DashboardWrist", true, "Keeps the Wrist Overlay visible while the SteamVR Dashboard is open.");
            fpsVRSocket = cfg.Bind("Wrist", "fpsVRSocket", 0, "Attaches the fpsVR overlay to a specified socket position on XSOverlay.");
            HideBattery = cfg.Bind("Wrist", "HideBattery", false, "Hides the battery status widget on the Wrist Overlay.");
            HideInvalidBattery = cfg.Bind("Wrist", "HideInvalidBattery", true, "Hides devices with invalid or disconnected battery status from the Wrist Overlay.");
            WristClipDistance = cfg.Bind("Wrist", "WristClipDistance", 60, "Automatically hides the Wrist Overlay when beyond this distance from your headset.");
            WristOverPosition = cfg.Bind("Wrist", "WristOverPosition", true, "Increases the allowed positioning radius and movement range of the Wrist Overlay.");
            WristStateRestore = cfg.Bind("Wrist", "WristStateRestore", true, "Restores the last Wrist Overlay visibility state when launching XSOverlay.");

            // Keyboard
            CtrlKeySticky = cfg.Bind("Keyboard", "CtrlKeySticky", true, "Enables double-tapping the Ctrl key on the virtual keyboard to lock it in sticky mode.");
            KeyboardHoldingIndicator = cfg.Bind("Keyboard", "KeyboardHoldingIndicator", true, "Displays key-pressed visual animations while a virtual keyboard key is held down or sticky.");
            LoadLayoutKeyboard = cfg.Bind("Keyboard", "LoadLayoutKeyboard", true, "Saves and restores the virtual keyboard open state with your overlay layout profiles.");
            StutterSpamFix = cfg.Bind("Keyboard", "StutterSpamFix", true, "Prevents stuck or spamming key presses caused by WebView frame stutters while typing.");

            // Mouse
            MouseButtonSwap = cfg.Bind("Mouse", "MouseButtonSwap", true, "Detects Windows primary/secondary mouse button swap setting and updates controller bindings automatically.");
            MouseNavigation = cfg.Bind("Mouse", "MouseNavigation", 0, "Custom keybindings for Mouse Back and Forward navigation.\n\n- Press 'Bindings' tab in XSOverlay settings to open\n\tSteamVR bindings menu.\n\tEdit the Current Binding, add and assign the button click mode\n\tfor 'MouseBack' and 'Forward'.\n- Mouse 4/Mouse: target at the hovering window.\n- Alt + Left/Right: target at the focused window.");
            PhysicalMouseDetector = cfg.Bind("Mouse", "PhysicalMouseDetector", true, "Relinquishes VR pointer control when physical mouse movement is detected. Click VR pointer to regain control.");

            // FocusedWindow
            FocusWindowElevated = cfg.Bind("FocusedWindow", "FocusWindowElevated", 1, "Action taken when the focused window runs as Administrator while XSOverlay runs as User, preventing interaction deadlocks.");
            FocusWindowHang = cfg.Bind("FocusedWindow", "FocusWindowHang", 1, "Action taken when the focused window is unresponsive or frozen, preventing interaction deadlocks.");
            FocusWindowFullscreen = cfg.Bind("FocusedWindow", "FocusWindowFullscreen", 1, "Action taken when toggling Layout Mode while the focused window or game is in fullscreen.");
            FocusWindowFullscreenExcludes = cfg.Bind("FocusedWindow", "FocusWindowFullscreenExcludes", new List<FullscreenExcludeItem>(), "List of process names excluded from Fullscreen Window handling.");

            // Haptic
            DoubleClickHaptic = cfg.Bind("Haptic", "DoubleClickHaptic", 70, "Plays haptic feedback when double-clicking.");
            GrabHaptic = cfg.Bind("Haptic", "GrabHaptic", 50, "Plays haptic feedback when grabbing any overlay.");
            KeyboardPressHaptic = cfg.Bind("Haptic", "KeyboardPressHaptic", 30, "Plays haptic feedback when pressing a key on the virtual keyboard.");
            OverlaySwapHaptic = cfg.Bind("Haptic", "OverlaySwapHaptic", 30, "Plays haptic feedback when the laser pointer switches target overlays.");
            StickyKeyHaptic = cfg.Bind("Haptic", "StickyKeyHaptic", true, "Plays haptic feedback when a virtual keyboard key toggles sticky state.");
            ToggleEditModeHaptic = cfg.Bind("Haptic", "ToggleEditModeHaptic", true, "Plays haptic feedback when entering or exiting Layout Mode.");

            // Overlay
            DefaultCaptureOverlayTexture = cfg.Bind("Overlay", "DefaultCaptureOverlayTexture", true, "Initializes new capture overlays with a default white texture to prevent invisible spawns.");
            OverlayAttachSmooth = cfg.Bind("Overlay", "OverlayAttachSmooth", true, "Adds position and rotation smoothing controls to the Window Settings flyout for device-attached overlays.");
            OverlayConfirmClose = cfg.Bind("Overlay", "OverlayConfirmClose", false, "Requires pressing the close overlay button three times to close, preventing accidental window closure.");
            OverlayCurveAutoRefresh = cfg.Bind("Overlay", "OverlayCurveAutoRefresh", true, "Automatically applies Overlay Curve changes to all active overlay behaviors.");

            // Quality of Life
            NotificationLeashedTracker = cfg.Bind("QualityOfLife", "NotificationLeashedTracker", 2, "Tracks notification popups using smooth leash-style physics instead of rigid movement.");
            WebViewWiderScroll = cfg.Bind("QualityOfLife", "WebViewWiderScroll", true, "Makes Web View scrollbars wider for easier VR pointer interaction.");
            WindowsAccentColor = cfg.Bind("QualityOfLife", "WindowsAccentColor", true, "Uses Windows system accent color for XSOverlay UI theme highlights.");

            // Windows Notifications
            WinNotifications = cfg.Bind("WindowsNotifications", "WinNotifications", true, "Forwards Windows desktop toast notifications into XSOverlay using OS events.");
            WinNotificationDynamicTimeout = cfg.Bind("WindowsNotifications", "WinNotificationDynamicTimeout", true, "Automatically adjusts notification display duration based on text length and reading speed.");
            WinNotificationDefaultTimeout = cfg.Bind("WindowsNotifications", "WinNotificationDefaultTimeout", 5.0f, "Fallback display duration when Dynamic Display Duration is disabled.");
            WinNotificationReadingSpeed = cfg.Bind("WindowsNotifications", "WinNotificationReadingSpeed", 238, "Estimated words per minute used to calculate dynamic notification display duration.");
            WinNotificationMinTimeout = cfg.Bind("WindowsNotifications", "WinNotificationMinTimeout", 2.0f, "Shortest allowed display duration for dynamic notifications.");
            WinNotificationMaxTimeout = cfg.Bind("WindowsNotifications", "WinNotificationMaxTimeout", 120.0f, "Longest allowed display duration for dynamic notifications.");
            WinNotificationFilterMode = cfg.Bind("WindowsNotifications", "WinNotificationFilterMode", 0, "Choose whether the Filtered Apps list blocks matching apps (Blacklist) or allows only matching apps (Whitelist).");
            WinNotificationAppList = cfg.Bind("WindowsNotifications", "WinNotificationAppList", new List<NotificationAppItem>(), "Applications to block or allow by App Name or Package ID.");

            // Window Toolbar
            WindowToolbarCurve = cfg.Bind("WindowToolbar", "WindowToolbarCurve", true, "Curves the Window Toolbar to match the curvature of its attached window.");
            WindowToolbarGesture = cfg.Bind("WindowToolbar", "WindowToolbarGesture", true, "Right-click toolbar to switch to previous window, or scroll thumbstick to browse the window list.");
            WindowToolbarKeyboard = cfg.Bind("WindowToolbar", "WindowToolbarKeyboard", true, "Adds a virtual keyboard toggle button to the Window Toolbar.");
            WindowToolbarShortcutCopy = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCopy", true, "Adds a Copy (Ctrl+C) button to the Window Toolbar.");
            WindowToolbarShortcutPaste = cfg.Bind("WindowToolbar", "WindowToolbarShortcutPaste", true, "Adds a Paste (Ctrl+V) button to the Window Toolbar.");
            WindowToolbarShortcutCut = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCut", true, "Adds a Cut (Ctrl+X) button to the Window Toolbar.");
            WindowToolbarShortcutUndo = cfg.Bind("WindowToolbar", "WindowToolbarShortcutUndo", true, "Adds an Undo (Ctrl+Z) button to the Window Toolbar.");
            WindowToolbarShortcutRedo = cfg.Bind("WindowToolbar", "WindowToolbarShortcutRedo", true, "Adds a Redo (Ctrl+Y) button to the Window Toolbar.");
            WindowToolbarShortcutShowDesktop = cfg.Bind("WindowToolbar", "WindowToolbarShortcutShowDesktop", true, "Adds a Show Desktop (Win+D) button to the Window Toolbar.");
            WindowToolbarShortcutBack = cfg.Bind("WindowToolbar", "WindowToolbarShortcutBack", true, "Adds a Back (Alt+Left) button to the Window Toolbar.");
            WindowToolbarShortcutForward = cfg.Bind("WindowToolbar", "WindowToolbarShortcutForward", true, "Adds a Forward (Alt+Right) button to the Window Toolbar.");
            WindowToolbarShortcutCloseWindow = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCloseWindow", true, "Adds a Close Window (Ctrl+W) button to the Window Toolbar.");
            WindowToolbarShortcutCloseApp = cfg.Bind("WindowToolbar", "WindowToolbarShortcutCloseApp", true, "Adds a Close Application (Alt+F4) button to the Window Toolbar.");
            WindowToolbarShortcutTaskView = cfg.Bind("WindowToolbar", "WindowToolbarShortcutTaskView", true, "Adds a Task View (Win+Tab) button to the Window Toolbar.");
            WindowToolbarShortcutSwitchWindow = cfg.Bind("WindowToolbar", "WindowToolbarShortcutSwitchWindow", true, "Adds a Switch Window (Alt+Tab) button to the Window Toolbar.");

            // Fix
            CursorJumpFix = cfg.Bind("Fix", "CursorJumpFix", true, "Fixes 1-frame cursor jump when switching active hand by pressing the trigger button.");
            CursorOverlayScale = cfg.Bind("Fix", "CursorOverlayScale", true, "Desktop cursor overlay scaling and size relative to distance and pointer multiplier.");
            WindowListSafety = cfg.Bind("Fix", "WindowListSafety", true, "Prevents crashes and unhandled exceptions by suppressing Windows Graphics Capture COMExceptions when querying window lists.");

            // About
            UpdateNotification = cfg.Bind("About", "UpdateNotification", true, "Displays a notification when a new version of XSOverlay Tweak is available.");
        }
    }
}
