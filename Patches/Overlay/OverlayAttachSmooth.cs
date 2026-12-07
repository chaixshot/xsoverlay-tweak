using HarmonyLib;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Browser;
using XSOverlay.Overlays.Interaction;
using XSOverlay.Overlays.Layouts;
using XSOverlay.Overlays.Tracking;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Overlay
{
    [HarmonyPatch]
    internal class OverlayAttachSmooth
    {
        private static bool isPrepared = false;

        public class SmoothData
        {
            public Matrix4x4 SmoothedMatrix;
            public bool WasSmooth = false;
            public bool IsMoving = false;
            public bool WasHeld = false;
            public bool IsSmooth = true;
            public bool LockRoll = true;
            public bool LockHover = true;
            public int DistThreshold = 0;
            public int AngleThreshold = 0;
            public int StopThreshold = 5;
            public float SmoothSpeed = 5f;
        }

        private struct AttachedInformation
        {
            public bool isSmooth { get; set; }
            public bool lockRoll { get; set; }
            public bool lockHover { get; set; }
            public int distThreshold { get; set; }
            public int angleThreshold { get; set; }
            public int stopThreshold { get; set; }
            public float smoothSpeed { get; set; }
            public int trackingSpace { get; set; }
        }

        private static readonly ConditionalWeakTable<LayoutSurface, SmoothData> SmoothTable = [];
        private static readonly HashSet<ulong> CurrentlyHoveredHandles = [];
        private static readonly FieldInfo HeldWindowsField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "heldWindows");
        private static readonly FieldInfo DeviceOffsetsField = AccessTools.Field(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "deviceOffsets");

        private static PropertyInfo windowPropCache;
        private static PropertyInfo WindowProp(object obj) => windowPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Window") : null);

        private static PropertyInfo contentPropCache;
        private static PropertyInfo ContentProp(object obj) => contentPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Content") : null);

        private static PropertyInfo statePropCache;
        private static PropertyInfo StateProp(object obj) => statePropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "State") : null);

        private static PropertyInfo handlePropCache;
        private static PropertyInfo HandleProp(object obj) => handlePropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Handle") : null);

        private static PropertyInfo commandPropCache;
        private static PropertyInfo CommandProp(object obj) => commandPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "Command") : null);

        private static PropertyInfo jsonDataPropCache;
        private static PropertyInfo JsonDataProp(object obj) => jsonDataPropCache ??= (obj != null ? AccessTools.Property(obj.GetType(), "JsonData") : null);

        private static FieldInfo unhandledFieldCache;
        private static FieldInfo UnhandledField(object hostCommands) => unhandledFieldCache ??= (hostCommands != null ? AccessTools.Field(hostCommands.GetType(), "unhandled") : null);

        private static readonly MethodInfo SelectedWindowMethod = AccessTools.Method(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "SelectedWindow");
        private static readonly MethodInfo WindowsMethod = AccessTools.Method(AccessTools.TypeByName("XSOverlay.App.OverlayWorkspace"), "Windows");
        private static readonly MethodInfo HostCommandsReplyMethod = AccessTools.Method(AccessTools.TypeByName("XSOverlay.App.HostCommands"), "Reply", [typeof(string), typeof(string), typeof(object), typeof(string), typeof(string)]);

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (IsEnabled() && string.Equals(name, "WindowSettings", StringComparison.OrdinalIgnoreCase))
                    InjectWindowSettingsSmoothUI(overlay);
            };
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "MoveHover")]
        [HarmonyPrefix]
        public static void TrackControllerPointerHoveredOverlays(ControllerPointer __instance, IOverlayContent target)
        {
            IOverlayContent previous = __instance.Hovered;
            if (previous != null)
                CurrentlyHoveredHandles.Remove(previous.Handle);
            if (target != null)
                CurrentlyHoveredHandles.Add(target.Handle);
        }

        private static bool IsContentHeld(ulong handle)
        {
            if (handle == 0UL) return false;

            try
            {
                if (HeldWindowsField?.GetValue(XSOverlayHelper.Workspace) is IDictionary heldDict)
                {
                    foreach (object heldObj in heldDict.Values)
                    {
                        object win = WindowProp(heldObj)?.GetValue(heldObj);
                        if (win != null)
                        {
                            object content = ContentProp(win)?.GetValue(win);
                            if (content != null)
                            {
                                ulong h = (ulong)(HandleProp(content)?.GetValue(content) ?? 0UL);
                                if (h == handle) return true;
                            }
                        }
                    }
                }
            }
            catch { }

            return false;
        }

        private static SmoothData GetSmoothData(LayoutSurface state)
        {
            if (state == null) return new SmoothData();

            if (SmoothTable.TryGetValue(state, out SmoothData existing) && existing != null)
                return existing;

            SmoothData data = new();

            try
            {
                if (state.Attributes != null && state.Attributes.ContainsKey("HmdSmooth"))
                {
                    AttachedInformation info = state.Get<AttachedInformation>("HmdSmooth", default);
                    data.IsSmooth = info.isSmooth;
                    data.LockRoll = info.lockRoll;
                    data.LockHover = info.lockHover;
                    data.DistThreshold = info.distThreshold;
                    data.AngleThreshold = info.angleThreshold;
                    data.StopThreshold = info.stopThreshold;
                    data.SmoothSpeed = info.smoothSpeed > 0f ? info.smoothSpeed : 5f;
                }
            }
            catch { }

            SmoothTable.Add(state, data);
            return data;
        }

        private static void SyncSmoothDataToSurface(LayoutSurface state, SmoothData data)
        {
            if (state == null || data == null)
                return;

            state.Set("HmdSmooth", new AttachedInformation
            {
                isSmooth = data.IsSmooth,
                lockRoll = data.LockRoll,
                lockHover = data.LockHover,
                distThreshold = data.DistThreshold,
                angleThreshold = data.AngleThreshold,
                stopThreshold = data.StopThreshold,
                smoothSpeed = data.SmoothSpeed
            });
        }

        private static float QuaternionAngle(Quaternion a, Quaternion b)
        {
            float dot = MathF.Min(MathF.Abs(Quaternion.Dot(a, b)), 1f);
            return (dot > 0.999999f) ? 0f : (MathF.Acos(dot) * 2f * (180f / MathF.PI));
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Layouts.LayoutStore), nameof(XSOverlay.Overlays.Layouts.LayoutStore.Save))]
        [HarmonyPrefix]
        public static void SaveLayoutSmoothDataToSurfaceAttributes(OverlayLayout layout)
        {
            if (!IsEnabled())
                return;

            if (layout.Windows != null)
            {
                foreach (LayoutSurface surface in layout.Windows)
                {
                    if (surface != null)
                    {
                        SmoothData data = GetSmoothData(surface);
                        SyncSmoothDataToSurface(surface, data);
                    }
                }
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Layouts.LayoutStore), nameof(XSOverlay.Overlays.Layouts.LayoutStore.Select))]
        [HarmonyPostfix]
        public static void LoadLayoutSmoothDataFromSurfaceAttributes(OverlayLayout __result)
        {
            if (!IsEnabled())
                return;

            if (__result?.Windows != null)
            {
                foreach (LayoutSurface surface in __result.Windows)
                {
                    if (surface != null)
                        GetSmoothData(surface);
                }
            }
        }

        public static void InjectWindowSettingsSmoothUI(BrowserOverlay overlay)
        {
            if (!IsEnabled())
                return;

            IBrowserSession session = overlay?.Browser;
            if (session == null)
                return;

            (LayoutSurface state, ulong handle) = GetSelectedWindowSurface();
            SmoothData data = GetSmoothData(state);
            int trackingSpace = state != null ? state.Get<int>("attachedIndex", 0) : 0;

            string isSmooth = data.IsSmooth ? "true" : "false";
            string lockRoll = data.LockRoll ? "true" : "false";
            string lockHover = data.LockHover ? "true" : "false";
            int distThreshold = data.DistThreshold;
            int angleThreshold = data.AngleThreshold;
            int stopThreshold = data.StopThreshold;
            float smoothSpeed = data.SmoothSpeed;
            int trackingSpaceVal = trackingSpace;

            string jsCode = @"(function injectTweakSmoothUI() {
                try {
                    const modifierStrip = document.querySelector('.modifier-strip');
                    const sliderGrid = document.querySelector('.slider-grid');
                    const drawer = document.querySelector('.drawer-view');
                    if (!drawer || document.getElementById('tweakLockHoverTile'))
                        return;

                    if (window.context && window.context.languageMap) {
                        window.context.languageMap['Distance'] = 'Distance';
                        window.context.languageMap['Angle'] = 'Angle';
                        window.context.languageMap['Stop Threshold'] = 'Stop Threshold';
                        window.context.languageMap['Smooth Speed'] = 'Smooth Speed';
                        window.context.languageMap['Smooth'] = 'Smooth';
                        window.context.languageMap['Lock Roll'] = 'Lock Roll';
                        window.context.languageMap['Lock Hover'] = 'Lock Hover';
                    }

                    if (sliderGrid) sliderGrid.style.flex = 'none';
                    drawer.style.overflowY = 'auto';

                    if (modifierStrip && window.Ui && typeof window.Ui.CreateIconToggleTile === 'function') {
                        if (!document.getElementById('tweakSmoothTile')) {
                            window.Ui.CreateIconToggleTile(modifierStrip, {
                                id: 'tweakSmoothTile',
                                setting: 'Smooth',
                                translationKey: 'Smooth',
                                icon: { className: 'bi-water' },
                                pressed: __IS_SMOOTH__,
                                onToggle: function(next) { if (window.sendOverlaySetting) window.sendOverlaySetting('Smooth', next); }
                            });
                        }

                        if (!document.getElementById('tweakLockRollTile')) {
                            window.Ui.CreateIconToggleTile(modifierStrip, {
                                id: 'tweakLockRollTile',
                                setting: 'LockRoll',
                                translationKey: 'Lock Roll',
                                icon: { className: 'bi-compass-fill' },
                                pressed: __LOCK_ROLL__,
                                onToggle: function(next) { if (window.sendOverlaySetting) window.sendOverlaySetting('LockRoll', next); }
                            });
                        }

                        if (!document.getElementById('tweakLockHoverTile')) {
                            window.Ui.CreateIconToggleTile(modifierStrip, {
                                id: 'tweakLockHoverTile',
                                setting: 'LockHover',
                                translationKey: 'Lock Hover',
                                icon: { className: 'bi-hand-index-thumb-fill' },
                                pressed: __LOCK_HOVER__,
                                onToggle: function(next) { if (window.sendOverlaySetting) window.sendOverlaySetting('LockHover', next); }
                            });
                        }
                    }

                    if (drawer && window.Ui && typeof window.Ui.CreateSliderCard === 'function') {
                        let tweakGrid = document.getElementById('tweakSliderGrid');
                        if (!tweakGrid) {
                            tweakGrid = document.createElement('div');
                            tweakGrid.id = 'tweakSliderGrid';
                            tweakGrid.style.display = 'grid';
                            tweakGrid.style.gridTemplateColumns = '1fr 1fr';
                            tweakGrid.style.gap = '6px';
                            tweakGrid.style.marginTop = '0px';
                            tweakGrid.style.flexShrink = '0';
                            drawer.appendChild(tweakGrid);
                        }

                        if (!document.getElementById('DistThreshold')) {
                            window.Ui.CreateSliderCard(tweakGrid, {
                                id: 'DistThreshold',
                                translationKey: 'Distance',
                                min: 0,
                                max: 150,
                                step: 5,
                                value: __DIST_THRESHOLD__,
                                formatValue: function(v) { return v + ' cm'; },
                                onChange: function(val) { if (window.sendOverlaySetting) window.sendOverlaySetting('DistThreshold', val); }
                            });
                        }

                        if (!document.getElementById('AngleThreshold')) {
                            window.Ui.CreateSliderCard(tweakGrid, {
                                id: 'AngleThreshold',
                                translationKey: 'Angle',
                                min: 0,
                                max: 120,
                                step: 5,
                                value: __ANGLE_THRESHOLD__,
                                formatValue: function(v) { return v + '°'; },
                                onChange: function(val) { if (window.sendOverlaySetting) window.sendOverlaySetting('AngleThreshold', val); }
                            });
                        }

                        if (!document.getElementById('StopThreshold')) {
                            window.Ui.CreateSliderCard(tweakGrid, {
                                id: 'StopThreshold',
                                translationKey: 'Stop Threshold',
                                min: 0,
                                max: 100,
                                step: 1,
                                value: __STOP_THRESHOLD__,
                                formatValue: function(v) { return v + ''; },
                                onChange: function(val) { if (window.sendOverlaySetting) window.sendOverlaySetting('StopThreshold', val); }
                            });
                        }

                        if (!document.getElementById('SmoothSpeed')) {
                            window.Ui.CreateSliderCard(tweakGrid, {
                                id: 'SmoothSpeed',
                                translationKey: 'Smooth Speed',
                                min: 1,
                                max: 30,
                                step: 1,
                                value: __SMOOTH_SPEED__,
                                formatValue: function(v) { return v + ''; },
                                onChange: function(val) { if (window.sendOverlaySetting) window.sendOverlaySetting('SmoothSpeed', val); }
                            });
                        }
                    }

                    function setTileState(tileId, active) {
                        var el = document.getElementById(tileId);
                        if (el) {
                            el.setAttribute('aria-pressed', active ? 'true' : 'false');
                        }
                    }

                    function updateSliderUI(cardId, val, unit) {
                        var card = document.getElementById(cardId);
                        if (!card)
                            return;
                        var input = card.tagName === 'INPUT' ? card : card.querySelector('input');
                        if (input) {
                            input.value = val;
                            input.dispatchEvent(new Event('input', { bubbles: true }));
                        }
                        var valEl = card.querySelector('.value') || card.querySelector('.slider-value') || card.querySelector('span');
                        if (valEl && card.tagName !== 'INPUT') {
                            valEl.textContent = val + (unit ? ' ' + unit : '');
                        }
                    }

                    function updateTweakVisibility(ts) {
                        var show = (ts !== 0);
                        var smoothTile = document.getElementById('tweakSmoothTile');
                        var rollTile = document.getElementById('tweakLockRollTile');
                        var hoverTile = document.getElementById('tweakLockHoverTile');
                        var sliderGrid = document.getElementById('tweakSliderGrid');

                        if (smoothTile) smoothTile.style.display = show ? '' : 'none';
                        if (rollTile) rollTile.style.display = show ? '' : 'none';
                        if (hoverTile) hoverTile.style.display = show ? '' : 'none';
                        if (sliderGrid) sliderGrid.style.display = show ? 'grid' : 'none';
                    }

                    updateTweakVisibility(__TRACKING_SPACE__);

                    if (window.Api && window.Api.Client && window.Api.Client.Socket) {
                        window.Api.Client.Socket.addEventListener('message', function(msg) {
                            try {
                                var decoded = window.Api.Parse ? window.Api.Parse(msg) : JSON.parse(msg.data);
                                if (decoded && (decoded.Command === 'UpdateActiveOverlayInformation' || decoded.Command === 'UpdateAttachedInformation')) {
                                    var data = typeof decoded.JsonData === 'string' ? JSON.parse(decoded.JsonData) : decoded.JsonData;
                                    if (data) {
                                        if (data.isSmooth !== undefined) setTileState('tweakSmoothTile', !!data.isSmooth);
                                        if (data.lockRoll !== undefined) setTileState('tweakLockRollTile', !!data.lockRoll);
                                        if (data.lockHover !== undefined) setTileState('tweakLockHoverTile', !!data.lockHover);

                                        if (data.distThreshold !== undefined) updateSliderUI('DistThreshold', data.distThreshold, 'cm');
                                        if (data.angleThreshold !== undefined) updateSliderUI('AngleThreshold', data.angleThreshold, '°');
                                        if (data.stopThreshold !== undefined) updateSliderUI('StopThreshold', data.stopThreshold, '');
                                        if (data.smoothSpeed !== undefined) updateSliderUI('SmoothSpeed', data.smoothSpeed, '');

                                        if (data.trackingSpace !== undefined) updateTweakVisibility(data.trackingSpace);
                                    }
                                }
                            } catch(e) {}
                        });
                    }
                } catch (e) {
                    console.error('[Tweak Smooth Inject Error]', e);
                }
            })()";

            jsCode = jsCode
                .Replace("__IS_SMOOTH__", isSmooth)
                .Replace("__LOCK_ROLL__", lockRoll)
                .Replace("__LOCK_HOVER__", lockHover)
                .Replace("__DIST_THRESHOLD__", distThreshold.ToString())
                .Replace("__ANGLE_THRESHOLD__", angleThreshold.ToString())
                .Replace("__STOP_THRESHOLD__", stopThreshold.ToString())
                .Replace("__SMOOTH_SPEED__", smoothSpeed.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Replace("__TRACKING_SPACE__", trackingSpaceVal.ToString());

            JsExecutor.Execute(session, jsCode, delayMs: 500, logTag: "OverlayAttachSmooth");
        }

        private static (LayoutSurface state, ulong handle) GetSelectedWindowSurface()
        {
            if (XSOverlayHelper.Workspace == null) return (null, 0UL);
            try
            {
                object selectedWindow = SelectedWindowMethod?.Invoke(XSOverlayHelper.Workspace, null);

                if (selectedWindow != null)
                {
                    object content = ContentProp(selectedWindow)?.GetValue(selectedWindow);
                    LayoutSurface state = StateProp(selectedWindow)?.GetValue(selectedWindow) as LayoutSurface;

                    ulong handle = 0UL;
                    if (content != null)
                    {
                        handle = (ulong)(HandleProp(content)?.GetValue(content) ?? 0UL);
                    }

                    return (state, handle);
                }
            }
            catch { }
            return (null, 0UL);
        }

        private static (LayoutSurface surface, ulong handle) FindSurfaceAndHandleForOffset(Matrix4x4 offset)
        {
            if (XSOverlayHelper.Workspace == null) return (null, 0UL);
            try
            {
                if (DeviceOffsetsField?.GetValue(XSOverlayHelper.Workspace) is IDictionary offsetsDict)
                {
                    ulong matchedHandle = 0UL;
                    foreach (DictionaryEntry entry in offsetsDict)
                    {
                        if (entry.Value is Matrix4x4 m && m == offset)
                        {
                            matchedHandle = (ulong)entry.Key;
                            break;
                        }
                    }

                    if (matchedHandle != 0UL)
                    {
                        if (WindowsMethod?.Invoke(XSOverlayHelper.Workspace, null) is Array windowsArray)
                        {
                            foreach (object win in windowsArray)
                            {
                                object content = ContentProp(win)?.GetValue(win);
                                if (content != null)
                                {
                                    ulong handle = (ulong)(HandleProp(content)?.GetValue(content) ?? 0UL);
                                    if (handle == matchedHandle)
                                    {
                                        LayoutSurface state = StateProp(win)?.GetValue(win) as LayoutSurface;
                                        return (state, matchedHandle);
                                    }
                                }
                            }
                        }
                        return (null, matchedHandle);
                    }
                }
            }
            catch { }
            return (null, 0UL);
        }

        [HarmonyPatch("XSOverlay.App.HostCommands", "Reply")]
        [HarmonyPostfix]
        public static void SyncAttachedInformationOnActiveOverlayReply(object __instance, string target, string command)
        {
            if (!IsEnabled())
                return;
            if (!string.Equals(command, "UpdateActiveOverlayInformation", StringComparison.OrdinalIgnoreCase))
                return;

            (LayoutSurface state, ulong handle) = GetSelectedWindowSurface();
            if (state != null)
            {
                SmoothData data = GetSmoothData(state);
                int trackingSpace = state.Get<int>("attachedIndex", 0);
                AttachedInformation info = new()
                {
                    isSmooth = data.IsSmooth,
                    lockRoll = data.LockRoll,
                    lockHover = data.LockHover,
                    distThreshold = data.DistThreshold,
                    angleThreshold = data.AngleThreshold,
                    stopThreshold = data.StopThreshold,
                    smoothSpeed = data.SmoothSpeed,
                    trackingSpace = trackingSpace
                };

                HostCommandsReplyMethod?.Invoke(__instance, [target ?? "systemui_windowsettings", "UpdateAttachedInformation", info, null, null]);
            }
        }

        [HarmonyPatch("XSOverlay.App.HostCommands", "Dispatch")]
        [HarmonyPrefix]
        public static void HandleOverlaySettingAndInformationCommands(object message)
        {
            if (!IsEnabled())
                return;

            try
            {
                string command = CommandProp(message)?.GetValue(message) as string;
                string jsonData = JsonDataProp(message)?.GetValue(message) as string;

                if (string.Equals(command, "SetActiveOverlaySetting", StringComparison.OrdinalIgnoreCase))
                {
                    if (UnhandledField(XSOverlayHelper.Workspace)?.GetValue(XSOverlayHelper.Workspace) is HashSet<string> unhandled)
                        lock (unhandled) { unhandled.Add(command); }

                    (LayoutSurface state, ulong handle) = GetSelectedWindowSurface();
                    if (state != null)
                    {
                        SmoothData data = GetSmoothData(state);
                        JsonNode jsonObj = JsonNode.Parse(jsonData ?? "{}");
                        string internalName = jsonObj?["internalName"]?.ToString();
                        string val = jsonObj?["value"]?.ToString();

                        if (!string.IsNullOrEmpty(internalName) && val != null)
                        {
                            switch (internalName)
                            {
                                case "Smooth":
                                    data.IsSmooth = bool.Parse(val);
                                    break;
                                case "LockRoll":
                                    data.LockRoll = bool.Parse(val);
                                    break;
                                case "LockHover":
                                    data.LockHover = bool.Parse(val);
                                    break;
                                case "DistThreshold":
                                    data.DistThreshold = int.Parse(val);
                                    break;
                                case "AngleThreshold":
                                    data.AngleThreshold = int.Parse(val);
                                    break;
                                case "StopThreshold":
                                    data.StopThreshold = int.Parse(val);
                                    break;
                                case "SmoothSpeed":
                                    data.SmoothSpeed = float.Parse(val);
                                    break;
                            }
                            SyncSmoothDataToSurface(state, data);
                        }
                    }
                }
                else if (string.Equals(command, "RequestActiveOverlayInformation", StringComparison.OrdinalIgnoreCase))
                {
                    if (UnhandledField(XSOverlayHelper.Workspace)?.GetValue(XSOverlayHelper.Workspace) is HashSet<string> unhandled)
                        lock (unhandled) { unhandled.Add(command); }

                    (LayoutSurface state, ulong handle) = GetSelectedWindowSurface();
                    if (state != null)
                    {
                        SmoothData data = GetSmoothData(state);
                        int trackingSpace = state.Get<int>("attachedIndex", 0);
                        AttachedInformation info = new()
                        {
                            isSmooth = data.IsSmooth,
                            lockRoll = data.LockRoll,
                            lockHover = data.LockHover,
                            distThreshold = data.DistThreshold,
                            angleThreshold = data.AngleThreshold,
                            stopThreshold = data.StopThreshold,
                            smoothSpeed = data.SmoothSpeed,
                            trackingSpace = trackingSpace
                        };

                        MethodInfo replyMethod = AccessTools.Method(message.GetType().DeclaringType ?? XSOverlayHelper.Workspace.GetType(), "Reply", [typeof(string), typeof(string), typeof(object), typeof(string), typeof(string)]);
                        replyMethod?.Invoke(message, ["systemui_windowsettings", "UpdateActiveOverlayInformation", info, null, null]);
                        replyMethod?.Invoke(message, ["systemui_windowsettings", "UpdateAttachedInformation", info, null, null]);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error handling HostCommands dispatch.");
            }
        }

        [HarmonyPatch("XSOverlay.App.OverlayWorkspace", "DropWindow")]
        [HarmonyPrefix]
        public static void OnDropWindowPrefix(object __instance, TrackedRole hand)
        {
            if (!IsEnabled())
                return;

            try
            {
                if (HeldWindowsField?.GetValue(__instance) is IDictionary heldDict && heldDict.Contains(hand))
                {
                    object heldObj = heldDict[hand];
                    if (heldObj != null)
                    {
                        object win = WindowProp(heldObj)?.GetValue(heldObj);
                        if (win != null)
                        {
                            LayoutSurface surface = StateProp(win)?.GetValue(win) as LayoutSurface;
                            if (surface != null)
                            {
                                SmoothData data = GetSmoothData(surface);
                                data.WasHeld = true;
                                data.IsMoving = false;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error handling DropWindow prefix.");
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Overlays.Tracking.WindowSpace), nameof(XSOverlay.Overlays.Tracking.WindowSpace.OnDevice))]
        [HarmonyPrefix]
        public static bool ApplySmoothOverlayTransformOnDevice(SurfacePlacement placement, Matrix4x4 offset, TrackedPose parent, ref SurfacePlacement __result)
        {
            if (!IsEnabled() || !parent.Valid) return true;

            Matrix4x4 targetWorld = offset * parent.Transform;
            if (!float.IsFinite(targetWorld.M41) || !float.IsFinite(targetWorld.M42) || !float.IsFinite(targetWorld.M43))
                return true;

            (LayoutSurface surface, ulong matchedHandle) = FindSurfaceAndHandleForOffset(offset);
            if (surface == null)
                return true;

            SmoothData data = GetSmoothData(surface);

            bool isHeld = matchedHandle != 0UL && IsContentHeld(matchedHandle);
            if (isHeld)
            {
                data.SmoothedMatrix = targetWorld;
                data.WasSmooth = true;
                data.WasHeld = true;
                data.IsMoving = false;
                __result = placement with
                {
                    Transform = targetWorld,
                    Parent = new TrackedPose?(parent)
                };
                return false;
            }

            if (data.LockRoll)
            {
                Vector3 forward = new(targetWorld.M31, targetWorld.M32, targetWorld.M33);
                if (forward.LengthSquared() > 0.0001f)
                {
                    forward = Vector3.Normalize(forward);
                    Vector3 up = Vector3.UnitY;
                    Vector3 right = Vector3.Normalize(Vector3.Cross(up, forward));
                    up = Vector3.Cross(forward, right);

                    Matrix4x4 unrolledRot = new(
                        right.X, right.Y, right.Z, 0f,
                        up.X, up.Y, up.Z, 0f,
                        forward.X, forward.Y, forward.Z, 0f,
                        0f, 0f, 0f, 1f
                    )
                    {
                        Translation = targetWorld.Translation
                    };
                    targetWorld = unrolledRot;
                }
            }

            if (data.WasHeld)
            {
                data.SmoothedMatrix = targetWorld;
                data.IsMoving = false;
                data.WasHeld = false;
            }

            if (!data.WasSmooth)
            {
                data.SmoothedMatrix = targetWorld;
                data.WasSmooth = true;
            }

            Matrix4x4 currentWorld = data.SmoothedMatrix;
            bool isHovered = matchedHandle != 0UL && CurrentlyHoveredHandles.Contains(matchedHandle);

            if (data.IsSmooth)
            {
                if (data.LockHover && isHovered)
                    data.IsMoving = false;
                else
                {
                    float dist = Vector3.Distance(currentWorld.Translation, targetWorld.Translation);

                    Quaternion qCurrent = Quaternion.CreateFromRotationMatrix(currentWorld);
                    Quaternion qTarget = Quaternion.CreateFromRotationMatrix(targetWorld);
                    float angle = QuaternionAngle(qCurrent, qTarget);

                    if (dist > (0.01f * data.DistThreshold) || angle > (1.0f * data.AngleThreshold))
                        data.IsMoving = true;
                    else if (dist < (0.01f * data.StopThreshold) && angle < (1.0f * data.StopThreshold))
                        data.IsMoving = false;
                }

                if (data.IsMoving)
                {
                    float delta = 0.016f;
                    float smoothT = Math.Clamp(delta * data.SmoothSpeed * 0.02f, 0.001f, 1f);
                    data.SmoothedMatrix = WindowSpace.Recenter(currentWorld, targetWorld, targetWorld, smoothT, settled: out _);
                }
                else
                    data.SmoothedMatrix = currentWorld;
            }
            else
            {
                data.SmoothedMatrix = targetWorld;
                data.IsMoving = false;
            }

            __result = placement with
            {
                Transform = data.SmoothedMatrix,
                Parent = ((data.LockHover && isHovered) || !data.IsMoving) ? null : new TrackedPose?(parent)
            };
            return false;
        }

        private static bool IsEnabled()
        {
            return XConfig.OverlayAttachSmooth.Value;
        }
    }
}
