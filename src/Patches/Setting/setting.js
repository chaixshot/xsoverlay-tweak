if (window.XSOverlayTweak_Setting)
    return 'XSOverlayTweak_Setting already injected';
window.XSOverlayTweak_Setting = true;

try {

const Ui = window.Ui;
const Api = window.Api;

const ITEM_LIST_TYPE = 8;
if (Ui.ComponentType) {
    Ui.ComponentType.Item ??= ITEM_LIST_TYPE;
}

// --- Configuration ---
const CONFIG = {
    pageId: 'Page_XSOverlayTWEAK',
    pageName: 'XSOverlay Tweak',
    pageIcon: 'bi-tools',
    targetIndex: 0
};

const SECTIONS = [
    {
        name: 'Cursor', priority: 1, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.CursorMovingInteractionFix', name: 'Cursor Hover Interaction Fix', description: 'Fixes Windows cursor movement events so hover actions (like taskbar thumbnail previews or system tray dragging) work properly.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.CursorOverlayScale', name: 'Desktop Cursor Scaling', description: 'Desktop cursor overlay scaling relative to target overlay size and distance.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.DoubleClickConfirm', name: 'Reliable Double Click', description: 'Ensures double-clicking is reliable and precise, using double-click delay settings from XSOverlay and Windows.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.HandleScrolling', name: 'Horizontal Scrolling', description: 'Enables horizontal scrolling support using controller thumbsticks or gestures.', default: true },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.PullTriggerClickThreshold', name: 'Trigger Click Threshold', description: 'The trigger pull threshold required to trigger a Left Click.<br><br><b>- Uses the Trigger Value from SteamVR Input.</b>', default: 0.5, options: [0.1, 0.9, 0.1], unit: 'Unit' },
        ]
    },
    {
        name: 'Pointer', priority: 2, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.InactivePointerColor', name: 'Highlight Inactive Pointer', description: 'Highlights the inactive hand\'s laser pointer in red for easier identification.', default: true, reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.TwoHandedMode', false) },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.InactivePointerOpacity', name: 'Inactive Pointer Opacity', description: 'Sets the opacity level for the inactive hand\'s laser pointer.', default: 50, options: [0, 100, 10], unit: '%', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.TwoHandedMode', false) },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.PointerScaleMultiply', name: 'Pointer Scale Multiplier', description: 'Multiplier for pointer and cursor scale relative to the global XSOverlay setting.', default: 100, options: [100, 400, 25], unit: '%' },
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.PullTriggerPointerLock', name: 'Trigger Pointer Lock & Smoothing', description: 'Locks or smooths the pointer while holding the trigger to prevent hand movement jitter during double clicking.<br><br><b>- Uses the Trigger Value from SteamVR Input and Double Click Delay from XSOverlay settings.</b>', default: 'Smooth for Capture Overlay', options: ['Disable', 'Lock for Capture Overlay', 'Lock for Capture + WebView Overlay', 'Smooth for Capture Overlay', 'Smooth for Capture + WebView Overlay'] },
                { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.PullTriggerPointerLockHaptic', name: 'Pointer Lock Haptic', description: 'Plays haptic feedback when Trigger Pointer Lock or Smoothing is active.', default: 30, options: [0, 100, 5], unit: '%', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.PullTriggerPointerLock', [1, 2, 3, 4]), paddingLeft: '30px' },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.TwoHandedMode', name: 'Two-Handed Pointer Mode', description: 'Allows both hand pointers to stay active simultaneously for dual-handed interaction.', default: false },
        ]
    },
    {
        name: 'Wrist', priority: 3, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.DashboardWrist', name: 'Show Wrist on VR Dashboard', description: 'Keeps the Wrist Overlay visible while the SteamVR Dashboard is open.', default: true },
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.fpsVRSocket', name: 'fpsVR Socket Attachment', description: 'Attaches the fpsVR overlay to a specified socket position on XSOverlay.', default: 'Disabled', options: ['Disabled', 'Top', 'Bottom', 'Left', 'Right'] },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.HideBattery', name: 'Hide Battery Widget', description: 'Hides the battery status widget on the Wrist Overlay.', default: false },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.HideInvalidBattery', name: 'Hide Disconnected Battery Devices', description: 'Hides devices with invalid or disconnected battery status from the Wrist Overlay.', default: true, reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.HideBattery', false) },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.WristClipDistance', name: 'Wrist Auto-Hide Distance', description: 'Automatically hides the Wrist Overlay when beyond this distance from your headset.', default: 60, options: [10, 100, 5], unit: 'Centimetre' },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WristOverPosition', name: 'Extended Wrist Placement Radius', description: 'Increases the allowed positioning radius and movement range of the Wrist Overlay.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WristStateRestore', name: 'Restore Wrist Overlay State', description: 'Restores the last Wrist Overlay visibility state when launching XSOverlay.', default: true },
        ]
    },
    {
        name: 'Keyboard', priority: 4, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.CtrlKeySticky', name: 'Sticky Ctrl Key (Double-Tap)', description: 'Enables double-tapping the Ctrl key on the virtual keyboard to lock it in sticky mode.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.KeyboardHoldingIndicator', name: 'Key Hold Animation', description: 'Displays key-pressed visual animations while a virtual keyboard key is held down or sticky.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.LoadLayoutKeyboard', name: 'Save Keyboard State in Layouts', description: 'Saves and restores the virtual keyboard open state with your overlay layout profiles.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.StutterSpamFix', name: 'Typing Stutter Spam Fix', description: 'Prevents stuck or spamming key presses caused by WebView frame stutters while typing.', default: true },
        ]
    },
    {
        name: 'Mouse', priority: 5, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.MouseButtonSwap', name: 'Auto-Swap Primary Mouse Buttons', description: 'Detects Windows primary/secondary mouse button swap setting and updates controller bindings automatically.', default: true },
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.MouseNavigation', name: 'Mouse Back & Forward Navigation', description: 'Custom keybindings for Mouse Back and Forward navigation.<br><br><b>- Press \'Bindings\' tab in XSOverlay settings to open<br>&nbsp;&nbsp;&nbsp;SteamVR bindings menu.<br>&nbsp;&nbsp;&nbsp;Edit the Current Binding, add and assign the button click mode<br>&nbsp;&nbsp;&nbsp;for \'MouseBack\' and \'Forward\'.<br>- Mouse 4/Mouse: target at the hovering window.<br>- Alt + Left/Right: target at the focused window.</b>', default: 'Disabled', options: ['Disabled', 'Enable (Mouse 4/Mouse 5)', 'Enable (Alt + Left/Right)'] },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.PhysicalMouseDetector', name: 'Physical Mouse Override', description: 'Relinquishes VR pointer control when physical mouse movement is detected.<br>Click VR pointer to regain control.', default: true },
        ]
    },
    {
        name: 'Focused Window', priority: 6, settings: [
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.FocusWindowElevated', name: 'Admin Window Action', description: 'Action taken when the focused window runs as Administrator while XSOverlay runs as User, preventing interaction deadlocks.', default: 'Show Task View', options: ['Nothing', 'Show Task View', 'Show Start Menu'] },
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.FocusWindowHang', name: 'Unresponsive Window Action', description: 'Action taken when the focused window is unresponsive or frozen, preventing interaction deadlocks.', default: 'Show Task View', options: ['Nothing', 'Show Task View', 'Show Start Menu'] },
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.FocusWindowFullscreen', name: 'Fullscreen Window Action', description: 'Action taken when toggling Layout Mode while the focused window or game is in fullscreen.', default: 'Show Task View', options: ['Nothing', 'Show Task View', 'Show Start Menu', 'Minimize Window'] },
                { type: Ui.ComponentType.Item, id: 'XSOverlayTweak.FocusWindowFullscreenExcludes', name: 'Fullscreen Action Excluded Processes', description: 'List of process names excluded from Fullscreen Window handling.', default: '[]', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.FocusWindowFullscreen', [1, 2, 3]), emptyText: 'No excluded processes.', requestCommand: 'Tweak_RequestWindowProcesses', responseCommand: 'Tweak_WindowProcesses', pickerTitle: 'Running Windows', emptyPickerText: 'No open windows found.', itemIcon: 'bi-window', itemKey: 'ProcessName', titleKey: 'Title', paddingLeft: '30px' },
        ]
    },
    {
        name: 'Haptic Feedback', priority: 7, settings: [
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.DoubleClickHaptic', name: 'Double Click Haptic', description: 'Plays haptic feedback when double-clicking.', default: 70, options: [0, 100, 5], unit: '%' },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.GrabHaptic', name: 'Overlay Grab Haptic', description: 'Plays haptic feedback when grabbing any overlay.', default: 50, options: [0, 100, 5], unit: '%' },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.KeyboardPressHaptic', name: 'Keyboard Key Press Haptic', description: 'Plays haptic feedback when pressing a key on the virtual keyboard.', default: 30, options: [0, 100, 5], unit: '%' },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.OverlaySwapHaptic', name: 'Overlay Switch Haptic', description: 'Plays haptic feedback when the laser pointer switches target overlays.', default: 30, options: [0, 100, 5], unit: '%' },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.StickyKeyHaptic', name: 'Sticky Key Toggle Haptic', description: 'Plays haptic feedback when a virtual keyboard key toggles sticky state.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.ToggleEditModeHaptic', name: 'Layout Mode Toggle Haptic', description: 'Plays haptic feedback when entering or exiting Layout Mode.', default: true },
        ]
    },
    {
        name: 'Overlay', priority: 8, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.DefaultCaptureOverlayTexture', name: 'Default White Texture', description: 'Initializes new capture overlays with a default white texture to prevent invisible spawns.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.OverlayAttachSmooth', name: 'Smooth Device-Attached Overlays', description: 'Adds position and rotation smoothing controls to the Window Settings flyout for device-attached overlays.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.OverlayConfirmClose', name: 'Triple-Click Overlay Close', description: 'Requires pressing the close overlay button three times to close, preventing accidental window closure.', default: false },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.OverlayCurveAutoRefresh', name: 'Auto-Refresh Overlay Curvature', description: 'Automatically applies Overlay Curve changes to all active overlay behaviors.', default: true },
        ]
    },
    {
        name: 'Quality of Life', priority: 9, settings: [
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.NotificationLeashedTracker', name: 'Leashed Notification Movement', description: 'Tracks notification popups using smooth leash-style physics instead of rigid movement.', default: 'Enable', options: ['Disable', 'Enable', 'Enable + Fixed Height'] },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WebViewWiderScroll', name: 'Wider Web View Scrollbars', description: 'Makes Web View scrollbars wider for easier VR pointer interaction.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowsAccentColor', name: 'Use Windows Accent Color', description: 'Uses Windows system accent color for XSOverlay UI theme highlights.', default: true },
        ]
    },
    {
        name: 'Windows Notifications', priority: 10, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WinNotifications', name: 'Forward Windows Notifications', description: 'Forwards Windows desktop toast notifications into XSOverlay using OS events.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WinNotificationDynamicTimeout', name: 'Dynamic Display Duration', description: 'Automatically adjusts notification display duration based on text length and reading speed.', default: true, reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), paddingLeft: '30px' },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.WinNotificationDefaultTimeout', name: 'Default Duration', description: 'Fallback display duration when Dynamic Display Duration is disabled.', default: 5, options: [1, 30, 0.5], unit: 's', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), paddingLeft: '30px' },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.WinNotificationReadingSpeed', name: 'Reading Speed', description: 'Estimated words per minute used to calculate dynamic notification display duration.', default: 238, options: [100, 500, 10], unit: 'WPM', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), paddingLeft: '30px' },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.WinNotificationMinTimeout', name: 'Minimum Duration', description: 'Shortest allowed display duration for dynamic notifications.', default: 2, options: [1, 15, 0.5], unit: 's', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), paddingLeft: '30px' },
            { type: Ui.ComponentType.Slider, id: 'XSOverlayTweak.WinNotificationMaxTimeout', name: 'Maximum Duration', description: 'Longest allowed display duration for dynamic notifications.', default: 120, options: [10, 180, 5], unit: 's', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), paddingLeft: '30px' },
            { type: Ui.ComponentType.Dropdown, id: 'XSOverlayTweak.WinNotificationFilterMode', name: 'App Filter Mode', description: 'Choose whether the Filtered Apps list blocks matching apps (Blacklist) or allows only matching apps (Whitelist).', default: 'Blacklist (Block Listed)', options: ['Blacklist (Block Listed)', 'Whitelist (Allow Only Listed)'], reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), paddingLeft: '30px' },
            { type: Ui.ComponentType.Item, id: 'XSOverlayTweak.WinNotificationAppList', name: 'Filtered Apps', description: 'Applications to block or allow by App Name or Package ID.', default: '[]', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), emptyText: 'No filtered apps.', requestCommand: 'Tweak_RequestNotificationApps', responseCommand: 'Tweak_NotificationApps', pickerTitle: 'Notification & Running Apps', emptyPickerText: 'No apps detected yet.', itemIcon: 'bi-bell', itemKey: 'AppName', titleKey: 'AppId', allowManualEntry: true, manualPlaceholder: 'Type App Name or Package ID...', paddingLeft: '30px' },
            { type: Ui.ComponentType.Button, id: 'XSOverlayTweak.TestWinNotification', name: 'Send Test Notification', description: 'Sends a sample notification through XSOverlay Tweak to verify VR display.', default: 'bell', reliesOnSetting: new Ui.ParentSetting('XSOverlayTweak.WinNotifications', true), paddingLeft: '30px' },
        ]
    },
    {
        name: 'Window Toolbar', priority: 11, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarCurve', name: 'Curved Window Toolbar', description: 'Curves the Window Toolbar to match the curvature of its attached window.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarGesture', name: 'Toolbar Switch & Scroll Gesture', description: 'Right-click toolbar to switch to previous window, or scroll thumbstick to browse the window list.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarKeyboard', name: 'Toolbar Keyboard Button', description: 'Adds a virtual keyboard toggle button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutCopy', name: 'Toolbar Copy Shortcut (Ctrl+C)', description: 'Adds a Copy (Ctrl+C) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutPaste', name: 'Toolbar Paste Shortcut (Ctrl+V)', description: 'Adds a Paste (Ctrl+V) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutCut', name: 'Toolbar Cut Shortcut (Ctrl+X)', description: 'Adds a Cut (Ctrl+X) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutUndo', name: 'Toolbar Undo Shortcut (Ctrl+Z)', description: 'Adds an Undo (Ctrl+Z) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutRedo', name: 'Toolbar Redo Shortcut (Ctrl+Y)', description: 'Adds a Redo (Ctrl+Y) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutShowDesktop', name: 'Toolbar Show Desktop Shortcut (Win+D)', description: 'Adds a Show Desktop (Win+D) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutBack', name: 'Toolbar Back Shortcut (Alt+Left)', description: 'Adds a Back (Alt+Left) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutForward', name: 'Toolbar Forward Shortcut (Alt+Right)', description: 'Adds a Forward (Alt+Right) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutCloseWindow', name: 'Toolbar Close Window Shortcut (Ctrl+W)', description: 'Adds a Close Window (Ctrl+W) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutCloseApp', name: 'Toolbar Close App Shortcut (Alt+F4)', description: 'Adds a Close Application (Alt+F4) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutTaskView', name: 'Toolbar Task View Shortcut (Win+Tab)', description: 'Adds a Task View (Win+Tab) button to the Window Toolbar.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowToolbarShortcutSwitchWindow', name: 'Toolbar Switch Window Shortcut (Alt+Tab)', description: 'Adds a Switch Window (Alt+Tab) button to the Window Toolbar.', default: true },
        ]
    },
    {
        name: 'Fix', priority: 12, settings: [
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.CursorJumpFix', name: '1-Frame Cursor Jump Fix', description: 'Fixes 1-frame cursor jump when switching active hand by pressing the trigger button.', default: true },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.WindowListSafety', name: 'Safe Window List Querying', description: 'Prevents crashes and unhandled exceptions by suppressing Windows Graphics Capture COMExceptions when querying window lists.', default: true },
        ]
    },
    {
        name: 'About', priority: 13, settings: [
            { type: Ui.ComponentType.Text, description: '<br>Version: <<Version>>' },
            { type: Ui.ComponentType.Button, id: 'XSOverlayTweak.CheckForUpdate', name: 'Check for Updates', description: 'Check for the latest version of XSOverlay Tweak.', default: 'arrow-clockwise' },
            { type: Ui.ComponentType.Button, id: 'XSOverlayTweak.OpenGitHub', name: 'Open GitHub', description: 'Visit the XSOverlay Tweak GitHub page.', default: 'github' },
            { type: Ui.ComponentType.Toggle, id: 'XSOverlayTweak.UpdateNotification', name: 'Update Notifications', description: 'Displays a notification when a new version of XSOverlay Tweak is available.', default: true },
        ]
    }
];

// --- Language Map Interceptor for HTML Descriptions ---
const registerLanguageKeys = (map) => {
    if (!map)
        return;
    SECTIONS.forEach(s => {
        s.settings.forEach(set => {
            if (set.description) {
                map[set.description] = set.description;
            }
            if (set.name) {
                map[set.name] = set.name;
            }
        });
    });
};

if (window.context) {
    if (window.context.languageMap) {
        registerLanguageKeys(window.context.languageMap);
    }
    let currentLanguageMap = window.context.languageMap;
    try {
        Object.defineProperty(window.context, 'languageMap', {
            get() {
                return currentLanguageMap;
            },
            set(newMap) {
                currentLanguageMap = newMap;
                if (newMap) {
                    registerLanguageKeys(newMap);
                }
            },
            configurable: true,
            enumerable: true
        });
    } catch (e) {
        console.warn('[XSOverlayTweak] Could not hook context.languageMap:', e);
    }
}

const sidebar = document.querySelector('.side-bar-button-container');
const wrapper = document.querySelector('.page-wrapper');
if (!sidebar || !wrapper || document.getElementById(CONFIG.pageId))
    return 'XSOverlayTweak_Setting skipped';

// --- Sidebar Navigation Button ---
const existingBtns = Array.from(sidebar.querySelectorAll('.side-bar-button'));

const navBtn = Ui.CreateElement(sidebar, 'button', ['side-bar-button']);
Ui.CreateElement(navBtn, 'i', ['side-bar-button-icon', 'theme-font-contrast', 'bi', CONFIG.pageIcon]);
const navLabel = Ui.CreateElement(navBtn, 'div', ['side-bar-button-text']);
navLabel.innerHTML = CONFIG.pageName;

if (CONFIG.targetIndex !== null && CONFIG.targetIndex < existingBtns.length) {
    const referenceNodeForButton = existingBtns[CONFIG.targetIndex];
    sidebar.insertBefore(navBtn, referenceNodeForButton);
    const newDivider = Ui.CreateElement(sidebar, 'div', ['sidebar-divider']);
    sidebar.insertBefore(newDivider, navBtn.nextSibling);
}

// --- Settings Page Layout ---
const pageRoot = Ui.CreateElement(wrapper, 'div', ['page-container', 'theme-dark']);
pageRoot.id = CONFIG.pageId;
pageRoot.style.animation = '0.3s ease fade-out forwards';

const header = Ui.CreateElement(pageRoot, 'div', ['page-header']);
const headerText = Ui.CreateElement(header, 'div', ['page-header-text']);
headerText.innerHTML = CONFIG.pageName;

// --- Setting Builder Helper ---
const reliantSettings = [];
const syncReliant = (targetBg = null) => {
    reliantSettings.forEach(({ name, expected, nodes, bg }) => {
        if (targetBg && bg !== targetBg) return;
        const el = document.getElementById(name);
        const val = el?._xsoDropdown ? el._xsoDropdown.getIndex() : el?.type === 'checkbox' ? el.checked : el?.value;
        const show = val !== undefined && (Array.isArray(expected) ? expected.some(v => val == v) : val == expected);
        const collapsed = bg.classList.contains('section-collapsed');
        nodes.forEach(n => {
            n.classList.toggle('disabled', !show);
            n.querySelectorAll('input, button, select, textarea').forEach(c => { c.disabled = !show; });
            if (collapsed || !show) n.style.setProperty('display', 'none', 'important');
            else n.style.removeProperty('display');
        });
    });
};

const itemLists = new Map();
const parseListItems = (val) => {
    if (Array.isArray(val)) return val;
    if (typeof val !== 'string' || !val.trim()) return [];
    try { const parsed = JSON.parse(val); return Array.isArray(parsed) ? parsed : []; } catch { return []; }
};

const createItemListSetting = (setting, defaultValue, parent) => {
    const id = setting.internalName;
    const cfg = {
        emptyText: setting.emptyText ?? 'No list.',
        requestCommand: setting.requestCommand ?? '',
        responseCommand: setting.responseCommand ?? '',
        pickerTitle: setting.pickerTitle ?? 'Title',
        emptyPickerText: setting.emptyPickerText ?? 'Empty.',
        itemIcon: setting.itemIcon ?? 'bi-window',
        itemKey: setting.itemKey ?? 'Item',
        titleKey: setting.titleKey ?? 'Title',
        allowManualEntry: !!setting.allowManualEntry,
        manualPlaceholder: setting.manualPlaceholder ?? 'Enter name...',
        buildItem: typeof setting.buildItem === 'function' ? setting.buildItem : null
    };

    let items = parseListItems(defaultValue);
    let processes = [];
    let pickerOpen = false;
    let loading = false;

    const wrapper = Ui.CreateElement(parent, 'div', ['container-stretch-padding']);
    wrapper.id = id;
    wrapper.setAttribute('uitype', 'itemList');
    wrapper.setAttribute('sectionID', setting.sectionID);
    if (setting.reliesOnSettingToBeVisible != null)
        wrapper.setAttribute('reliesOnSetting', JSON.stringify(setting.reliesOnSettingToBeVisible));

    const headerRow = Ui.CreateElement(wrapper, 'div', ['flex-row']);
    headerRow.style.cssText = 'min-height:56px; align-items:center;';
    const label = Ui.CreateElement(headerRow, 'div', ['theme-font-contrast', 'whitespace-pre']);
    label.textContent = setting.translationKey ?? id;
    if (label.textContent) label.setAttribute('translationKey', label.textContent);

    const addBtn = Ui.CreateElement(headerRow, 'button', ['settings-button-basic']);
    addBtn.type = 'button';
    addBtn.style.cssText = 'width:auto; height:34px; padding:0 12px; margin:0; display:inline-flex; align-items:center; gap:6px; color:var(--theme-contrasting); font-size:14px; cursor:pointer;';
    addBtn.innerHTML = '<i class="bi bi-plus-lg"></i><span>Add</span>';

    const picker = Ui.CreateElement(wrapper, 'div', []);
    picker.style.cssText = 'display:none; flex-direction:column; gap:6px; margin-top:8px; padding:8px; border-radius:8px; background:var(--theme-dark); border:1px solid var(--theme-hi);';

    const pickerHeader = Ui.CreateElement(picker, 'div', ['flex-row']);
    const pickerTitle = Ui.CreateElement(pickerHeader, 'div', ['theme-font-contrast']);
    pickerTitle.textContent = cfg.pickerTitle;
    pickerTitle.style.cssText = 'font-size:13px; font-weight:bold; color:var(--theme-accent);';

    const pickerActions = Ui.CreateElement(pickerHeader, 'div', []);
    pickerActions.style.cssText = 'display:flex; gap:6px;';
    const makeMiniBtn = (iconClass, title, onClick) => {
        const b = Ui.CreateElement(pickerActions, 'button', ['settings-button-basic']);
        b.type = 'button';
        b.title = title;
        b.style.cssText = 'width:28px; height:28px; margin:0; padding:0; display:inline-flex; align-items:center; justify-content:center; color:var(--theme-contrasting); font-size:13px; cursor:pointer;';
        b.innerHTML = `<i class="bi ${iconClass}"></i>`;
        b.addEventListener('click', () => { setTimeout(() => b.blur(), 100); onClick(); });
        return b;
    };

    const pickerList = Ui.CreateElement(picker, 'div', []);
    pickerList.style.cssText = 'max-height:190px; overflow-y:auto; display:flex; flex-direction:column; gap:4px;';

    let manualRow = null;
    if (cfg.allowManualEntry) {
        manualRow = Ui.CreateElement(picker, 'div', []);
        manualRow.style.cssText = 'display:flex; gap:6px; margin-top:4px; align-items:center;';

        const manualInput = Ui.CreateElement(manualRow, 'input', []);
        manualInput.type = 'text';
        manualInput.placeholder = cfg.manualPlaceholder;
        manualInput.style.cssText = 'flex:1; min-width:0; height:32px; padding:0 10px; border-radius:6px; border:1px solid var(--theme-hi); background:var(--theme-mid); color:var(--theme-contrasting); font-size:13px; outline:none;';

        const manualAddBtn = Ui.CreateElement(manualRow, 'button', ['settings-button-basic']);
        manualAddBtn.type = 'button';
        manualAddBtn.title = 'Add Custom';
        manualAddBtn.style.cssText = 'width:auto; height:32px; margin:0; padding:0 12px; display:inline-flex; align-items:center; gap:4px; color:var(--theme-contrasting); font-size:13px; cursor:pointer;';
        manualAddBtn.innerHTML = '<i class="bi bi-plus-lg"></i><span>Add</span>';

        const commitManual = () => {
            const val = manualInput.value.trim();
            if (!val) return;
            const exists = items.some(x => procNameOf(x).toLowerCase() === val.toLowerCase());
            if (!exists) {
                items.push({ [cfg.itemKey]: val, [cfg.titleKey]: '' });
                saveItems();
            }
            manualInput.value = '';
        };

        manualAddBtn.addEventListener('click', () => {
            setTimeout(() => manualAddBtn.blur(), 100);
            commitManual();
        });
        manualInput.addEventListener('keydown', (e) => {
            if (e.key === 'Enter') {
                e.preventDefault();
                commitManual();
            }
        });
    }

    const listEl = Ui.CreateElement(wrapper, 'div', []);
    listEl.style.cssText = 'display:flex; flex-direction:column; gap:6px; margin-top:8px;';

    const lowerKey = cfg.itemKey.charAt(0).toLowerCase() + cfg.itemKey.slice(1);
    const lowerTitleKey = cfg.titleKey.charAt(0).toLowerCase() + cfg.titleKey.slice(1);
    const procNameOf = (item) => (item?.[cfg.itemKey] ?? item?.[lowerKey] ?? '').trim();
    const titleOf = (item) => (item?.[cfg.titleKey] ?? item?.[lowerTitleKey] ?? '').trim();

    const saveItems = () => {
        Api.Send(setting.command, JSON.stringify({ internalName: id, value: JSON.stringify(items), fullUpdate: true }), null);
        renderList();
        if (pickerOpen) renderPicker();
    };

    const renderList = () => {
        listEl.replaceChildren();
        if (items.length === 0) {
            const empty = Ui.CreateElement(listEl, 'div', []);
            empty.innerHTML = cfg.emptyText;
            empty.style.cssText = 'font-size:12px; opacity:0.55; color:var(--theme-contrasting); padding:2px 0;';
            return;
        }
        items.forEach((item, idx) => {
            const proc = procNameOf(item);
            const title = titleOf(item);
            const row = Ui.CreateElement(listEl, 'div', []);
            row.style.cssText = 'display:flex; align-items:center; gap:10px; padding:6px 10px; border-radius:8px; background:var(--theme-mid);';

            const icon = Ui.CreateElement(row, 'div', []);
            icon.style.cssText = 'width:28px; height:28px; border-radius:6px; background:var(--theme-dark); color:var(--theme-contrasting); display:flex; align-items:center; justify-content:center; flex-shrink:0; font-size:14px;';
            icon.innerHTML = `<i class="bi ${cfg.itemIcon}"></i>`;

            const text = Ui.CreateElement(row, 'div', []);
            text.style.cssText = 'flex:1; min-width:0; display:flex; flex-direction:column;';
            const nameEl = Ui.CreateElement(text, 'div', []);
            nameEl.textContent = proc || '(Unknown)';
            nameEl.style.cssText = 'font-size:14px; font-weight:bold; color:var(--theme-contrasting); overflow:hidden; text-overflow:ellipsis; white-space:nowrap;';
            if (title && title.toLowerCase() !== proc.toLowerCase()) {
                const sub = Ui.CreateElement(text, 'div', []);
                sub.textContent = title;
                sub.style.cssText = 'font-size:11px; opacity:0.65; color:var(--theme-contrasting); overflow:hidden; text-overflow:ellipsis; white-space:nowrap;';
            }

            const rmBtn = Ui.CreateElement(row, 'button', ['settings-button-basic']);
            rmBtn.type = 'button';
            rmBtn.title = 'Remove';
            rmBtn.style.cssText = 'width:28px; height:28px; margin:0; padding:0; display:flex; align-items:center; justify-content:center; flex-shrink:0; background:var(--theme-hi); color:var(--theme-contrasting); font-size:13px; cursor:pointer;';
            rmBtn.innerHTML = '<i class="bi bi-x-lg"></i>';
            rmBtn.addEventListener('click', () => {
                items.splice(idx, 1);
                saveItems();
            });
        });
    };

    const renderPicker = () => {
        pickerList.replaceChildren();
        if (loading) {
            const msg = Ui.CreateElement(pickerList, 'div', []);
            msg.textContent = 'Loading windows...';
            msg.style.cssText = 'font-size:12px; opacity:0.7; color:var(--theme-contrasting); padding:6px;';
            return;
        }
        if (processes.length === 0) {
            const msg = Ui.CreateElement(pickerList, 'div', []);
            msg.textContent = cfg.emptyPickerText;
            msg.style.cssText = 'font-size:12px; opacity:0.7; color:var(--theme-contrasting); padding:6px;';
            return;
        }
        processes.forEach(p => {
            const proc = procNameOf(p);
            const title = titleOf(p);
            const exists = items.some(x => procNameOf(x).toLowerCase() === proc.toLowerCase());

            const opt = Ui.CreateElement(pickerList, 'button', ['settings-button-basic']);
            opt.type = 'button';
            opt.disabled = exists;
            opt.style.cssText = `width:100%; height:auto; min-height:38px; margin:0; padding:6px 10px; display:flex; align-items:center; justify-content:space-between; gap:8px; text-align:left; cursor:${exists ? 'default' : 'pointer'}; opacity:${exists ? '0.45' : '1'};`;

            const info = Ui.CreateElement(opt, 'div', []);
            info.style.cssText = 'flex:1; min-width:0; display:flex; flex-direction:column;';
            const pName = Ui.CreateElement(info, 'div', []);
            pName.textContent = proc;
            pName.style.cssText = 'font-size:13px; font-weight:bold; color:var(--theme-contrasting); overflow:hidden; text-overflow:ellipsis; white-space:nowrap;';
            if (title) {
                const pTitle = Ui.CreateElement(info, 'div', []);
                pTitle.textContent = title;
                pTitle.style.cssText = 'font-size:11px; opacity:0.65; color:var(--theme-contrasting); overflow:hidden; text-overflow:ellipsis; white-space:nowrap;';
            }

            const mark = Ui.CreateElement(opt, 'i', ['bi', exists ? 'bi-check-lg' : 'bi-plus-lg']);
            mark.style.cssText = 'font-size:14px; color:var(--theme-accent); flex-shrink:0;';

            if (!exists) {
                opt.addEventListener('click', () => {
                    const newEntry = cfg.buildItem
                        ? cfg.buildItem(p, { proc, title })
                        : { [cfg.itemKey]: proc, [cfg.titleKey]: title, Enabled: true };
                    items.push(newEntry);
                    saveItems();
                });
            }
        });
    };

    const requestProcesses = () => {
        if (!cfg.requestCommand) return;
        loading = true;
        renderPicker();
        Api.Send(cfg.requestCommand, null, null);
    };

    makeMiniBtn('bi-arrow-clockwise', 'Refresh', requestProcesses);
    makeMiniBtn('bi-x-lg', 'Close', () => { pickerOpen = false; picker.style.display = 'none'; });

    addBtn.addEventListener('click', () => {
        setTimeout(() => addBtn.blur(), 100);
        pickerOpen = !pickerOpen;
        picker.style.display = pickerOpen ? 'flex' : 'none';
        if (pickerOpen) requestProcesses();
    });

    renderList();
    itemLists.set(id, {
        responseCommand: cfg.responseCommand,
        setItems: (val) => { items = parseListItems(val); renderList(); if (pickerOpen) renderPicker(); },
        setProcesses: (list) => { loading = false; processes = Array.isArray(list) ? list : []; if (pickerOpen) renderPicker(); }
    });
};


const addSetting = (sectionObj, set) => {
    const { type, id, name, description, default: defaultValue, options, unit, reliesOnSetting, paddingLeft } = set;
    const setting = new Ui.Setting(type, name, description, defaultValue, options, unit, reliesOnSetting);
    const startIdx = sectionObj.Background.children.length;

    Object.keys(set).forEach((key) => {
        if (key !== 'type' && key !== 'id' && set[key] !== undefined) {
            setting[key] = set[key];
        }
    });

    setting.internalName = id;
    setting.sectionID = sectionObj.Name;

    const componentCreators = {
        [Ui.ComponentType.Toggle]: () => Ui.Toggle(setting, defaultValue, options, sectionObj.Background),
        [Ui.ComponentType.Button]: () => Ui.Button(setting, sectionObj.Background),
        [Ui.ComponentType.Slider]: () => {
            Ui.Slider(setting, defaultValue, options, unit, sectionObj.Background, 300);
            const el = document.getElementById(id);
            if (el) Ui.UpdateSliderUI(el, defaultValue);
        },
        [Ui.ComponentType.Dropdown]: () => {
            if (Ui.SettingDropdown) {
                Ui.SettingDropdown(setting, defaultValue, options, sectionObj.Background, 300);
            } else if (Ui.Dropdown) {
                Ui.Dropdown(sectionObj.Background, 'down', options, defaultValue, 38, 7, 300);
            }
        },
        [ITEM_LIST_TYPE]: () => createItemListSetting(setting, defaultValue, sectionObj.Background)
    };

    if (componentCreators[type]) componentCreators[type]();
    if (description || type === Ui.ComponentType.Text) {
        const descId = id ? id + '_Desc' : null;
        Ui.Description(sectionObj.Background, description || '', true, descId);
        const descEl = descId
            ? document.getElementById(descId)
            : sectionObj.Background.querySelector('.description-container:last-child .description-text');
        if (descEl && description) {
            descEl.innerHTML = description;
        }
    }

    Ui.Divider(sectionObj.Background, 'divider', id);

    const nodes = Array.from(sectionObj.Background.children).slice(startIdx);

    if (paddingLeft != null) {
        const padVal = typeof paddingLeft === 'number' ? `${paddingLeft}px` : paddingLeft;
        nodes.forEach(n => {
            n.style.paddingLeft = padVal;
        });
    }

    if (reliesOnSetting?.name != null) {
        nodes.forEach(n => {
            n.removeAttribute('reliesOnSetting');
            n.querySelectorAll('[reliesOnSetting]').forEach(el => el.removeAttribute('reliesOnSetting'));
        });
        reliantSettings.push({ name: reliesOnSetting.name, expected: reliesOnSetting.value, nodes, bg: sectionObj.Background });
    }
};

// --- Build Sections ---
SECTIONS.forEach((s) => {
    const sectionName = s.name ? s.name.trim() : '';
    const section = new Ui.Section(s.name, s.priority, pageRoot);
    const bg = section.Background;

    bg.style.marginTop = '45px';

    const secHeader = document.createElement('div');
    secHeader.className = 'page-section-text custom-tweak-header';
    secHeader.setAttribute('role', 'button');
    secHeader.dataset.xsoComponent = 'button';
    secHeader.style.cssText = 'cursor:pointer; display:flex; justify-content:space-between; align-items:center; user-select:none; transition:font-weight 0.1s ease, transform 0.1s ease; transform-origin:left center;';

    const titleSpan = document.createElement('span');
    titleSpan.textContent = sectionName;
    secHeader.appendChild(titleSpan);

    const indicator = document.createElement('i');
    indicator.className = 'bi bi-chevron-down theme-font-contrast';
    indicator.style.cssText = 'transition:transform 0.2s ease; margin-left:5px; transform:rotate(-90deg);';

    const isCollapsible = sectionName && !sectionName.includes('hidden') && sectionName !== '_' && sectionName !== 'About';
    if (isCollapsible) {
        secHeader.appendChild(indicator);
    }

    bg.appendChild(secHeader);

    s.settings.forEach(set => {
        addSetting(section, set);
    });

    if (isCollapsible) {
        secHeader.addEventListener('mouseenter', () => {
            secHeader.style.fontWeight = 'bold';
            secHeader.style.transform = 'scale(1.15)';
        });

        secHeader.addEventListener('mouseleave', () => {
            secHeader.style.fontWeight = '';
            secHeader.style.transform = 'scale(1)';
        });

        const setSectionVisibility = (isCollapsed) => {
            bg.classList.toggle('section-collapsed', isCollapsed);
            indicator.style.transform = isCollapsed ? 'rotate(-90deg)' : 'rotate(0deg)';

            bg.querySelectorAll('.page-section-text:not(.custom-tweak-header)').forEach(el => el.remove());

            Array.from(bg.children).forEach(child => {
                if (child !== secHeader && !secHeader.contains(child)) {
                    if (isCollapsed) {
                        child.style.setProperty('display', 'none', 'important');
                    } else {
                        child.style.removeProperty('display');
                    }
                }
            });

            if (!isCollapsed) syncReliant(bg);
        };

        secHeader.addEventListener('click', () => {
            const rectBefore = secHeader.getBoundingClientRect().top;
            const isCurrentlyCollapsed = bg.classList.contains('section-collapsed');

            setSectionVisibility(!isCurrentlyCollapsed);

            const rectAfter = secHeader.getBoundingClientRect().top;
            pageRoot.scrollTop += (rectAfter - rectBefore);
        });

        const initCollapse = () => setSectionVisibility(true);
        initCollapse();
        requestAnimationFrame(initCollapse);
        setTimeout(initCollapse, 50);
        setTimeout(initCollapse, 200);
    }
});

// --- Reliant Settings Sync ---
new Set(reliantSettings.map(r => r.name)).forEach(name => {
    const el = document.getElementById(name);
    if (!el) return;
    if (el._xsoDropdown) {
        new MutationObserver(() => queueMicrotask(() => syncReliant()))
            .observe(el, { subtree: true, attributes: true, attributeFilter: ['aria-selected'] });
    } else {
        el.addEventListener('change', () => syncReliant());
        el.addEventListener('input', () => syncReliant());
    }
});

const hookSocketReliant = (sock) => {
    if (!sock || sock.__xsoReliant) return;
    sock.__xsoReliant = true;
    sock.addEventListener('message', e => {
        try {
            const decoded = Api.Parse(e);
            if (decoded?.Command === 'UpdateSettings') {
                queueMicrotask(() => syncReliant());
                itemLists.forEach((ctrl, key) => {
                    if (decoded.JsonData && key in decoded.JsonData) ctrl.setItems(decoded.JsonData[key]);
                });
            } else {
                itemLists.forEach(ctrl => {
                    if (ctrl.responseCommand && decoded?.Command === ctrl.responseCommand) {
                        ctrl.setProcesses(decoded.JsonData);
                    }
                });
            }
        } catch (_) {}
    });
};

if (Api?.Client) {
    hookSocketReliant(Api.Client.Socket);
    try {
        let s = Api.Client.Socket;
        Object.defineProperty(Api.Client, 'Socket', { get: () => s, set: v => { s = v; hookSocketReliant(v); }, configurable: true, enumerable: true });
    } catch (_) {}
}

syncReliant();

// --- Navigation Management ---
const pageKey = 'XSOverlayTweak';

function registerCustomPage() {
    if (window.context) {
        if (window.context.sidebarButtons && !window.context.sidebarButtons[pageKey]) {
            window.context.sidebarButtons[pageKey] = navBtn;
        }
        if (window.context.SettingsLayout && !window.context.SettingsLayout[pageKey]) {
            window.context.SettingsLayout[pageKey] = {};
        }
        if (window.context.Settings && Array.isArray(window.context.Settings.UiPages)) {
            const pages = window.context.Settings.UiPages;
            let pageObj = pages.find(p => p && p.Name === pageKey);
            if (!pageObj) {
                pageObj = { Name: pageKey, Sections: [], UiRoot: pageRoot };
                pages.push(pageObj);
            } else {
                pageObj.UiRoot = pageRoot;
            }
        }
    }
}

registerCustomPage();

function updateHtmlDescriptions() {
    pageRoot.querySelectorAll('.description-text').forEach(el => {
        const key = el.getAttribute('translationKey');
        if (key && key.includes('<')) {
            el.innerHTML = window.TextConvert?.tmpToHtml(key) ?? key;
        }
    });
}

let lastActivationTime = 0;
function activateCustomPage() {
    const now = Date.now();
    if (now - lastActivationTime < 200)
        return;
    lastActivationTime = now;

    registerCustomPage();
    updateHtmlDescriptions();

    if (typeof window.OnSwitchPage === 'function') {
        window.OnSwitchPage(pageKey);
    }

    wrapper.querySelectorAll('.page-container, .page-container-no-overflow').forEach(p => {
        if (p !== pageRoot) {
            p.style.animation = '0.3s ease fade-out forwards';
        }
    });

    pageRoot.style.animation = 'none';
    void pageRoot.offsetHeight;
    pageRoot.style.animation = '0.3s ease fade-in forwards';

    sidebar.querySelectorAll('.side-bar-button').forEach(b => {
        const isTarget = (b === navBtn);
        b.classList.toggle('side-bar-button-selected', isTarget);
        if (b.firstElementChild) {
            b.firstElementChild.classList.toggle('selected-icon', isTarget);
        }
    });
}

navBtn.addEventListener('click', (e) => {
    setTimeout(() => navBtn.blur(), 150);
    activateCustomPage();
    e.preventDefault();
});

navBtn.addEventListener('pointerup', (e) => {
    if (e.button === 0) {
        activateCustomPage();
    }
});

// --- Settings Sync Listener ---
if (Api.Client && Api.Client.Socket) {
    if (Api.Client.Socket.readyState === WebSocket.OPEN) {
        Api.Send(Api.Commands.RequestGetSettings, null, null);
    }
}

return 'XSOverlayTweak_Setting injected';
} catch (err) {
    window.XSOverlayTweak_Setting = false;
    console.error('[XSOverlayTweak] setting.js error:', err);
}
