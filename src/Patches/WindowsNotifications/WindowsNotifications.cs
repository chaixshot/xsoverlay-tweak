using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Versioning;
using XSOverlay.Browser;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.XsoHelper;
using WindowUtils = xsoverlay_tweak.Patches.FocusedWindow.Utils;

namespace xsoverlay_tweak.Patches.WindowsNotifications
{
    [HarmonyPatch]
    [SupportedOSPlatform("windows")]
    internal class WindowsNotifications
    {
        private static bool isPrepared;
        private static WinRtNotificationListener listener;
        private static readonly char[] WordSeparators = [' ', '\t', '\n', '\r'];

        private static readonly FieldInfo testMessagesField = AccessTools.Field(typeof(XSOverlay.Notifications.NotificationService), "testMessages");

        internal sealed record NotificationAppOption(string AppName, string AppId);

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            listener = new WinRtNotificationListener();
            listener.NotificationReceived += OnNotificationReceived;

            XConfig.WinNotifications.SettingChanged += (_, _) => UpdateListenerState();

            BrowserRefreshMonitor.PageLoaded += (name, overlay, session) =>
            {
                if (string.Equals(name, "Notification", StringComparison.OrdinalIgnoreCase))
                    SetupNotificationContentImage(session);
            };

            CustomAPI.OnCommandReceived += (instance, message, command, _) =>
            {
                if (string.Equals(command, "tweak_requestnotificationapps", StringComparison.OrdinalIgnoreCase))
                {
                    string sender = CustomAPI.SenderProp(message)?.GetValue(message) as string;
                    if (!string.IsNullOrEmpty(sender))
                    {
                        CustomAPI.ReplyMethod(instance)?.Invoke(
                            instance,
                            [sender, "Tweak_NotificationApps", GetAvailableApps(), null, null]);
                    }
                }
            };

            UpdateListenerState();
        }

        public static void SendTestNotification()
        {
            string title = "Icon Extraction Test";
            string content = "Testing XSOverlay NotificationService.Prepare!";

            if (testMessagesField?.GetValue(null) is ValueTuple<string, string>[] messages && messages.Length > 0)
            {
                int index = Random.Shared.Next(messages.Length);
                (title, content) = messages[index];
            }

            var toast = new WinRtNotificationListener.ToastNotificationData(
                Id: 0,
                AppId: Environment.ProcessPath ?? "XSOverlay",
                AppName: "XSOverlay Tweak",
                Title: title,
                Content: content
            );

            OnNotificationReceived(toast);
        }

        private static void UpdateListenerState()
        {
            if (listener == null)
                return;

            if (XConfig.WinNotifications.Value)
                listener.Start();
            else
                listener.Stop();
        }

        private static void SetupNotificationContentImage(IBrowserSession session)
        {
            if (session == null)
                return;

            string js = @"
            (function() {
                if (window.__tweakNotificationImgInstalled) return;
                window.__tweakNotificationImgInstalled = true;

                let isUpdating = false;

                const observer = new MutationObserver(() => {
                    if (isUpdating) return;

                    const body = document.getElementById('notification-popup-body');
                    const bodyText = document.getElementById('notification-popup-bodytext');
                    const title = document.getElementById('notification-popup-title');

                    if (title) {
                        title.style.flex = '1';
                        title.style.minWidth = '0';
                        title.style.width = 'auto';
                        title.style.right = '0';
                        title.style.overflow = 'hidden';
                        title.style.textOverflow = 'ellipsis';
                        title.style.wordBreak = 'break-word';
                        title.style.overflowWrap = 'break-word';
                    }

                    if (bodyText) {
                        bodyText.style.flex = '1';
                        bodyText.style.minWidth = '0';
                        bodyText.style.overflow = 'hidden';
                        bodyText.style.textOverflow = 'ellipsis';
                        bodyText.style.wordBreak = 'break-word';
                        bodyText.style.overflowWrap = 'break-word';
                        bodyText.style.display = '-webkit-box';
                        bodyText.style.webkitBoxOrient = 'vertical';
                        bodyText.style.webkitLineClamp = '6';
                    }

                    if (!body || !bodyText) return;

                    let html = bodyText.innerHTML;
                    const match = html.match(/\[TWEAK_IMG:([^\]]+)\]/i);
                    let thumbImg = body.querySelector('.tweak-content-thumb');

                    if (match) {
                        const b64 = match[1].trim();
                        const cleanHtml = html.replace(/\[TWEAK_IMG:[^\]]+\]/gi, '').trim();

                        isUpdating = true;
                        try {
                            body.dataset.hasTweakImg = 'true';
                            if (bodyText.innerHTML !== cleanHtml) {
                                bodyText.innerHTML = cleanHtml;
                            }

                            if (!thumbImg) {
                                thumbImg = document.createElement('img');
                                thumbImg.className = 'tweak-content-thumb';
                                thumbImg.style.width = '80px';
                                thumbImg.style.height = '80px';
                                thumbImg.style.objectFit = 'contain';
                                thumbImg.style.flexShrink = '0';
                                body.insertBefore(thumbImg, bodyText);
                            }
                            thumbImg.src = 'data:image/png;base64,' + b64;
                            thumbImg.style.display = 'block';

                            if (body.style.display !== 'flex') {
                                body.style.display = 'flex';
                                body.style.alignItems = 'center';
                                body.style.gap = '12px';
                            }
                        } finally {
                            isUpdating = false;
                        }
                    } else if (body.dataset.hasTweakImg !== 'true') {
                        if (thumbImg && thumbImg.style.display !== 'none') {
                            isUpdating = true;
                            try {
                                thumbImg.style.display = 'none';
                                body.style.display = '';
                                body.style.alignItems = '';
                                body.style.gap = '';
                            } finally {
                                isUpdating = false;
                            }
                        }
                    }
                });

                const container = document.getElementById('notification-popup-container');
                if (container) {
                    const containerObserver = new MutationObserver(() => {
                        const body = document.getElementById('notification-popup-body');
                        if (container.style.scale === '0' || container.style.opacity === '0') {
                            if (body) delete body.dataset.hasTweakImg;
                        }
                    });
                    containerObserver.observe(container, { attributes: true, attributeFilter: ['style', 'class'] });
                }

                observer.observe(document.body, { childList: true, subtree: true, characterData: true });
            })();";

            JsExecutor.Execute(session, js, delayMs: 0, logTag: "WindowsNotifications");
        }

        private static void OnNotificationReceived(WinRtNotificationListener.ToastNotificationData toast)
        {
            if (!XConfig.WinNotifications.Value)
                return;

            if (string.IsNullOrWhiteSpace(toast.Title) && string.IsNullOrWhiteSpace(toast.Content))
                return;

            if (ShouldFilterApp(toast.AppId, toast.AppName))
            {
                Logger.Info($"[WinNotifications] Filtered notification from '{toast.AppName}' ({toast.AppId}).");
                return;
            }

            float timeout = XConfig.WinNotificationDefaultTimeout.Value;
            if (XConfig.WinNotificationDynamicTimeout.Value)
            {
                int wordCount = CountWords(toast.Title) + CountWords(toast.Content);
                float readingSpeed = XConfig.WinNotificationReadingSpeed.Value;
                if (wordCount > 0 && readingSpeed > 0f)
                {
                    float minTimeout = Math.Min(XConfig.WinNotificationMinTimeout.Value, XConfig.WinNotificationMaxTimeout.Value);
                    float maxTimeout = Math.Max(XConfig.WinNotificationMinTimeout.Value, XConfig.WinNotificationMaxTimeout.Value);
                    float calculated = (wordCount / readingSpeed) * 60f;
                    timeout = Math.Clamp(calculated, minTimeout, maxTimeout);
                }
            }

            string icon = "default";
            string iconSource = "default";
            bool useBase64Icon = false;
            string appImage = NotificationContentImageExtractor.TryGetToastImagesBase64(toast.Id, toast.AppId, toast.AppName);
            if (!string.IsNullOrEmpty(appImage))
            {
                icon = appImage;
                useBase64Icon = true;
                iconSource = "app";
            }

            string content = toast.Content;
            string contentImage = NotificationContentImageExtractor.TryGetContentImageBase64(toast.Id, toast.AppId);
            if (!string.IsNullOrEmpty(contentImage))
                content += $"[TWEAK_IMG:{contentImage}]";

            float? height = !string.IsNullOrEmpty(contentImage) ? 175f : null;

            NotificationHelper.Send(
                toast.Title,
                content,
                timeout: timeout,
                icon: icon,
                audioPath: "default",
                volume: 0.7f,
                sourceApp: toast.AppName,
                height: height,
                useBase64Icon: useBase64Icon);

            Logger.Info($"[WinNotifications] Forwarded '{toast.AppName}' ({timeout:F1}s, icon={iconSource}, contentImg={(!string.IsNullOrEmpty(contentImage))})");
        }

        private static bool ShouldFilterApp(string appId, string appName)
        {
            List<XConfig.NotificationAppItem> appList = XConfig.WinNotificationAppList.Value;
            bool isWhitelist = XConfig.WinNotificationFilterMode.Value == 1;

            if (appList == null || appList.Count == 0)
                return isWhitelist;

            bool inList = false;
            string normId = NormalizeAppIdentifier(appId);
            string normName = NormalizeAppIdentifier(appName);

            foreach (XConfig.NotificationAppItem item in appList)
            {
                if (item == null)
                    continue;

                string entryName = NormalizeAppIdentifier(item.AppName);
                string entryId = NormalizeAppIdentifier(item.AppId);

                if ((!string.IsNullOrEmpty(entryName) &&
                     (string.Equals(entryName, normName, StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(entryName, normId, StringComparison.OrdinalIgnoreCase))) ||
                    (!string.IsNullOrEmpty(entryId) &&
                     (string.Equals(entryId, normId, StringComparison.OrdinalIgnoreCase) ||
                      string.Equals(entryId, normName, StringComparison.OrdinalIgnoreCase))))
                {
                    inList = true;
                    break;
                }
            }

            return isWhitelist ? !inList : inList;
        }

        private static string NormalizeAppIdentifier(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            string trimmed = value.Trim();
            return trimmed.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? trimmed[..^4]
                : trimmed;
        }

        private static int CountWords(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return 0;

            int asianCharCount = 0;
            int nonWhitespaceChars = 0;

            foreach (char c in text)
            {
                if (!char.IsWhiteSpace(c))
                {
                    nonWhitespaceChars++;
                    // Check for non-space separated scripts (CJK, Thai, Lao, Khmer, etc.)
                    if ((c >= '\u4E00' && c <= '\u9FFF') || // CJK Unified Ideographs
                        (c >= '\u3040' && c <= '\u309F') || // Hiragana
                        (c >= '\u30A0' && c <= '\u30FF') || // Katakana
                        (c >= '\uAC00' && c <= '\uD7AF') || // Hangul Syllables
                        (c >= '\u0E00' && c <= '\u0E7F') || // Thai
                        (c >= '\u0E80' && c <= '\u0EFF') || // Lao
                        (c >= '\u1780' && c <= '\u17FF'))   // Khmer
                    {
                        asianCharCount++;
                    }
                }
            }

            string[] whitespaceWords = text.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);

            if (asianCharCount > 0)
            {
                // Asian non-space separated scripts (Thai, CJK, etc.) -> estimate words by characters / 3 plus whitespace words
                return (asianCharCount / 3) + whitespaceWords.Length;
            }

            // For space-separated languages (English, European, Cyrillic, Arabic, Hebrew, Hindi, etc.)
            // and long continuous strings without spaces (URLs, tokens, etc.), estimate by character count (~5 chars per word)
            int estWordsByChars = (nonWhitespaceChars + 4) / 5;
            return Math.Max(whitespaceWords.Length, estWordsByChars);
        }

        private static List<NotificationAppOption> GetAvailableApps()
        {
            List<NotificationAppOption> options = [];
            HashSet<string> seenKeys = [with(StringComparer.OrdinalIgnoreCase)];

            if (listener != null)
            {
                foreach (WinRtNotificationListener.AppInfoEntry app in listener.GetDiscoveredApps())
                {
                    string key = NormalizeAppIdentifier(app.AppName);
                    string idKey = NormalizeAppIdentifier(app.AppId);
                    if (!string.IsNullOrEmpty(key) && seenKeys.Add(key))
                    {
                        if (!string.IsNullOrEmpty(idKey))
                            seenKeys.Add(idKey);
                        options.Add(new NotificationAppOption(app.AppName, app.AppId));
                    }
                }
            }

            foreach (WindowUtils.WindowProcessItem proc in WindowUtils.GetWindowProcesses())
            {
                string key = NormalizeAppIdentifier(proc.ProcessName);
                if (!string.IsNullOrEmpty(key) && seenKeys.Add(key))
                    options.Add(new NotificationAppOption(proc.ProcessName, proc.Title));
            }

            return options;
        }
    }
}
