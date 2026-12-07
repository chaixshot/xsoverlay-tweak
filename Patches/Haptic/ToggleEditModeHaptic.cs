using HarmonyLib;
using System;
using System.Threading;
using System.Threading.Tasks;
using XSOverlay.XR;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils.EventBridge;

namespace xsoverlay_tweak.Patches.Haptic
{
    [HarmonyPatch]
    internal class ToggleEditModeHaptic
    {
        private static bool isPrepared = false;

        private static CancellationTokenSource hapticCts;

        [HarmonyPrepare]
        public static void Prepare()
        {
            if (isPrepared)
                return;
            isPrepared = true;

            XSOverlayHelper.OnToggleLayoutMode += (enabled) =>
            {
                if (!IsEnabled())
                    return;

                if (enabled)
                    PlayShowHapticAsync();
                else
                    PlayHideHapticAsync();
            };
        }

        private static async void PlayShowHapticAsync()
        {
            hapticCts?.Cancel();
            hapticCts = new CancellationTokenSource();
            CancellationToken token = hapticCts.Token;

            try
            {
                float strength = 0.01f;
                while (strength < 0.4f)
                {
                    if (token.IsCancellationRequested)
                        return;

                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.LeftHand, 5000, strength);
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.RightHand, 5000, strength);

                    await Task.Delay(10, token);
                    strength += 0.035f;
                }

                if (!token.IsCancellationRequested)
                {
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.LeftHand, 5000, 1.0f);
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.RightHand, 5000, 1.0f);
                }
            }
            catch (OperationCanceledException) { }
        }

        private static async void PlayHideHapticAsync()
        {
            hapticCts?.Cancel();
            hapticCts = new CancellationTokenSource();
            CancellationToken token = hapticCts.Token;

            try
            {
                float[] strengths = [1.0f, 0.5f, 0.3f, 0.1f];
                foreach (float strength in strengths)
                {
                    if (token.IsCancellationRequested)
                        return;

                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.LeftHand, 5000, strength);
                    HapticFeedback.Pulse(XSOverlayHelper.Runtime, TrackedRole.RightHand, 5000, strength);

                    await Task.Delay(100, token);
                }
            }
            catch (OperationCanceledException) { }
        }

        private static bool IsEnabled()
        {
            return XConfig.ToggleEditModeHaptic.Value;
        }
    }
}
