using HarmonyLib;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.XsoHelper;

namespace xsoverlay_tweak.Patches.WindowToolbar
{
    [HarmonyPatch]
    internal class WindowToolbarShortcuts
    {
        private readonly record struct ShortcutDef(
            ConfigEntry<bool> Config,
            string Id,
            string Icon,
            string Label,
            string Action,
            byte Modifier,
            byte Key);

        private static bool isPrepared = false;
        private static BrowserOverlay toolbarOverlay;

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, int dwExtraInfo);

        private const uint KEYEVENTF_KEYDOWN = 0x0000;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private const byte VK_CONTROL = 0x11;
        private const byte VK_MENU = 0x12;
        private const byte VK_LWIN = 0x5B;
        private const byte VK_TAB = 0x09;
        private const byte VK_LEFT = 0x25;
        private const byte VK_RIGHT = 0x27;
        private const byte VK_C = 0x43;
        private const byte VK_D = 0x44;
        private const byte VK_V = 0x56;
        private const byte VK_W = 0x57;
        private const byte VK_X = 0x58;
        private const byte VK_Y = 0x59;
        private const byte VK_Z = 0x5A;
        private const byte VK_F4 = 0x73;

        private static readonly ShortcutDef[] Shortcuts =
        [
            new(XConfig.WindowToolbarShortcutCopy, "windowShortcutCopyBtn", "bi-files", "Copy", "Copy", VK_CONTROL, VK_C),
            new(XConfig.WindowToolbarShortcutPaste, "windowShortcutPasteBtn", "bi-clipboard-check", "Paste", "Paste", VK_CONTROL, VK_V),
            new(XConfig.WindowToolbarShortcutCut, "windowShortcutCutBtn", "bi-scissors", "Cut", "Cut", VK_CONTROL, VK_X),
            new(XConfig.WindowToolbarShortcutUndo, "windowShortcutUndoBtn", "bi-arrow-counterclockwise", "Undo", "Undo", VK_CONTROL, VK_Z),
            new(XConfig.WindowToolbarShortcutRedo, "windowShortcutRedoBtn", "bi-arrow-clockwise", "Redo", "Redo", VK_CONTROL, VK_Y),
            new(XConfig.WindowToolbarShortcutShowDesktop, "windowShortcutShowDesktopBtn", "bi-display", "Show Desktop", "ShowDesktop", VK_LWIN, VK_D),
            new(XConfig.WindowToolbarShortcutBack, "windowShortcutBackBtn", "bi-arrow-left", "Back", "Back", VK_MENU, VK_LEFT),
            new(XConfig.WindowToolbarShortcutForward, "windowShortcutForwardBtn", "bi-arrow-right", "Forward", "Forward", VK_MENU, VK_RIGHT),
            new(XConfig.WindowToolbarShortcutCloseWindow, "windowShortcutCloseWindowBtn", "bi-x-square", "Close Window", "CloseWindow", VK_CONTROL, VK_W),
            new(XConfig.WindowToolbarShortcutCloseApp, "windowShortcutCloseAppBtn", "bi-x-octagon", "Close Application", "CloseApp", VK_MENU, VK_F4),
            new(XConfig.WindowToolbarShortcutTaskView, "windowShortcutTaskViewBtn", "bi-window-stack", "Task View", "TaskView", VK_LWIN, VK_TAB),
            new(XConfig.WindowToolbarShortcutSwitchWindow, "windowShortcutSwitchWindowBtn", "bi-arrow-left-right", "Switch Window", "SwitchWindow", VK_MENU, VK_TAB),
        ];

        private const string ScriptInjectTemplate = @"
            (function() {
                if (window._xsoShortcutsTimer) clearInterval(window._xsoShortcutsTimer);
                window._xsoShortcutsTimer = setInterval(function() {
                    var bar = document.querySelector('.window-toolbar-bar');
                    if (!bar || typeof Ui === 'undefined' || typeof Api === 'undefined')
                        return;

                    clearInterval(window._xsoShortcutsTimer);
                    window._xsoShortcutsTimer = null;

                    var settingsBtn = document.getElementById('windowSettingsButton');

                    function addBtn(id, icon, label, action, enabled) {
                        var btn = document.getElementById(id);
                        if (!enabled) {
                            if (btn) btn.remove();
                            return;
                        }
                        if (btn) return;
                        var btnObj = Ui.CreateIconActionButton(bar, {
                            id: id,
                            iconClass: icon,
                            ariaLabel: label,
                            tooltipKey: label,
                            onClick: () => Api.Send('tweak_windowtoolbarshortcut', JSON.stringify({ Action: action }), null),
                        });
                        var el = btnObj.button || btnObj;
                        if (settingsBtn) {
                            bar.insertBefore(el, settingsBtn);
                        } else {
                            bar.appendChild(el);
                        }
                    }

                    {{BUTTONS}}
                }, 50);
            })();";

        private static readonly string ScriptRemove = $@"
            (function() {{
                if (window._xsoShortcutsTimer) {{
                    clearInterval(window._xsoShortcutsTimer);
                    window._xsoShortcutsTimer = null;
                }}
                [{string.Join(", ", Shortcuts.Select(s => $"'{s.Id}'"))}].forEach(id => {{
                    var btn = document.getElementById(id);
                    if (btn) btn.remove();
                }});
            }})();";

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            LocalizationHelper.Add(Shortcuts.Select(s => s.Label));

            foreach (ShortcutDef shortcut in Shortcuts)
                shortcut.Config.SettingChanged += (s, e) => ApplyOrRemoveToolbarShortcuts();

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "WindowToolbar", StringComparison.OrdinalIgnoreCase) && overlay != null)
                {
                    toolbarOverlay = overlay;
                    ApplyOrRemoveToolbarShortcuts();
                }
            };

            CustomAPI.OnCommandReceived += (instance, message, command, jsonData) =>
            {
                if (string.Equals(command, "tweak_windowtoolbarshortcut", StringComparison.OrdinalIgnoreCase))
                {
                    var payload = JsonSerializer.Deserialize<CustomAPI.ShortcutPayload>(jsonData ?? "{}");
                    if (!string.IsNullOrEmpty(payload?.Action))
                        ExecuteShortcut(payload.Action);
                }
            };
        }

        public static void ApplyOrRemoveToolbarShortcuts()
        {
            IBrowserSession session = toolbarOverlay?.Browser;
            if (session == null)
                return;

            int extraCount = Shortcuts.Count(s => s.Config.Value);
            WindowToolbarHelper.SetButtonCount("Shortcuts", extraCount);

            string script;
            if (extraCount > 0)
            {
                StringBuilder calls = new();
                foreach (ShortcutDef s in Shortcuts)
                {
                    calls.Append($"addBtn('{s.Id}', '{s.Icon}', '{s.Label}', '{s.Action}', {(s.Config.Value ? "true" : "false")});\n");
                }
                script = ScriptInjectTemplate.Replace("{{BUTTONS}}", calls.ToString());
            }
            else
            {
                script = ScriptRemove;
            }

            JsExecutor.Execute(session, script, delayMs: 0, logTag: "WindowToolbarShortcuts");
        }

        private static void SendKeyCombo(byte modifier, byte key)
        {
            keybd_event(modifier, 0, KEYEVENTF_KEYDOWN, 0);
            keybd_event(key, 0, KEYEVENTF_KEYDOWN, 0);
            keybd_event(key, 0, KEYEVENTF_KEYUP, 0);
            keybd_event(modifier, 0, KEYEVENTF_KEYUP, 0);
        }

        private static void ExecuteShortcut(string action)
        {
            try
            {
                foreach (ShortcutDef shortcut in Shortcuts)
                {
                    if (string.Equals(shortcut.Action, action, StringComparison.Ordinal))
                    {
                        SendKeyCombo(shortcut.Modifier, shortcut.Key);
                        Logger.Info($"Executed WindowToolbar shortcut: {action}");
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, $"Failed executing WindowToolbar shortcut: {action}");
            }
        }
    }
}
