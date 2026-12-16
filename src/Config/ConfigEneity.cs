using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using xsoverlay_tweak;
using xsoverlay_tweak.Utils;

namespace xsoverlay_tweak.Config
{
    public interface IConfigEntry
    {
        string Section { get; }
        string Key { get; }
        string Description { get; }
        Type SettingType { get; }
        object BoxedDefaultValue { get; }
        object BoxedValue { get; set; }
        string SerializedValue { get; }
        bool TrySetSerializedValue(string rawValue, bool raiseEvent);
    }

    public sealed class ConfigEntry<T> : IConfigEntry
    {
        private readonly ConfigFile _owner;
        private T _value;

        internal ConfigEntry(ConfigFile owner, string section, string key, T defaultValue, string description, T initialValue)
        {
            _owner = owner;
            Section = section;
            Key = key;
            DefaultValue = defaultValue;
            Description = description ?? string.Empty;
            _value = initialValue;
        }

        public string Section { get; }
        public string Key { get; }
        public T DefaultValue { get; }
        public string Description { get; }
        public Type SettingType => typeof(T);
        public object BoxedDefaultValue => DefaultValue;

        public object BoxedValue
        {
            get => Value;
            set => Value = value is T typed ? typed : (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture);
        }

        public T Value
        {
            get => _value;
            set
            {
                if (EqualityComparer<T>.Default.Equals(_value, value))
                    return;

                _value = value;
                _owner.Save();
                SettingChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SerializedValue => ConfigFile.Serialize(_value);
        public event EventHandler SettingChanged;
        public bool TrySetSerializedValue(string rawValue, bool raiseEvent)
        {
            if (!ConfigFile.TryDeserialize(rawValue, out T parsed))
                return false;

            if (EqualityComparer<T>.Default.Equals(_value, parsed))
                return true;

            _value = parsed;
            if (raiseEvent)
                SettingChanged?.Invoke(this, EventArgs.Empty);
            return true;
        }
    }

    public sealed class ConfigFile
    {
        private readonly object _sync = new();
        private readonly Dictionary<string, Dictionary<string, string>> _rawValues = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<IConfigEntry> _entries = [];
        private FileSystemWatcher _watcher;
        private DateTime _lastSelfWriteUtc;

        public string ConfigFilePath { get; }
        public bool SaveOnConfigSet { get; set; } = true;

        public ConfigFile(string configPath)
        {
            ConfigFilePath = configPath;
            LoadFromDisk();
        }

        public ConfigEntry<T> Bind<T>(string section, string key, T defaultValue, string description = "")
        {
            lock (_sync)
            {
                T value = defaultValue;
                if (_rawValues.TryGetValue(section, out Dictionary<string, string> sectionMap) && sectionMap.TryGetValue(key, out string raw))
                {
                    if (TryDeserialize(raw, out T parsed))
                        value = parsed;
                    else
                        Logger.Warning($"Invalid value '{raw}' for [{section}] {key}; using default '{defaultValue}'.");
                }

                var entry = new ConfigEntry<T>(this, section, key, defaultValue, description, value);
                _entries.Add(entry);
                return entry;
            }
        }

        public void Save()
        {
            if (!SaveOnConfigSet)
                return;

            WriteToDisk();
        }

        public void WriteToDisk()
        {
            lock (_sync)
            {
                string dir = Path.GetDirectoryName(ConfigFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                var sb = new StringBuilder();
                sb.AppendLine($"## Settings file was created by {MyPluginInfo.PLUGIN_NAME} v{MyPluginInfo.PLUGIN_VERSION}");
                sb.AppendLine($"## Plugin GUID: {MyPluginInfo.PLUGIN_GUID}");

                string currentSection = null;
                foreach (IConfigEntry entry in _entries)
                {
                    if (!string.Equals(currentSection, entry.Section, StringComparison.OrdinalIgnoreCase))
                    {
                        currentSection = entry.Section;
                        sb.AppendLine();
                        sb.AppendLine($"[{currentSection}]");
                    }

                    if (!string.IsNullOrEmpty(entry.Description))
                    {
                        sb.AppendLine();
                        foreach (string descLine in entry.Description.Replace("\r\n", "\n").Split('\n'))
                            sb.AppendLine($"## {descLine}");
                    }

                    sb.AppendLine($"# Setting type: {entry.SettingType.Name}");
                    sb.AppendLine($"# Default value: {Serialize(entry.BoxedDefaultValue)}");
                    sb.AppendLine($"{entry.Key} = {entry.SerializedValue}");
                }

                _lastSelfWriteUtc = DateTime.UtcNow;
                File.WriteAllText(ConfigFilePath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            }
        }

        public void Reload() => ReloadAndNotify();

        internal void ReloadAndNotify()
        {
            List<(IConfigEntry entry, string raw)> changed = new();
            lock (_sync)
            {
                LoadFromDisk();
                foreach (IConfigEntry entry in _entries)
                {
                    if (_rawValues.TryGetValue(entry.Section, out Dictionary<string, string> sectionMap) &&
                        sectionMap.TryGetValue(entry.Key, out string raw) &&
                        !string.Equals(entry.SerializedValue, raw, StringComparison.Ordinal))
                    {
                        changed.Add((entry, raw));
                    }
                }
            }

            foreach ((IConfigEntry entry, string raw) in changed)
            {
                if (entry.TrySetSerializedValue(raw, raiseEvent: true))
                    Logger.Info($"Reloaded [{entry.Section}] {entry.Key} = {entry.SerializedValue}");
            }
        }

        public void StartWatching()
        {
            lock (_sync)
            {
                if (_watcher != null)
                    return;

                string dir = Path.GetDirectoryName(ConfigFilePath);
                string fileName = Path.GetFileName(ConfigFilePath);
                if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(fileName) || !Directory.Exists(dir))
                    return;

                _watcher = new FileSystemWatcher(dir, fileName)
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                    EnableRaisingEvents = true
                };
                _watcher.Changed += OnConfigFileChanged;
                _watcher.Created += OnConfigFileChanged;
            }
        }

        private void OnConfigFileChanged(object sender, FileSystemEventArgs e)
        {
            if ((DateTime.UtcNow - _lastSelfWriteUtc).TotalMilliseconds < 500)
                return;

            try
            {
                System.Threading.Thread.Sleep(50);
                ReloadAndNotify();
            }
            catch (Exception ex)
            {
                Logger.Warning($"Failed reloading {ConfigFilePath}: {ex.Message}");
            }
        }

        private void LoadFromDisk()
        {
            _rawValues.Clear();
            if (!File.Exists(ConfigFilePath))
                return;

            string currentSection = string.Empty;
            foreach (string rawLine in File.ReadAllLines(ConfigFilePath, Encoding.UTF8))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith('#') || line.StartsWith(';'))
                    continue;

                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    currentSection = line.Substring(1, line.Length - 2).Trim();
                    if (!_rawValues.ContainsKey(currentSection))
                        _rawValues[currentSection] = [with(StringComparer.OrdinalIgnoreCase)];
                    continue;
                }

                int eqIndex = line.IndexOf('=');
                if (eqIndex <= 0)
                    continue;

                string key = line[..eqIndex].Trim();
                string value = line[(eqIndex + 1)..].Trim();
                if (!_rawValues.TryGetValue(currentSection, out Dictionary<string, string> sectionMap))
                {
                    sectionMap = [with(StringComparer.OrdinalIgnoreCase)];
                    _rawValues[currentSection] = sectionMap;
                }
                sectionMap[key] = value;
            }
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        internal static string Serialize(object value)
        {
            if (value == null)
                return string.Empty;

            return value switch
            {
                string s => s,
                bool b => b ? "true" : "false",
                float f => f.ToString(CultureInfo.InvariantCulture),
                double d => d.ToString(CultureInfo.InvariantCulture),
                Enum e => e.ToString(),
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => JsonSerializer.Serialize(value)
            };
        }

        internal static bool TryDeserialize<T>(string raw, out T value)
        {
            Type targetType = typeof(T);
            if (targetType == typeof(string))
            {
                value = (T)(object)(raw ?? string.Empty);
                return true;
            }

            if (targetType == typeof(bool))
            {
                if (bool.TryParse(raw, out bool b))
                {
                    value = (T)(object)b;
                    return true;
                }
                value = default;
                return false;
            }

            if (targetType == typeof(int))
            {
                if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
                {
                    value = (T)(object)i;
                    return true;
                }
                value = default;
                return false;
            }

            if (targetType == typeof(float))
            {
                if (float.TryParse(raw, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out float f))
                {
                    value = (T)(object)f;
                    return true;
                }
                value = default;
                return false;
            }

            try
            {
                if (targetType.IsEnum)
                {
                    if (Enum.TryParse(targetType, raw, true, out object parsedEnum))
                    {
                        value = (T)parsedEnum;
                        return true;
                    }
                    value = default;
                    return false;
                }

                if (typeof(IConvertible).IsAssignableFrom(targetType))
                {
                    value = (T)Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
                    return true;
                }

                if (string.IsNullOrWhiteSpace(raw))
                {
                    value = default;
                    return false;
                }

                value = JsonSerializer.Deserialize<T>(raw, JsonOptions);
                return value != null;
            }
            catch
            {
                value = default;
                return false;
            }
        }
    }
}
