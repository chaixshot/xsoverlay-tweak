using HarmonyLib;
using System;
using System.Runtime.InteropServices;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Mouse
{
    [HarmonyPatch]
    internal class MouseButtonSwap
    {
        private static bool isMouseSwapChecked = false;
        private static bool isMouseSwapped = false;

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        private const int SM_SWAPBUTTON = 23;

        public static bool IsMouseSwapped()
        {
            try
            {
                return GetSystemMetrics(SM_SWAPBUTTON) != 0;
            }
            catch
            {
                return false;
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Platform.Windows.WindowsInput), nameof(XSOverlay.Platform.Windows.WindowsInput.DesktopMouse))]
        [HarmonyPrefix]
        public static void SwapDesktopMouseButtons(ref object button)
        {
            if (!IsEnabled())
                return;

            if (button is Enum btn)
            {
                string name = btn.ToString();
                if (name == "Left")
                    button = Enum.Parse(btn.GetType(), "Right");
                else if (name == "Right")
                    button = Enum.Parse(btn.GetType(), "Left");
            }
        }

        [HarmonyPatch(typeof(XSOverlay.Platform.Windows.WindowsInput), nameof(XSOverlay.Platform.Windows.WindowsInput.Mouse))]
        [HarmonyPrefix]
        public static void SwapWindowsInputMouseButtons(ref object button)
        {
            if (!IsEnabled())
                return;

            if (button is Enum btn)
            {
                string name = btn.ToString();
                if (name == "Left")
                    button = Enum.Parse(btn.GetType(), "Right");
                else if (name == "Right")
                    button = Enum.Parse(btn.GetType(), "Left");
            }
        }

        private static bool IsEnabled()
        {
            if (!isMouseSwapChecked)
            {
                isMouseSwapped = IsMouseSwapped();
                isMouseSwapChecked = true;
            }

            return XConfig.MouseButtonSwap.Value && isMouseSwapped;
        }
    }
}
