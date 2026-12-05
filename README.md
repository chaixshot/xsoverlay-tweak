<div align="center">

  # XSOverlay Tweak
  ### Quality-of-life [XSOverlay](https://store.steampowered.com/app/1173510/XSOverlay/) improvements, including frame rate override, pointer laser, and issue fixes. 
</div>

## 🖥️ Screenshot
<img src="./img/screenshot_1.jpeg" width="800"> <img src="./img/screenshot_2.jpeg" width="400"> <img src="./img/screenshot_3.jpeg" width="400">

## Features

### 🖱️ Cursor
- **Cursor Moving Interaction**: Fix where Windows cursor movement events fail to interact with elements (e.g. taskbar previews or tray icons).
- **Double Click Confirm**: Ensures reliable and precise double-clicking using XSOverlay double-click delay and Windows speed settings.
- **Handle Scrolling**: Support horizontal scrolling.
- **Pull Trigger Click Threshold**: Trigger pull threshold required to trigger a Left Click using SteamVR Input.

### 👈 Pointer
- **Inactive Highlight**: Highlights the inactive hand's Pointer in red for easier identification.
- **Inactive Opacity**: Sets opacity level for the inactive hand's Pointer.
- **Scale Multiplier**: Multiplier for the Pointer scale relative to global XSOverlay settings.
- **Pull Trigger Pointer Lock/Smooth**: Locks/Smooths Pointer while the Trigger is held for easier double-clicking.
- **Two Handed Mode**: Allows both hands to become active at the same time to perform clicks simultaneously.

### 🖐️ Wrist
- **Dashboard Wrist**: Allows the Wrist Overlay to be displayed over the SteamVR Dashboard.
- **fpsVR Socket**: Attaches the fpsVR overlay to a specific socket position of XSOverlay.
- **Hide Battery**: Hide the Wrist Overlay battery information widget.
- **Hide Invalid Battery**: Hide invalid battery devices from Wrist Overlay.
- **Wrist Clip Distance**: Wrist Overlay auto hide based on head distance.
- **Wrist Over Position**: Increases allowed positioning radius of the Wrist Overlay.
- **Wrist State Restore**: Restore last Wrist Overlay state at launch.

### ⌨️ Keyboard
- **Ctrl Key Sticky**: Added double-tap to the Ctrl key for sticky toggle.
- **Keyboard Holding Indicator**: Key-pressed animation while a key is held or sticky.
- **Layout Keyboard State**: Saves current keyboard state to the selected profile.
- **Anti Stutter Spam**: Fix keyboard WebView typing stutter causing stuck and spamming key presses.

### 🖱️ Mouse
- **Mouse Button Swap**: Detects Windows 'Switch primary and secondary buttons' setting to auto-swap controller bindings.
- **Mouse Navigation**: Custom keybindings for Mouse Forward/Back navigation.
- **Physical Mouse Detector**: Relinquishes Pointer control when physical mouse movement is detected.

### 🪟 Focused Window
- **Elevated**: Action when focused window runs as Administrator and XSOverlay as User to prevent deadlocks.
- **Hang**: Action when focused window hangs or stops responding.
- **Fullscreen**: Action if current focused or game window is in fullscreen mode when entering Layout Mode.

### 📳 Haptic Feedback
- **Double Click**: Haptic feedback on double-click.
- **Grab**: Haptic feedback when grabbing any overlay.
- **Keyboard Press**: Haptic feedback when pressing a keyboard key.
- **Overlay Swapping**: Haptic feedback when switching overlays.
- **Sticky Key Haptic**: Haptic feedback when a sticky key is pressed.
- **Pull Trigger Pointer Lock Haptic**: Haptic feedback when pull trigger pointer lock activates.
- **Toggle Layout Mode**: Haptic feedback when toggling layout mode.

### ✨ Overlay
- **Default Capture Overlay Texture**: Initializes capture overlay with a white texture to prevent invisibility on spawn.
- **Overlay Attach Smooth**: Adds position and rotation dampening options to Window Settings flyout.
- **Overlay Confirm Close**: Requires pressing the close button three times to close.
- **Overlay Curve Auto Refresh**: Automatically applies overlay curve changes to active behaviors.
- **Window Toolbar Gesture**: Right-click on window toolbar to switch windows or use thumbstick scrolling.
- **Window Toolbar Keyboard**: Add a keyboard summon button to the capture overlay toolbar.

### ✨ Quality of Life
- **Notification Leashed Tracker**: Notification tracking using leash-like behavior.
- **WebView Wider Scroll**: Makes WebView scrollbar wider for easier interaction.
- **Windows Accent Color**: Syncs Windows DWM accent color with XSOverlay.

### 🔧 Fix
- **Window List Safety**: Suppresses Windows Graphics Capture COMExceptions to prevent crashes when querying window lists.

## ⛏️ Installation
1. Download the plugin ZIP from [Releases](https://github.com/chaixshot/xsoverlay-tweak/releases/latest)
2. Extract the ZIP.
3. Run `auto-patch.bat` (or `auto-patch.ps1`), which will automatically find your XSOverlay installation and apply the patch.
   Alternatively, manual installation steps:
   1. The working folder is `Steam\steamapps\common\XSOverlay\Modules\ApplicationCore`.
   2. Change the original `XSOverlay.App.dll` to `XSOverlay.App.Original.dll`; do not delete it.
   3. Drop the `XSOverlay.App.dll` file and `mods` folder into the `XSOverlay\Modules\ApplicationCore` folder.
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

## 🔨 Build From Source
1. Download the repo from [GitHub](https://github.com/chaixshot/xsoverlay-font-changer/archive/refs/heads/main.zip)
2. Open ***.sln** via [Visual Studio 2026](https://visualstudio.microsoft.com/downloads/)
3. Build Solution (Ctrl+Shift+B)

## Other Mods
- [Xsoverlay Font Changer](https://github.com/chaixshot/xsoverlay-font-changer): Change the XSOverlay font to your own lovely one.
- [Xsoverlay Keyboard OSC](https://github.com/nyakowint/xsoverlay-keyboard-osc): Make XSOverlay a usable chatbox input for VRChat through OSC.

## Credits
- **[XSOverlay](https://store.steampowered.com/app/1173510/XSOverlay/):** The original application by Xiexe.
- **[Harmony](https://github.com/pardeike/harmony):** A library for patching, replacing and decorating .NET and Mono methods during runtime.
