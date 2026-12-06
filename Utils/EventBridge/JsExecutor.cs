using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using XSOverlay.Browser;
using XSOverlay.Overlays.Content.Browser;

namespace xsoverlay_tweak.Utils.EventBridge
{
    internal static class JsExecutor
    {
        private static readonly ConditionalWeakTable<IBrowserSession, HashSet<string>> ExecutedKeysPerSession = [];
        private static readonly Lock ExecLock = new();

        /// <summary>
        /// Executes a JavaScript snippet on a browser session, optionally after a delay.
        /// </summary>
        public static void Execute(IBrowserSession session, string script, int delayMs = 0, string logTag = "JsExecutor")
        {
            if (session == null || string.IsNullOrWhiteSpace(script))
                return;

            if (delayMs <= 0)
                RunDirect(session, script, logTag);
            else
            {
                Task.Run(async () =>
                {
                    await Task.Delay(delayMs);
                    RunDirect(session, script, logTag);
                });
            }
        }

        /// <summary>
        /// Executes a JavaScript snippet on a BrowserOverlay's browser session, optionally after a delay.
        /// </summary>
        public static void Execute(BrowserOverlay overlay, string script, int delayMs = 0, string logTag = "JsExecutor")
        {
            if (overlay?.Browser != null)
                Execute(overlay.Browser, script, delayMs, logTag);
        }

        /// <summary>
        /// Executes a script on a browser session ONLY ONCE per session for a given key.
        /// </summary>
        public static bool ExecuteOnce(IBrowserSession session, string key, string script, int delayMs = 0, string logTag = "JsExecutor")
        {
            if (session == null || string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(script))
                return false;

            HashSet<string> keys = ExecutedKeysPerSession.GetOrCreateValue(session);
            lock (keys)
            {
                if (keys.Contains(key))
                    return false;
                keys.Add(key);
            }

            Execute(session, script, delayMs, logTag);
            return true;
        }

        /// <summary>
        /// Removes a key so that ExecuteOnce can run again for this session if needed.
        /// </summary>
        public static void ResetKey(IBrowserSession session, string key)
        {
            if (session == null || string.IsNullOrWhiteSpace(key))
                return;
            if (ExecutedKeysPerSession.TryGetValue(session, out HashSet<string> keys))
            {
                lock (keys)
                    keys.Remove(key);
            }
        }

        /// <summary>
        /// Clears all executed keys for a session (e.g. when the page reloads or navigates).
        /// </summary>
        public static void ClearSession(IBrowserSession session)
        {
            if (session == null)
                return;
            if (ExecutedKeysPerSession.TryGetValue(session, out HashSet<string> keys))
            {
                lock (keys)
                    keys.Clear();
            }
        }

        private static void RunDirect(IBrowserSession session, string script, string logTag)
        {
            if (session == null || string.IsNullOrWhiteSpace(script))
                return;

            try
            {
                lock (ExecLock)
                    session.Execute(script);
            }
            catch (Exception ex)
            {
                Logger.Error(ex, $"[{logTag}] Failed executing JS script.");
            }
        }
    }
}
