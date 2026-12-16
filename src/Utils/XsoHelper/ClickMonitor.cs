using HarmonyLib;
using System;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using XSOverlay.Overlays.Content;
using XSOverlay.Overlays.Content.Desktop;
using XSOverlay.Overlays.Interaction;
using xsoverlay_tweak.Patches.Cursor;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    [HarmonyPatch]
    internal class ClickMonitor
    {
        private class ClickState
        {
            public float lastClickTime = 0f;
            public Vector2 lastClickCoordinate = Vector2.Zero;
            public PointerFeedback lastFeedback = PointerFeedback.None;
        }

        [DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SM_CXDOUBLECLK = 36;
        private const int SM_CYDOUBLECLK = 37;

        public static int WinDoubleClickTime = 500;
        private static Vector2 doubleClickBoxSize = new(4f, 4f);

        private static readonly FieldInfo PressedDesktopPointField = AccessTools.Field(typeof(ControllerPointer), "pressedDesktopPoint");
        private static readonly FieldInfo CapturedButtonField = AccessTools.Field(typeof(ControllerPointer), "capturedButton");

        private static readonly ConditionalWeakTable<ControllerPointer, ClickState> InstanceState = [];

        public delegate void DoubleClickDelegate(
            ControllerPointer instance,
            Vector2 desktopCoordinate,
            int button,
            bool isDoubleClickWin,
            bool isDoubleClickXSO
        );

        public static event DoubleClickDelegate OnClick;

        static ClickMonitor()
        {
            uint time = GetDoubleClickTime();
            WinDoubleClickTime = time > 0 ? (int)time : 500;

            int width = GetSystemMetrics(SM_CXDOUBLECLK);
            int height = GetSystemMetrics(SM_CYDOUBLECLK);
            doubleClickBoxSize = new Vector2(width > 0 ? width : 4f, height > 0 ? height : 4f);
        }

        [HarmonyPatch(typeof(ControllerPointer), "Deliver")]
        [HarmonyPrefix]
        public static void CheckDoubleClick(ControllerPointer __instance, string phase)
        {
            if (phase != "down" || __instance == null)
                return;

            IOverlayContent captured = __instance.InteractionTarget;
            if (captured is not DesktopOverlay)
                return;

            ClickState clickState = InstanceState.GetOrCreateValue(__instance);

            float currentTime = (float)Environment.TickCount64 / 1000f;
            float delay = currentTime - clickState.lastClickTime;

            Vector2 currentCoord = Vector2.Zero;
            object pt = PressedDesktopPointField?.GetValue(__instance);
            if (pt != null)
            {
                var item1Field = pt.GetType().GetField("Item1");
                var item2Field = pt.GetType().GetField("Item2");
                if (item1Field != null && item2Field != null)
                {
                    int px = (int)item1Field.GetValue(pt);
                    int py = (int)item2Field.GetValue(pt);
                    currentCoord = new Vector2(px, py);
                }
            }

            bool isDoubleClickWin = IsWindowsDoubleClick(delay, currentCoord, clickState);
            bool isDoubleClickXSO = false;

            if (!isDoubleClickWin)
                isDoubleClickXSO = IsXsoDoubleClick(delay);

            if (isDoubleClickWin || isDoubleClickXSO)
                clickState.lastClickTime = 0f;
            else
            {
                clickState.lastClickTime = currentTime;
                clickState.lastClickCoordinate = currentCoord;
            }

            int button = 0;
            if (CapturedButtonField?.GetValue(__instance) is int btn)
                button = btn;

            OnClick?.Invoke(__instance, currentCoord, button, isDoubleClickWin, isDoubleClickXSO);
        }

        private static bool IsWindowsDoubleClick(float delay, Vector2 currentCoord, ClickState clickState)
        {
            float mult = DoubleClickConfirm.IsEnabled() ? 5f : 1f;
            bool isWinWithinTime = delay <= (WinDoubleClickTime / 1000f);
            bool isWinWithinBox = Math.Abs(currentCoord.X - clickState.lastClickCoordinate.X) <= doubleClickBoxSize.X * mult &&
                                  Math.Abs(currentCoord.Y - clickState.lastClickCoordinate.Y) <= doubleClickBoxSize.Y * mult;

            return isWinWithinTime && isWinWithinBox;
        }

        private static bool IsXsoDoubleClick(float delay)
        {
            float doubleClickDelay = XSOverlayHelper.Settings?.DoubleClickDelay ?? 0.3f;

            return delay <= doubleClickDelay;
        }
    }
}
