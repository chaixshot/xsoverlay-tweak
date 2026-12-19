using System;
using System.Threading;
using System.Threading.Tasks;
using XSOverlay.Browser;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    internal static class JsExecutor
    {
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
