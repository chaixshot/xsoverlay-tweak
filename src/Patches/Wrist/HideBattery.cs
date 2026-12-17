using HarmonyLib;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Wrist
{
    [HarmonyPatch]
    internal class HideBattery
    {
        public static List<JsonObject> Devices = [];

        [HarmonyPatch("XSOverlay.App.HostCommands", "Reply")]
        [HarmonyPrefix]
        public static void DeviceManager(string command, ref object body)
        {
            if (!IsHideInvalidBatteryEnabled())
                return;

            Devices.Clear();
            if (command != "UpdateDeviceInformation")
                return;

            if (IsHideBatteryEnable())
            {
                body = new JsonArray();
                return;
            }

            if (body is JsonArray jsonArray)
            {
                List<JsonNode> toRemove = [];

                foreach (var node in jsonArray)
                {
                    if (node is JsonObject obj)
                    {
                        bool isInvalid = false;

                        float battery = 0f;
                        bool hasBatteryValue = false;
                        if (obj.TryGetPropertyValue("Battery", out var batNode) || obj.TryGetPropertyValue("battery", out batNode))
                        {
                            if (batNode != null && float.TryParse(batNode.ToString(), out float batVal))
                            {
                                battery = batVal;
                                hasBatteryValue = true;
                            }
                        }

                        if (!hasBatteryValue || battery <= 0f)
                            isInvalid = true;

                        if (isInvalid)
                            toRemove.Add(node);
                        else
                            Devices.Add(obj);
                    }
                }

                foreach (var node in toRemove)
                    jsonArray.Remove(node);
            }
        }

        public static bool IsHideInvalidBatteryEnabled()
        {
            return XConfig.HideInvalidBattery.Value || IsHideBatteryEnable();
        }

        private static bool IsHideBatteryEnable()
        {
            return XConfig.HideBattery.Value;
        }
    }
}
