using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;
using QuickSound.Setup;

namespace QuickSound.Audio
{
    /// <summary>
    /// More than 100 %. Windows cannot do it: only a module inside its sound engine can amplify everything without delay.
    /// <see cref="BoostModule"/> is ours.
    /// </summary>
    internal static class SoundBoost
    {
        public const int Most = 300;

        /// <param name="device">The id Windows gives to the output: "{0.0.0.00000000}.{guid}".</param>
        public static BoostState State(string device) =>
            !BoostModule.Exists ? BoostState.Impossible
            : !BoostModule.IsInstalled ? BoostState.NotInstalled
            : BoostModule.IsOn(device.Substring(device.LastIndexOf('.') + 1)) ? BoostState.Ready : BoostState.NotOnThisDevice;

        /// <param name="percent">100 = no boost.</param>
        public static void Set(int percent)
        {
            try { BoostModule.Set(Math.Max(100, Math.Min(Most, percent))); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SecurityException) { }
        }

        public static Task Install() => Task.Run(() => RunAsAdministrator("--boost-on"));
        public static void Uninstall() => RunAsAdministrator("--boost-off");

        /// <summary>Windows asks the user. The program shows by itself what goes wrong.</summary>
        private static void RunAsAdministrator(string argument)
        {
            try
            {
                using (var process = Process.Start(new ProcessStartInfo(Installer.CurrentExePath, argument) { UseShellExecute = true, Verb = "runas" }))
                    process?.WaitForExit();
            }
            catch (Win32Exception) { } // refused: nothing has changed
        }

        // ---- Version 1.0.0 went through Equalizer APO, a program apart ----

        private static readonly Encoding AnyBytes = Encoding.GetEncoding(28591); // gives back every byte it does not understand

        /// <summary>Takes our settings out of Equalizer APO, or the sound would be amplified twice.</summary>
        public static void LeaveEqualizerApo()
        {
            try
            {
                string folder;
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\EqualizerAPO")) folder = key?.GetValue("ConfigPath") as string;
                if (folder == null || !File.Exists(Path.Combine(folder, "QuickSound.txt"))) return;
                string main = Path.Combine(folder, "config.txt");
                if (File.Exists(main)) File.WriteAllText(main, RemoveInclude(File.ReadAllText(main, AnyBytes)), AnyBytes);
                File.Delete(Path.Combine(folder, "QuickSound.txt"));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
        }

        internal static string RemoveInclude(string config) => string.Join("\r\n",
            config.Replace("\r\n", "\n").Split('\n').Where(line => !Regex.IsMatch(line, @"^\s*Include:\s*QuickSound\.txt\s*$", RegexOptions.IgnoreCase)));
    }
}
