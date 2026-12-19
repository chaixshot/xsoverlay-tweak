using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using xsoverlay_plugin_loader;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Cursor
{
    [HarmonyPatch]
    internal class PullTriggerClickThreshold
    {
        private static readonly FieldInfo ThresholdField = AccessTools.Field(typeof(XConfig), nameof(XConfig.PullTriggerClickThreshold));

        [HarmonyPatch(typeof(XSOverlay.Overlays.Interaction.ControllerPointer), "Update")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> ChangeTriggerThreshold(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = [.. instructions];

            bool patched = false;
            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ldc_R4 && codes[i].operand is float f && Math.Abs(f - 0.3f) < 0.001f)
                {
                    codes[i] = new CodeInstruction(OpCodes.Ldsfld, ThresholdField);
                    codes.Insert(i + 1, new CodeInstruction(OpCodes.Callvirt, AccessTools.PropertyGetter(ThresholdField.FieldType, "Value")));
                    patched = true;
                }
            }

            if (!patched)
                Logger.Error("Failed to find 0.3f threshold instruction in ControllerPointer.Update");

            return codes;
        }
    }
}
