using HarmonyLib;
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using xsoverlay_plugin_loader;

namespace xsoverlay_tweak.Utils.XsoHelper
{
    [HarmonyPatch]
    internal class JsModuleGlobalizer
    {
        private static bool isInitialized;

        [HarmonyPrepare]
        public static void Prepare() // Execute before XSOverlay started to make sure other patch able to get global var.
        {
            if (isInitialized)
                return;
            isInitialized = true;

            PatchCoreJavaScriptFiles();
        }

        public static void PatchCoreJavaScriptFiles()
        {
            try
            {
                string baseDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "SharedAssets", "Plugins", "Applications", "UserInterface"));
                if (!Directory.Exists(baseDir))
                    baseDir = @"D:\Steam\steamapps\common\XSOverlay_Beta\SharedAssets\Plugins\Applications\UserInterface";

                if (!Directory.Exists(baseDir))
                {
                    Logger.Warning($"UserInterface directory not found: {baseDir}");
                    return;
                }

                string defaultDir = Path.Combine(baseDir, "Default");
                string targetDir = Directory.Exists(defaultDir) ? defaultDir : baseDir;

                string[] jsFiles = Directory.GetFiles(targetDir, "*.js", SearchOption.AllDirectories);
                int count = 0;

                foreach (string filePath in jsFiles)
                {
                    if (GlobalizeAllJsElements(filePath))
                        count++;
                }

                Logger.Info($"Globalized JS modules across {count} files in '{targetDir}'.");
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed patching core JavaScript files");
            }
        }

        private static bool GlobalizeAllJsElements(string fullPath)
        {
            if (!File.Exists(fullPath))
                return false;

            string content = File.ReadAllText(fullPath);

            // Idempotency check: Don't process if our footer is already there
            if (content.Contains("// MOD_GLOBALIZATION_FOOTER"))
                return false;

            // Pattern accounts for optional indentation and export keywords
            string pattern = @"^(?:function|(?:const|let|var)|import\s+\*\s+as)\s+([a-zA-Z0-9_]+)\b";

            MatchCollection matches = Regex.Matches(content, pattern, RegexOptions.Multiline);

            if (matches.Count > 0)
            {
                StringBuilder footer = new();
                footer.AppendLine("\n\n// MOD_GLOBALIZATION_FOOTER");

                for (int i = 0; i < matches.Count; i++)
                {
                    string elementName = matches[i].Groups[1].Value;

                    footer.AppendLine($@"
try {{
    Object.defineProperty(window, '{elementName}', {{
        get: () => {elementName},
        set: (v) => {{ try {{ {elementName} = v; }} catch(e) {{}} }},
        configurable: true,
        enumerable: true
    }});
}} catch(e) {{ window.{elementName} = {elementName}; }}");
                }

                File.WriteAllText(fullPath, content + footer.ToString());
                return true;
            }

            return false;
        }
    }
}
