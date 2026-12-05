using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace AnyMargin
{
    [DataContract]
    internal sealed class Settings
    {
        [DataMember] public double Ratio = 0.30;
        [DataMember] public bool AutoSelect = true;
        [DataMember] public bool ClipboardOnDrag;
        [DataMember] public int Debounce = 220;
        [DataMember] public int DragDistance = 12;
        [DataMember] public string Language = "system";
        [DataMember] public string Theme = "reader";
        [DataMember] public string Provider = "chatgpt";
        [DataMember] public bool Tray;
        [DataMember] public string DocumentPrompt;
        [DataMember(EmitDefaultValue = false)] public string ProxyServer;
        [DataMember(EmitDefaultValue = false)] public string ProxyPacUrl;
        [DataMember] public Dictionary<string, string> Hotkeys = DefaultHotkeys();
        [DataMember] public Dictionary<string, string> Prompts = new Dictionary<string, string>();
        [DataMember] public int[] Window;

        internal static readonly string[] Actions = { "Toggle", "Capture", "Translate", "Explain", "Terms", "Clear" };

        internal static Dictionary<string, string> DefaultHotkeys() => new Dictionary<string, string>
        {
            ["Toggle"] = "Alt+G", ["Capture"] = "Alt+C", ["Translate"] = "Alt+T",
            ["Explain"] = "Alt+E", ["Terms"] = "Alt+W", ["Clear"] = ""
        };

        [OnDeserializing] private void BeforeRead(StreamingContext context)
        {
            Ratio = 0.30;
            AutoSelect = true;
            Debounce = 220;
            DragDistance = 12;
            Language = "system";
            Theme = "reader";
            Provider = "chatgpt";
            Hotkeys = DefaultHotkeys();
            Prompts = new Dictionary<string, string>();
        }

        internal void Normalize()
        {
            if (double.IsNaN(Ratio) || double.IsInfinity(Ratio)) Ratio = 0.30;
            Ratio = Math.Max(.20, Math.Min(.65, Ratio));
            Debounce = Math.Max(80, Math.Min(1000, Debounce));
            DragDistance = Math.Max(5, Math.Min(80, DragDistance));
            if (Language != "en" && Language != "zh-CN") Language = "system";
            if (Theme != "dark" && Theme != "light") Theme = "reader";
            Provider = ChatProvider.Find(Provider).Id;
            if (Window?.Length != 4 || Window[2] < 320 || Window[2] > 8192 || Window[3] < 260 || Window[3] > 8192 ||
                Math.Abs((long)Window[0]) > 100000 || Math.Abs((long)Window[1]) > 100000) Window = null;
            if (Hotkeys == null) Hotkeys = DefaultHotkeys();
            foreach (var item in DefaultHotkeys()) if (!Hotkeys.ContainsKey(item.Key)) Hotkeys[item.Key] = item.Value;
            if (Prompts == null) Prompts = new Dictionary<string, string>();
        }
    }

    internal sealed class SettingsStore
    {
        internal static string DefaultDirectory =>
            ResolveDirectory(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));

        internal static string ResolveDirectory(string localAppData)
        {
            string current = Path.Combine(localAppData, "AnyMargin");
            string previous = Path.Combine(localAppData, Program.LegacyName);
            if (Directory.Exists(current) || !Directory.Exists(previous)) return current;

            // The app holds both instance locks here. Rename the directory as a unit
            // so WebView2 continues managing its own profile. Never merge profiles.
            try
            {
                if ((File.GetAttributes(previous) & FileAttributes.ReparsePoint) != 0) return previous;
                Directory.Move(previous, current);
                return current;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is System.Security.SecurityException)
            {
                // WebView2 may still hold the directory briefly after the old app exits.
                return Directory.Exists(current) ? current : previous;
            }
        }
        private readonly string path;
        internal string WebProfile => Path.Combine(Path.GetDirectoryName(path), "web-profile");
        private static readonly DataContractJsonSerializer Codec = new DataContractJsonSerializer(
            typeof(Settings), new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });

        internal SettingsStore(string directory) { path = Path.Combine(directory, "settings.json"); }

        internal Settings Load(out bool recovered)
        {
            recovered = false;
            try
            {
                if (!File.Exists(path)) return new Settings();
                if (new FileInfo(path).Length > 1024 * 1024) throw new SerializationException();
                using (var stream = File.OpenRead(path))
                {
                    var settings = Codec.ReadObject(stream) as Settings ?? new Settings();
                    settings.Normalize();
                    return settings;
                }
            }
            catch (Exception error) when (error is IOException || error is SerializationException || error is UnauthorizedAccessException ||
                                          error is System.Xml.XmlException || error is FormatException || error is ArgumentException)
            {
                recovered = true;
                return new Settings();
            }
        }

        internal void Save(Settings settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var stream = File.Create(temp)) { Codec.WriteObject(stream, settings); stream.Flush(true); }
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak", true);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    internal sealed class Strings
    {
        private readonly Dictionary<string, string> english;
        private readonly Dictionary<string, string> selected;
        internal Strings(string language)
        {
            english = Load("en");
            if (language == "system") language = System.Globalization.CultureInfo.CurrentUICulture.Name;
            selected = language.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? Load("zh-CN") : english;
        }
        internal string this[string key] => selected.TryGetValue(key, out var value) ? value : english[key];
        private static Dictionary<string, string> Load(string name)
        {
            var codec = new DataContractJsonSerializer(typeof(Dictionary<string, string>),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            using (var stream = typeof(Strings).Assembly.GetManifestResourceStream("strings." + name))
                return (Dictionary<string, string>)codec.ReadObject(stream);
        }
    }
}
