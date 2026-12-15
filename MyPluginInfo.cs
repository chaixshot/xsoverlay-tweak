using System.Reflection;

[assembly: AssemblyVersion(xsoverlay_tweak.MyPluginInfo.PLUGIN_VERSION)]
[assembly: AssemblyFileVersion(xsoverlay_tweak.MyPluginInfo.PLUGIN_VERSION)]
[assembly: AssemblyInformationalVersion(xsoverlay_tweak.MyPluginInfo.PLUGIN_VERSION)]
[assembly: AssemblyTitle(xsoverlay_tweak.MyPluginInfo.PLUGIN_NAME)]
[assembly: AssemblyProduct(xsoverlay_tweak.MyPluginInfo.PLUGIN_NAME)]

namespace xsoverlay_tweak
{
    internal class MyPluginInfo
    {
        public const string PLUGIN_GUID = "xsoverlay.tweak";
        public const string PLUGIN_NAME = "XSOverlay Tweak";
        public const string PLUGIN_VERSION = "1.4.4";
    }
}
