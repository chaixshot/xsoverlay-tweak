<div align="center">

  # XSOverlay Tweak
  ### Quality-of-life [XSOverlay](https://store.steampowered.com/app/1173510/XSOverlay/) improvements, including frame rate override, pointer laser, and issue fixes. 
</div>

## 🖥️ Screenshot
<img src="./doc/screenshot_1.jpeg" width="800"> <img src="./doc/screenshot_2.jpeg" width="400"> <img src="./doc/screenshot_3.jpeg" width="400">

## Features

### 🖱️ Cursor
- **Cursor Hover Interaction Fix**: Fixes Windows cursor movement events so hover actions (like taskbar thumbnail previews or system tray dragging) work properly.
- **Desktop Cursor Scaling**: Desktop cursor overlay scaling relative to target overlay size and distance.
- **Reliable Double Click**: Ensures double-clicking is reliable and precise, using double-click delay settings from XSOverlay and Windows.
- **Horizontal Scrolling**: Enables horizontal scrolling support using controller thumbsticks or gestures.
- **Trigger Click Threshold**: The trigger pull threshold required to trigger a Left Click (uses the Trigger Value from SteamVR Input).

### 👈 Pointer
- **Highlight Inactive Pointer**: Highlights the inactive hand's laser pointer in red for easier identification.
- **Inactive Pointer Opacity**: Sets the opacity level for the inactive hand's laser pointer.
- **Pointer Scale Multiplier**: Multiplier for pointer and cursor scale relative to the global XSOverlay setting.
- **Trigger Pointer Lock & Smoothing**: Locks or smooths the pointer while holding the trigger to prevent hand movement jitter during double clicking (uses Trigger Value from SteamVR Input and Double Click Delay from XSOverlay settings).
- **Pointer Lock Haptic**: Plays haptic feedback when Trigger Pointer Lock or Smoothing is active.
- **Two-Handed Pointer Mode**: Allows both hand pointers to stay active simultaneously for dual-handed interaction.

### 🖐️ Wrist
- **Show Wrist on VR Dashboard**: Keeps the Wrist Overlay visible while the SteamVR Dashboard is open.
- **fpsVR Socket Attachment**: Attaches the fpsVR overlay to a specified socket position on XSOverlay.
- **Hide Battery Widget**: Hides the battery status widget on the Wrist Overlay.
- **Hide Disconnected Battery Devices**: Hides devices with invalid or disconnected battery status from the Wrist Overlay.
- **Wrist Auto-Hide Distance**: Automatically hides the Wrist Overlay when beyond this distance from your headset.
- **Extended Wrist Placement Radius**: Increases the allowed positioning radius and movement range of the Wrist Overlay.
- **Restore Wrist Overlay State**: Restores the last Wrist Overlay visibility state when launching XSOverlay.

### ⌨️ Keyboard
- **Sticky Ctrl Key (Double-Tap)**: Enables double-tapping the Ctrl key on the virtual keyboard to lock it in sticky mode.
- **Key Hold Animation**: Displays key-pressed visual animations while a virtual keyboard key is held down or sticky.
- **Save Keyboard State in Layouts**: Saves and restores the virtual keyboard open state with your overlay layout profiles.
- **Typing Stutter Spam Fix**: Prevents stuck or spamming key presses caused by WebView frame stutters while typing.

### 🖱️ Mouse
- **Auto-Swap Primary Mouse Buttons**: Detects Windows primary/secondary mouse button swap setting and updates controller bindings automatically.
- **Mouse Back & Forward Navigation**: Custom keybindings for Mouse Back and Forward navigation (Press 'Bindings' tab in XSOverlay settings to open SteamVR bindings menu; edit Current Binding, add and assign button click mode for 'MouseBack' and 'Forward').
- **Physical Mouse Override**: Relinquishes VR pointer control when physical mouse movement is detected. Click VR pointer to regain control.

### 🪟 Focused Window
- **Admin Window Action**: Action taken when the focused window runs as Administrator while XSOverlay runs as User, preventing interaction deadlocks.
- **Unresponsive Window Action**: Action taken when the focused window is unresponsive or frozen, preventing interaction deadlocks.
- **Fullscreen Window Action**: Action taken when toggling Layout Mode while the focused window or game is in fullscreen.
- **Fullscreen Action Excluded Processes**: List of process names excluded from Fullscreen Window handling.

### 📳 Haptic Feedback
- **Double Click Haptic**: Plays haptic feedback when double-clicking.
- **Overlay Grab Haptic**: Plays haptic feedback when grabbing any overlay.
- **Keyboard Key Press Haptic**: Plays haptic feedback when pressing a key on the virtual keyboard.
- **Overlay Switch Haptic**: Plays haptic feedback when the laser pointer switches target overlays.
- **Sticky Key Toggle Haptic**: Plays haptic feedback when a virtual keyboard key toggles sticky state.
- **Layout Mode Toggle Haptic**: Plays haptic feedback when entering or exiting Layout Mode.

### ✨ Overlay
- **Default White Texture**: Initializes new capture overlays with a default white texture to prevent invisible spawns.
- **Smooth Device-Attached Overlays**: Adds position and rotation smoothing controls to the Window Settings flyout for device-attached overlays.
- **Triple-Click Overlay Close**: Requires pressing the close overlay button three times to close, preventing accidental window closure.
- **Auto-Refresh Overlay Curvature**: Automatically applies Overlay Curve changes to all active overlay behaviors.

### 💡 Quality of Life
- **Leashed Notification Movement**: Tracks notification popups using smooth leash-style physics instead of rigid movement.
- **Wider Web View Scrollbars**: Makes Web View scrollbars wider for easier VR pointer interaction.
- **Use Windows Accent Color**: Uses Windows system accent color for XSOverlay UI theme highlights.

### 🔔 Windows Notifications
- **Forward Windows Notifications**: Event-driven Windows toast notification listener that forwards desktop notifications directly into XSOverlay.
- **Dynamic Display Duration**: Automatically scales notification display time from word count and reading speed (WPM).
- **Whitelist / Blacklist App Filter**: Include or exclude apps by App Name or Package ID from detected notification/running apps or manual entry.

### 🧰 Window Toolbar
- **Curved Window Toolbar**: Curves the Window Toolbar to match the curvature of its attached window.
- **Toolbar Switch & Scroll Gesture**: Right-click toolbar to switch to previous window, or scroll thumbstick to browse the window list.
- **Toolbar Keyboard Button**: Adds a virtual keyboard toggle button to the Window Toolbar.
- **Toolbar Shortcuts**: Toggle individual shortcut buttons on the Window Toolbar including Copy, Paste, Cut, Undo, Redo, Show Desktop, Back, Forward, Close Window, Close App, Task View, and Switch Window.

### 🔧 Fix
- **1-Frame Cursor Jump Fix**: Fixes 1-frame cursor jump when switching active hand by pressing the trigger button.
- **Safe Window List Querying**: Prevents crashes and unhandled exceptions by suppressing Windows Graphics Capture COMExceptions when querying window lists.

### ℹ️ About
- **Update Notifications**: Displays a notification when a new version of XSOverlay Tweak is available.

## ⛏️ Installation
1. Download the plugin ZIP from [Releases](https://github.com/chaixshot/xsoverlay-tweak/releases/latest)
2. Extract the ZIP.
3. Run `auto-patch.bat` (or `auto-patch.ps1`), which will automatically find your XSOverlay installation and apply the patch.
   Alternatively, manual installation steps:
   1. The working folder is `Steam\steamapps\common\XSOverlay\Modules\ApplicationCore`.
   2. Ensure XSOverlay is closed before proceeding.
   3. Rename the original `XSOverlay.App.dll` to `XSOverlay.App.Original.dll` (**do not delete it**).
   4. Copy the loader `XSOverlay.App.dll` and the `plugins` folder into `XSOverlay\Modules\ApplicationCore`.
   5. Copy untrimmed .NET 10 runtime DLLs: `%ProgramFiles%\dotnet\shared\Microsoft.NETCore.App\10.0.*` on your system, copy all `*.dll` files from the latest `10.0.x` folder into `XSOverlay\Modules\ApplicationCore`.
4. Launch XSOverlay.
5. Enjoy!

## ⚙️ Configuration

This mod injects a custom settings page directly into the XSOverlay UI.

1. Open the XSOverlay **Settings** menu.
2. Click on the **XSOverlay Tweak** (wrench icon) tab in the sidebar.
3. Adjust settings in real-time.

## 🖱️ Mouse Navigation Setup
To use the Mouse Back/Forward features:
1. Open XSOverlay Settings and go to the **Bindings** tab.
2. This opens the SteamVR bindings menu.
3. Edit your current binding and add a button for the `Mouse Back` and `Mouse Forward` actions.

## 🔔 Windows Notification Access Setup
If `Forward Windows Notifications` fails or logs `Windows Notification access denied`, grant notification access in Windows:

### Windows 10
1. Open **Settings** (`Win + I`) and go to **Privacy**.
2. Select **Notifications** under **App permissions** in the left sidebar.
3. Turn on **Allow access to notifications on this device** and **Allow apps to access your notifications**.
4. Ensure **XSOverlay** is set to **On** if it appears in the app list.

### Windows 11
1. Open **Settings** (`Win + I`) and go to **Privacy & security**.
2. Scroll down to **System** and select **Notifications**.
3. Turn on **Notification access** and **Let apps access your notifications**.
4. Ensure **XSOverlay** is set to **On** if it appears in the app list.

## 🔨 Build From Source
1. Download the repo from [GitHub](https://github.com/chaixshot/xsoverlay-font-changer/archive/refs/heads/main.zip)
2. Run **setup.bat** to updating repository submodules
3. Open ***.sln** via [Visual Studio 2026](https://visualstudio.microsoft.com/downloads/)
4. Build Solution (Ctrl+Shift+B)

## Other Mods
- [XSOverlay Font Changer](https://github.com/chaixshot/xsoverlay-font-changer): Change the XSOverlay font to your own lovely one.
- [XSOverlay Keyboard OSC](https://github.com/nyakowint/xsoverlay-keyboard-osc): Make XSOverlay a usable chatbox input for VRChat through OSC.

## Credits
- **[XSOverlay](https://store.steampowered.com/app/1173510/XSOverlay/):** The original application by Xiexe.
- **[Harmony](https://github.com/pardeike/harmony):** A library for patching, replacing and decorating .NET and Mono methods during runtime.
