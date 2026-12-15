<div align="center">

  # XSOverlay Tweak
  ### Quality-of-life [XSOverlay](https://store.steampowered.com/app/1173510/XSOverlay/) improvements, including frame rate override, pointer laser, and issue fixes. 
</div>

## 🖥️ Screenshot
<img src="./doc/screenshot_1.jpeg" width="800"> <img src="./doc/screenshot_2.jpeg" width="400"> <img src="./doc/screenshot_3.jpeg" width="400">

## Features

### 🖱️ Cursor
- **Cursor Moving Interaction Fix**: Fix where Windows cursor movement events fail to interact with elements (e.g. taskbar thumbnail previews or tray icons).
- **Double Click Confirm**: Ensures reliable and precise double-clicking using XSOverlay double-click delay and Windows double-click speed setting.
- **Handle Scrolling**: Support horizontal scrolling.
- **Pull Trigger Click Threshold**: Trigger pull threshold required to trigger a Left Click using SteamVR Input.

### 👈 Pointer
- **Inactive Pointer Highlight**: Highlights the inactive hand's Pointer in red for easier identification.
- **Inactive Pointer Opacity**: Sets the opacity level for the inactive hand's Pointer.
- **Pointer Scale Multiplier**: Multiplier for the Pointer scale relative to global XSOverlay settings.
- **Pull Trigger Pointer Lock/Smooth**: Locks or smooths the Pointer while the Trigger is held for easier double-clicking.
- **Two Handed Mode**: Allows both hands to become active at the same time to perform clicks simultaneously.

### 🖐️ Wrist
- **Dashboard Wrist**: Keeps Wrist Overlay visible while the SteamVR Dashboard is open.
- **fpsVR Socket**: Attaches the fpsVR Overlay to a specific socket position of XSOverlay.
- **Hide Battery**: Hide the Wrist Overlay battery information widget.
- **Hide Invalid Battery**: Hide invalid battery devices from the Wrist Overlay.
- **Wrist Clip Distance**: Wrist Overlay auto-hide based on head distance.
- **Wrist Over Position**: Increases the allowed positioning radius of the Wrist Overlay.
- **Wrist State Restore**: Restore the last Wrist Overlay state at launch.

### ⌨️ Keyboard
- **Ctrl Key Sticky**: Added double-tap to the Ctrl key for sticky toggle.
- **Keyboard Holding Indicator**: Displays key-pressed animation while a key is held or sticky.
- **Load Layout Keyboard**: Saves current keyboard state to the selected layout profile.
- **Stutter Spam Fix**: Fixes keyboard WebView typing stutter that caused key presses to get stuck and spam.

### 🖱️ Mouse
- **Mouse Button Swap**: Detects the Windows "Switch primary and secondary buttons" setting to auto-swap controller bindings.
- **Mouse Navigation**: Custom keybindings for Mouse Forward/Back navigation.
- **Physical Mouse Detector**: Relinquishes Pointer control when physical mouse movement is detected; click pointer to regain control.

### 🪟 Focused Window
- **Focus Window Elevated**: Action when the focused window runs as Administrator and XSOverlay runs as User to prevent interaction deadlocks.
- **Focus Window Hang**: Action when the focused window is hung or not responding to prevent interaction deadlocks.
- **Focus Window Fullscreen**: Action if current focused or game window is in fullscreen mode when entering Layout Mode.
- **Focus Window Fullscreen Excludes**: Process exclusion list for Focus Window Fullscreen handling.

### 📳 Haptic Feedback
- **Double Click Haptic**: Haptic feedback on double-click.
- **Grab Haptic**: Haptic feedback when grabbing any overlay.
- **Keyboard Press Haptic**: Haptic feedback when pressing a keyboard key.
- **Overlay Swap Haptic**: Haptic feedback when switching active overlays.
- **Sticky Key Haptic**: Haptic feedback when a sticky key is active.
- **Pull Trigger Pointer Lock Haptic**: Haptic feedback when Pull Trigger Pointer Lock activates.
- **Toggle Layout Mode Haptic**: Haptic feedback when toggling Layout Mode.

### ✨ Overlay
- **Default Capture Overlay Texture**: Initializes new Capture Overlays with a white texture to prevent initial spawn invisibility.
- **Overlay Attach Smooth**: Adds position and rotation dampening controls to the Window Settings flyout for smooth overlay attachment.
- **Overlay Confirm Close**: Requires pressing the close overlay button three times to close.
- **Overlay Curve Auto Refresh**: Automatically applies Overlay Curve changes to all active overlay behaviors.

### 🧰 Window Toolbar
- **Window Toolbar Curve**: Curves the Window Toolbar Overlay along with its attached overlay.
- **Window Toolbar Gesture**: Right-click on the Window Toolbar to switch windows or use thumbstick scrolling for the window list.
- **Window Toolbar Keyboard**: Adds a keyboard summon button to the Capture Overlay Toolbar.
- **Customizable Toolbar Shortcuts**: Toggle individual shortcut buttons on the Window Toolbar including Copy, Paste, Cut, Undo, Redo, Show Desktop, Back, Forward, Close Window, Close App, Task View, and Switch Window.

### 💡 Quality of Life
- **Notification Leashed Tracker**: Notification tracking using leash-like movement behavior instead of smooth tracking.
- **WebView Wider Scrollbar**: Makes WebView scrollbars wider for easier interaction.
- **Windows Accent Color**: Syncs Windows DWM accent color as the XSOverlay accent color.

### 🔧 Fix
- **Cursor Jump Fix**: Fixes 1-frame cursor jump when switching active hand by pressing the trigger button.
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
- [XSOverlay Font Changer](https://github.com/chaixshot/xsoverlay-font-changer): Change the XSOverlay font to your own lovely one.
- [XSOverlay Keyboard OSC](https://github.com/nyakowint/xsoverlay-keyboard-osc): Make XSOverlay a usable chatbox input for VRChat through OSC.

## Credits
- **[XSOverlay](https://store.steampowered.com/app/1173510/XSOverlay/):** The original application by Xiexe.
- **[Harmony](https://github.com/pardeike/harmony):** A library for patching, replacing and decorating .NET and Mono methods during runtime.
