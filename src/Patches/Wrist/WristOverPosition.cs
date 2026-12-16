using HarmonyLib;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using XSOverlay.Settings;
using xsoverlay_tweak.Config;
using xsoverlay_tweak.Utils;

namespace xsoverlay_tweak.Patches.Wrist
{
    [HarmonyPatch(typeof(XSOverlay.Settings.SettingsStore))]
    internal class WristOverPosition
    {
        private const float ExpandedWristDistance = 0.23f;
        private const float DefaultWristPoseDistance = 0.075f;
        private const float DefaultApplyDistance = 0.1f;

        private static readonly MethodInfo SelectWristPoseDistanceMethod = AccessTools.Method(typeof(WristOverPosition), nameof(SelectWristPoseDistance));

        private static readonly MethodInfo SelectApplyDistanceMethod = AccessTools.Method(typeof(WristOverPosition), nameof(SelectApplyDistance));

        [HarmonyPatch("StoreWristPose")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Increase_StoreWristPose_Dist(IEnumerable<CodeInstruction> instructions)
        {
            return InjectDynamicFloat(instructions, DefaultWristPoseDistance, SelectWristPoseDistanceMethod, "SettingsStore.StoreWristPose");
        }

        [HarmonyPatch("SetWristAnchor")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Increase_SetWristAnchor_Dist(IEnumerable<CodeInstruction> instructions)
        {
            return InjectDynamicFloat(instructions, DefaultWristPoseDistance, SelectWristPoseDistanceMethod, "SettingsStore.SetWristAnchor");
        }

        [HarmonyPatch("Apply")]
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Increase_ApplyWristOffset_Dist(IEnumerable<CodeInstruction> instructions)
        {
            return InjectDynamicFloat(instructions, DefaultApplyDistance, SelectApplyDistanceMethod, "SettingsStore.Apply");
        }

        private static float SelectWristPoseDistance()
        {
            return IsEnabled() ? ExpandedWristDistance : DefaultWristPoseDistance;
        }

        private static float SelectApplyDistance()
        {
            return IsEnabled() ? ExpandedWristDistance : DefaultApplyDistance;
        }

        private static IEnumerable<CodeInstruction> InjectDynamicFloat(IEnumerable<CodeInstruction> instructions, float targetValue, MethodInfo selectorMethod, string targetName)
        {
            bool patched = false;
            List<CodeInstruction> codes = [.. instructions];

            for (int i = 0; i < codes.Count; i++)
            {
                if (codes[i].opcode == OpCodes.Ldc_R4 &&
                    codes[i].operand is float value &&
                    value == targetValue)
                {
                    patched = true;
                    // Preserve any jump labels or exception blocks attached to the original ldc.r4 instruction.
                    CodeInstruction replacement = new(OpCodes.Call, selectorMethod);
                    replacement.labels.AddRange(codes[i].labels);
                    replacement.blocks.AddRange(codes[i].blocks);
                    codes[i] = replacement;
                }
            }

            if (!patched)
                Logger.Error($"Patch failed: Could not find {targetValue}f in {targetName}. The mod may be outdated.");

            return codes;
        }

        private static bool IsEnabled()
        {
            return XConfig.WristOverPosition.Value;
        }
    }
}