using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using QuickSound.Audio;
using Xunit;
using Xunit.Abstractions;

namespace QuickSound.Tests
{
    /// <summary>
    /// The real Equalizer APO engine, through the program it comes with to try a configuration on a file.
    /// Only runs where QUICKSOUND_EQUALIZER_APO is its folder, also written in the registry as its installer does.
    /// </summary>
    public class RealBoostTests
    {
        private static readonly string Folder = Environment.GetEnvironmentVariable("QUICKSOUND_EQUALIZER_APO");
        private readonly ITestOutputHelper _log;

        public RealBoostTests(ITestOutputHelper log) => _log = log;

        [Fact]
        public void Equalizer_apo_amplifies_by_the_chosen_amount()
        {
            if (string.IsNullOrEmpty(Folder)) return;
            SoundBoost.Set(100);
            Assert.InRange(Loudest(), 0.5, 0.8); // nothing written yet: its example, which lowers the sound
            SoundBoost.Set(200);
            Assert.InRange(Loudest(), 1.95, 2.05);
            SoundBoost.Set(100);
            Assert.InRange(Loudest(), 0.97, 1.03);
            SoundBoost.Remove();
            Assert.False(File.Exists(Path.Combine(Folder, "config", "QuickSound.txt")));
            Assert.DoesNotContain("QuickSound", File.ReadAllText(Path.Combine(Folder, "config", "config.txt")));
        }

        /// <summary>The highest level of a sweep of all the frequencies, 1 without any setting.</summary>
        private double Loudest()
        {
            var start = new ProcessStartInfo(Path.Combine(Folder, "Benchmark.exe"), "--nopause -l 5 -o \"" + Path.Combine(Path.GetTempPath(), "sweep.wav") + "\"")
            {
                UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
            };
            using (var process = Process.Start(start))
            {
                string text = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                _log.WriteLine(text);
                return double.Parse(Regex.Match(text, @"Max output level: ([\d.]+)").Groups[1].Value, CultureInfo.InvariantCulture);
            }
        }
    }
}
