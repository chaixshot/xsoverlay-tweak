using HarmonyLib;
using System.Collections.Generic;
using System.Text.Json.Nodes;
using xsoverlay_tweak.Config;

namespace xsoverlay_tweak.Patches.Wrist
{
    [HarmonyPatch]
    internal class HideInvalidBattery
    {
        public static List<JsonObject> Devices = [];

        [HarmonyPatch("XSOverlay.App.HostCommands", "Reply")]
        [HarmonyPrefix]
        public static void DeviceManager(string command, ref object body)
        {
            if (!IsEnabled())
                return;

            Devices.Clear();
            if (command != "UpdateDeviceInformation")
                return;

            if (IsHideEnable())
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
                        float battery = 1f;
                        if (obj.TryGetPropertyValue("Battery", out var batNode) || obj.TryGetPropertyValue("battery", out batNode))
                        {
                            if (batNode != null)
                                float.TryParse(batNode.ToString(), out battery);
                        }

                        bool isSupported = true;
                        if (obj.TryGetPropertyValue("IsSupported", out var supNode) || obj.TryGetPropertyValue("isSupported", out supNode))
                        {
                            if (supNode != null)
                                bool.TryParse(supNode.ToString(), out isSupported);
                        }

                        if (battery <= 0f || !isSupported)
                            toRemove.Add(node);
                        else
                            Devices.Add(obj);
                    }
                }

                foreach (var node in toRemove)
                    jsonArray.Remove(node);
            }
        }

        public static bool IsEnabled()
        {
            return XConfig.HideInvalidBattery.Value || IsHideEnable();
        }

        private static bool IsHideEnable()
        {
            return XConfig.HideBattery.Value;
        }
    }
}
