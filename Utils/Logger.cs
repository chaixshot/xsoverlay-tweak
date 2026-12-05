using Microsoft.Win32.SafeHandles;
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace xsoverlay_tweak.Utils
{
    public static class Logger
    {
        private const int STD_OUTPUT_HANDLE = -11;
        private const int STD_ERROR_HANDLE = -12;
        private const uint GENERIC_READ = 0x80000000;
        private const uint GENERIC_WRITE = 0x40000000;
        private const uint FILE_SHARE_READ = 0x00000001;
        private const uint FILE_SHARE_WRITE = 0x00000002;
        private const uint OPEN_EXISTING = 3;

        private static readonly Lock lockState = new();
        private static bool consoleInitialized;
        private static bool consoleAvailable;

#if DEBUG
        public static bool EnableConsole { get; set; } = true;
#else
        public static bool EnableConsole { get; set; } = false;
#endif

        public static string LogPath { get; } = Path.Combine(Path.GetDirectoryName(typeof(Logger).Assembly.Location) ?? Path.Combine(AppContext.BaseDirectory, "mods"), "xsoverlay_tweak.log");

        public static void Info(object message, [CallerFilePath] string filePath = "", [CallerMemberName] string memberName = "") => Write("INFO", FormatMessage(message, filePath), ConsoleColor.Gray);
        public static void Warning(object message, [CallerFilePath] string filePath = "", [CallerMemberName] string memberName = "") => Write("WARN", FormatMessage(message, filePath), ConsoleColor.Yellow);
        public static void Warn(object message, [CallerFilePath] string filePath = "", [CallerMemberName] string memberName = "") => Write("WARN", FormatMessage(message, filePath), ConsoleColor.Yellow);
        public static void Debug(object message, [CallerFilePath] string filePath = "", [CallerMemberName] string memberName = "") => Write("Debug", FormatMessage(message, filePath), ConsoleColor.DarkGray);

        public static void Error(object message, [CallerFilePath] string filePath = "", [CallerMemberName] string memberName = "")
        {
            string formatted = message is Exception ex ? ex.ToString() : (message?.ToString() ?? string.Empty);
            Write("ERROR", FormatMessage(formatted, filePath), ConsoleColor.Red);
        }

        public static void Error(Exception ex, string message, [CallerFilePath] string filePath = "", [CallerMemberName] string memberName = "")
        {
            string formatted = string.IsNullOrWhiteSpace(message) ? ex.ToString() : $"{message}: {ex}";
            Write("ERROR", FormatMessage(formatted, filePath), ConsoleColor.Red);
        }

        private static string FormatMessage<T>(T message, string filePath)
        {
            string msg = message?.ToString() ?? string.Empty;
            if (string.IsNullOrEmpty(filePath))
            {
                return msg;
            }
            string className = Path.GetFileNameWithoutExtension(filePath);
            if (string.IsNullOrEmpty(className))
            {
                return msg;
            }
            string prefix = $"[{className}]";
            if (msg.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return msg;
            }
            return $"{prefix} {msg}";
        }

        private static void Write(string level, string message, ConsoleColor color)
        {
            string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
            string timestampPart = $"[{timestamp}]";
            string pluginPart = $"[{MyPluginInfo.PLUGIN_NAME}]";
            string levelPart = $"[{level}]";
            string fileLine = $"{timestampPart} {pluginPart} {levelPart} {message}";

            lock (lockState)
            {
                File.AppendAllText(LogPath, fileLine + Environment.NewLine);

                if (!EnableConsole)
                    return;

                EnsureConsole();
                if (!consoleAvailable)
                    return;

                try
                {
                    ConsoleColor previousColor = Console.ForegroundColor;

                    // Timestamp in DarkGray
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.Write(timestampPart + " ");

                    // Plugin Name in DarkCyan
                    Console.ForegroundColor = ConsoleColor.DarkCyan;
                    Console.Write(pluginPart + " ");

                    // Level in log-level color
                    Console.ForegroundColor = color;
                    Console.Write(levelPart + " ");

                    // Check if message has [ClassName] prefix and render ClassName in gray (DarkGray)
                    if (message.StartsWith("[") && message.Contains("]"))
                    {
                        int closingIndex = message.IndexOf(']');
                        string tag = message.Substring(0, closingIndex + 1);
                        string rest = message.Substring(closingIndex + 1).TrimStart();

                        // ClassName tag in DarkGray (gray)
                        Console.ForegroundColor = ConsoleColor.DarkGray;
                        Console.Write(tag + " ");

                        // Message in White
                        Console.ForegroundColor = ConsoleColor.White;
                        Console.WriteLine(rest);
                    }
                    else
                    {
                        // Message in White
                        Console.ForegroundColor = ConsoleColor.White;
                        Console.WriteLine(message);
                    }

                    Console.ForegroundColor = previousColor;
                }
                catch
                {
                    // Ignore console output failures so file logging continues cleanly
                }
            }
        }

        private static void EnsureConsole()
        {
            if (consoleInitialized)
                return;
            consoleInitialized = true;

            if (!EnableConsole)
            {
                consoleAvailable = false;
                return;
            }

            if (!OperatingSystem.IsWindows())
            {
                consoleAvailable = true;

                Console.CancelKeyPress += (sender, e) =>
                {
                    e.Cancel = true;
                    RequestGracefulShutdown();
                };
                return;
            }

            try
            {
                bool allocated = false;
                if (GetConsoleWindow() == IntPtr.Zero)
                    allocated = AllocConsole();
                else
                    allocated = true;

                if (!allocated)
                    return;

                SetConsoleTitle($"{MyPluginInfo.PLUGIN_NAME} Console");
                SetConsoleOutputCP(65001);

                IntPtr conOut = CreateFileW(
                    "CONOUT$",
                    GENERIC_READ | GENERIC_WRITE,
                    FILE_SHARE_READ | FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    OPEN_EXISTING,
                    0,
                    IntPtr.Zero);

                if (conOut != IntPtr.Zero && conOut != new IntPtr(-1))
                {
                    SetStdHandle(STD_OUTPUT_HANDLE, conOut);
                    SetStdHandle(STD_ERROR_HANDLE, conOut);

                    var outStream = new FileStream(new SafeFileHandle(conOut, ownsHandle: false), FileAccess.Write);
                    var writer = new StreamWriter(outStream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
                    {
                        AutoFlush = true
                    };
                    Console.SetOut(writer);
                    Console.SetError(writer);
                }

                consoleAvailable = true;

                Console.CancelKeyPress += (sender, e) =>
                {
                    e.Cancel = true;
                    RequestGracefulShutdown();
                };
            }
            catch
            {
                consoleAvailable = false;
            }
        }

        private static void RequestGracefulShutdown()
        {
            Info("Ctrl+C pressed. Requesting graceful shutdown...");
            try
            {
                IntPtr hwnd = GetConsoleWindow();
                if (hwnd != IntPtr.Zero && OperatingSystem.IsWindows())
                {
                    PostMessage(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                }
                else
                {
                    System.Diagnostics.Process.GetCurrentProcess().CloseMainWindow();
                }
            }
            catch
            {
                Environment.Exit(0);
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AllocConsole();

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetConsoleWindow();

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetStdHandle(int nStdHandle, IntPtr hHandle);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetConsoleTitle(string lpConsoleTitle);

        private const uint WM_CLOSE = 0x0010;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleOutputCP(uint wCodePageID);
    }
}
