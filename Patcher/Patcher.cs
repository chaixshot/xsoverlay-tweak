using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Loader;

namespace xsoverlay_patcher
{
    public class Program
    {
        private static Assembly? _origAsm;
        private static readonly HashSet<string> _resolving = new(StringComparer.OrdinalIgnoreCase);
        private static readonly object _logLock = new();

        private static void WriteLog(string logPath, string message, bool overwrite = false)
        {
            lock (_logLock)
            {
                string? dir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                if (overwrite)
                {
                    File.WriteAllText(logPath, message + "\n");
                }
                else
                {
                    File.AppendAllText(logPath, message + "\n");
                }
            }
        }

        public static int Main(string[] args)
        {
            string baseDir = AppContext.BaseDirectory;
            string modsDir = Path.Combine(baseDir, "mods");
            string logPath = Path.Combine(modsDir, "Output.log");

            try
            {
                WriteLog(logPath, "[XSOverlay Patcher] Started.", overwrite: true);

                string origAppPath = Path.Combine(baseDir, "XSOverlay.App.Original.dll");
                if (!File.Exists(origAppPath))
                {
                    WriteLog(logPath, $"[XSOverlay Patcher] ERROR: XSOverlay.App.Original.dll not found at {origAppPath}");
                    return 1;
                }

                string[] probeDirs =
                {
                    baseDir,
                    modsDir
                };

                AssemblyLoadContext.Default.Resolving += (context, assemblyName) =>
                    ResolveAssembly(context, assemblyName, probeDirs, logPath);

                _origAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(origAppPath);
                WriteLog(logPath, $"[XSOverlay Patcher] Loaded original app assembly: {_origAsm.FullName}");

                List<string> pluginPaths = new();
                if (Directory.Exists(modsDir))
                {
                    foreach (string dll in Directory.GetFiles(modsDir, "*.dll", SearchOption.AllDirectories))
                    {
                        string fileName = Path.GetFileName(dll);
                        if (fileName.Equals("XSOverlay.App.dll", StringComparison.OrdinalIgnoreCase) ||
                            fileName.Equals("XSOverlay.App.Original.dll", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }
                        pluginPaths.Add(dll);
                    }
                }

                if (pluginPaths.Count > 0)
                {
                    foreach (string pluginPath in pluginPaths)
                    {
                        try
                        {
                            var pluginAsm = AssemblyLoadContext.Default.LoadFromAssemblyPath(pluginPath);
                            WriteLog(logPath, $"[XSOverlay Patcher] Loaded plugin assembly from {pluginPath}: {pluginAsm.FullName}");
                            InvokePluginAwake(pluginAsm, logPath);
                        }
                        catch (Exception ex)
                        {
                            WriteLog(logPath, $"[XSOverlay Patcher] Failed loading plugin assembly {pluginPath}: {ex.Message}");
                        }
                    }
                }
                else
                {
                    WriteLog(logPath, "[XSOverlay Patcher] No plugin DLLs found in ./mods.");
                }
            }
            catch (Exception ex)
            {
                WriteLog(logPath, $"[XSOverlay Patcher] Exception: {ex}");
                if (ex.GetType().GetProperty("LoaderExceptions")?.GetValue(ex) is Array loaderExceptions)
                {
                    foreach (object? loaderEx in loaderExceptions)
                    {
                        if (loaderEx != null)
                        {
                            WriteLog(logPath, $"[XSOverlay Patcher]   LoaderException: {loaderEx}");
                        }
                    }
                }
            }

            return RunOriginalApp(_origAsm, args, logPath);
        }

        private static Assembly? ResolveAssembly(
            AssemblyLoadContext context,
            AssemblyName assemblyName,
            string[] probeDirs,
            string logPath)
        {
            string? simpleName = assemblyName.Name;
            if (string.IsNullOrEmpty(simpleName))
            {
                return null;
            }

            if (string.Equals(simpleName, "XSOverlay.App", StringComparison.OrdinalIgnoreCase) && _origAsm != null)
            {
                return _origAsm;
            }

            lock (_resolving)
            {
                if (!_resolving.Add(simpleName))
                {
                    return null;
                }
            }

            try
            {
                string fileName = simpleName + ".dll";
                foreach (string dir in probeDirs)
                {
                    string candidate = Path.Combine(dir, fileName);
                    if (File.Exists(candidate))
                    {
                        try
                        {
                            var loaded = context.LoadFromAssemblyPath(candidate);
                            WriteLog(logPath, $"[XSOverlay Patcher] Resolved {simpleName} -> {candidate}");
                            return loaded;
                        }
                        catch (Exception ex)
                        {
                            WriteLog(logPath, $"[XSOverlay Patcher] Failed resolving {candidate}: {ex.Message}");
                        }
                    }
                }
            }
            finally
            {
                lock (_resolving)
                {
                    _resolving.Remove(simpleName);
                }
            }

            return null;
        }

        private static readonly string[] EntryMethodNames = { "Awake", "Init", "Initialize", "Load", "OnApplicationStart", "Main" };

        private static bool InvokePluginAwake(Assembly pluginAsm, string logPath)
        {
            foreach (var typeInfo in pluginAsm.DefinedTypes)
            {
                try
                {
                    var type = typeInfo.AsType();
                    if (TryInvokeEntryOnType(type, logPath))
                    {
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    WriteLog(logPath, $"[XSOverlay Patcher] Type inspection exception in {pluginAsm.GetName().Name}: {ex.Message}");
                }
            }

            WriteLog(logPath, $"[XSOverlay Patcher] No parameterless entry method (Awake/Init/Load/Main) executed for {pluginAsm.GetName().Name}.");
            return false;
        }

        private static bool TryInvokeEntryOnType(Type type, string logPath)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            foreach (string name in EntryMethodNames)
            {
                foreach (var method in type.GetMethods(flags))
                {
                    if (method.Name == name && method.GetParameters().Length == 0)
                    {
                        WriteLog(logPath, $"[XSOverlay Patcher] Found {name}() in {type.FullName}, invoking...");
                        try
                        {
                            object? instance = method.IsStatic ? null : Activator.CreateInstance(type);
                            method.Invoke(instance, null);
                            WriteLog(logPath, $"[XSOverlay Patcher] Plugin {type.FullName}.{name}() executed successfully!");
                            return true;
                        }
                        catch (TargetInvocationException tie) when (tie.InnerException?.GetType().Name == "MissingMethodException")
                        {
                            WriteLog(logPath, $"[XSOverlay Patcher] {name}() hit MissingMethodException ({tie.InnerException.Message}); falling back...");
                            return false;
                        }
                        catch (Exception ex)
                        {
                            WriteLog(logPath, $"[XSOverlay Patcher] Exception invoking {type.FullName}.{name}(): {ex.Message}");
                            return false;
                        }
                    }
                }
            }
            return false;
        }

        private static int RunOriginalApp(Assembly? origAsm, string[] args, string logPath)
        {
            if (origAsm == null)
            {
                WriteLog(logPath, "[XSOverlay Patcher] ERROR: Original assembly not loaded.");
                return 1;
            }

            try
            {
                const BindingFlags mainFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
                MethodInfo? entryPoint = origAsm.GetType("XSOverlay.App.Program", throwOnError: false)
                    ?.GetMethod("Main", mainFlags);

                if (entryPoint == null)
                {
                    foreach (var typeInfo in origAsm.DefinedTypes)
                    {
                        var type = typeInfo.AsType();
                        foreach (var m in type.GetMethods(mainFlags))
                        {
                            if (m.Name == "Main" || m.Name == "<Main>$")
                            {
                                entryPoint = m;
                                break;
                            }
                        }
                        if (entryPoint != null) break;
                    }
                }

                if (entryPoint == null)
                {
                    WriteLog(logPath, "[XSOverlay Patcher] ERROR: Original entry point not found!");
                    return 1;
                }

                WriteLog(logPath, $"[XSOverlay Patcher] Invoking original entry point {entryPoint.DeclaringType?.FullName}.{entryPoint.Name}...");
                object?[]? invokeArgs = entryPoint.GetParameters().Length == 0 ? null : new object?[] { args };
                object? result = entryPoint.Invoke(null, invokeArgs);
                return result is int exitCode ? exitCode : 0;
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                WriteLog(logPath, $"[XSOverlay Patcher] Original app threw exception: {tie.InnerException}");
                ExceptionDispatchInfo.Capture(tie.InnerException).Throw();
                return 1;
            }
            catch (Exception ex)
            {
                WriteLog(logPath, $"[XSOverlay Patcher] Chain-load Exception: {ex}");
                return 1;
            }
        }
    }
}
