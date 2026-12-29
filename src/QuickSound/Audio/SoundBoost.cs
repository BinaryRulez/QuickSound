using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace QuickSound.Audio
{
    /// <summary>
    /// More than 100 %. Windows cannot do it: only a component inside its sound engine can amplify everything without delay.
    /// Equalizer APO (free, open source) is that component; it reads its settings from text files that any user may change.
    /// </summary>
    internal static class SoundBoost
    {
        public const int Most = 300;
        public const string DownloadPage = "https://sourceforge.net/projects/equalizerapo/files/latest/download";
        private const string FileName = "QuickSound.txt", IncludeLine = "Include: " + FileName;
        private const string Key = @"SOFTWARE\EqualizerAPO";
        private static readonly Encoding AnyBytes = Encoding.GetEncoding(28591); // gives back every byte it does not understand

        private static string Read(string name)
        {
            using (var key = Registry.LocalMachine.OpenSubKey(Key)) return key?.GetValue(name) as string;
        }

        private static string Folder
        {
            get
            {
                string folder = Read("ConfigPath");
                return folder != null && Directory.Exists(folder) ? folder : null;
            }
        }

        /// <param name="device">The id Windows gives to the output: "{0.0.0.00000000}.{guid}".</param>
        public static BoostState State(string device)
        {
            if (Folder == null) return BoostState.NotInstalled;
            using (var key = Registry.LocalMachine.OpenSubKey(Key + @"\Child APOs\" + device.Substring(device.LastIndexOf('.') + 1)))
                return key == null ? BoostState.NotOnThisDevice : BoostState.Ready;
        }

        /// <summary>Opens the window of Equalizer APO where the devices are ticked. It asks for administrator rights.</summary>
        public static void ChooseDevices()
        {
            string folder = Read("InstallPath") ?? "";
            string program = new[] { "DeviceSelector.exe", "Configurator.exe" }.Select(name => Path.Combine(folder, name)).FirstOrDefault(File.Exists);
            if (program != null) Process.Start(new ProcessStartInfo(program) { UseShellExecute = true })?.Dispose();
        }

        /// <param name="percent">100 = no boost.</param>
        public static void Set(int percent)
        {
            string folder = Folder;
            if (folder == null) return;
            string file = Path.Combine(folder, FileName), main = Path.Combine(folder, "config.txt");
            if (percent <= 100 && !File.Exists(file)) return;
            File.WriteAllText(file, Content(percent));
            string before = File.Exists(main) ? File.ReadAllText(main, AnyBytes) : "", after = AddInclude(before);
            if (after != before) File.WriteAllText(main, after, AnyBytes);
        }

        /// <summary>For the uninstallation.</summary>
        public static void Remove()
        {
            try
            {
                string folder = Folder;
                if (folder == null || !File.Exists(Path.Combine(folder, FileName))) return;
                string main = Path.Combine(folder, "config.txt");
                if (File.Exists(main)) File.WriteAllText(main, RemoveInclude(File.ReadAllText(main, AnyBytes)), AnyBytes);
                File.Delete(Path.Combine(folder, FileName));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }

        internal static double Decibels(int percent) => 20 * Math.Log10(Math.Max(100, Math.Min(Most, percent)) / 100.0);

        internal static string Content(int percent) =>
            "# QuickSound\r\nIf: stage != \"capture\"\r\nPreamp: " + Decibels(percent).ToString("0.00", CultureInfo.InvariantCulture) + " dB\r\nEndIf:\r\n";

        private static bool IsInclude(string line) => Regex.IsMatch(line, @"^\s*Include:\s*QuickSound\.txt\s*$", RegexOptions.IgnoreCase);

        /// <summary>
        /// Adds our file first, where no other command limits it to one device. The example that Equalizer APO comes with
        /// lowers the sound by 6 dB and changes its tone: it is switched off, unless the user has made it their own.
        /// </summary>
        internal static string AddInclude(string config)
        {
            var lines = Lines(config);
            if (lines.Any(IsInclude)) return config;
            string[] example = { "Preamp: -6 dB", "Include: example.txt" };
            var written = lines.Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith("#")).ToList();
            bool isExample = written.Take(2).SequenceEqual(example) &&
                written.Skip(2).All(l => Regex.IsMatch(l, @"^GraphicEQ:(\s*[\d.]+ 0;?)+$"));
            if (isExample) lines = lines.Select(l => example.Contains(l.Trim()) ? "# " + l.Trim() : l).ToList();
            lines.Insert(0, IncludeLine);
            return string.Join("\r\n", lines);
        }

        internal static string RemoveInclude(string config) => string.Join("\r\n", Lines(config).Where(l => !IsInclude(l)));

        private static List<string> Lines(string text) => text.Replace("\r\n", "\n").Split('\n').ToList();
    }
}
