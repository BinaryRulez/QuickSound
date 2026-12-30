using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;
using QuickSound.Audio;
using Xunit;
using Xunit.Abstractions;

namespace QuickSound.Tests
{
    /// <summary>Our module in the real sound engine of Windows: same conditions as <see cref="RealSoundTests"/>, and administrator rights.</summary>
    [Collection("Real sound")]
    public class RealBoostTests
    {
        private const string Outputs = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render\";
        private const string Id = "{BD9C1C32-6C3F-4B1C-9E0D-5F2A7E9B41D6}";
        private readonly ITestOutputHelper _log;

        public RealBoostTests(ITestOutputHelper log) => _log = log;

        [Fact]
        public void Amplifies_what_is_really_played()
        {
            if (Environment.GetEnvironmentVariable("QUICKSOUND_VIRTUAL_CABLE") != "1") return;
            Assert.True(BoostModule.Exists);
            var sound = new WindowsSound();
            foreach (Flow flow in new[] { Flow.Output, Flow.Input })
            {
                sound.Use(sound.Devices(flow).First(d => d.Connected && d.Detail.Contains("VB-Audio")));
                sound.SetVolume(flow, 100);
                sound.SetMuted(flow, false);
            }
            string id = sound.Devices(Flow.Output).Single(d => d.IsDefault).Id, device = id.Substring(id.LastIndexOf('.') + 1);
            string before = Describe(device);
            _log.WriteLine("Before:\n" + before);
            Assert.Equal(BoostState.NotInstalled, sound.GetBoostState());

            BoostModule.Install();
            try
            {
                _log.WriteLine("Installed:\n" + Describe(device));
                Assert.Equal(BoostState.Ready, sound.GetBoostState());
                sound.SetBoost(100);
                Play(0.25, test =>
                {
                    ShowEngine();
                    Expect(sound, test, 100, 0.25f);
                    Expect(sound, test, 150, 0.375f);
                    Expect(sound, test, 300, 0.75f);
                    Expect(sound, test, 100, 0.25f);
                });
                Play(0.6, test => Expect(sound, test, 300, 0.99f)); // held below the maximum
            }
            finally { BoostModule.Uninstall(); }
            Assert.Equal(before, Describe(device));
            Assert.Equal(BoostState.NotInstalled, sound.GetBoostState());
            Play(0.25, test => Assert.InRange(Peak(test), 0.24f, 0.26f));

            // An output whose driver already has a single effect: here our own module, so that hearing it twice proves that it is kept.
            Change(device, @"\FxProperties", key =>
            {
                key.SetValue("{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},5", Id);
                key.SetValue("{d3993a3f-99c2-4402-b5ec-a92a0367664b},5", new[] { "{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}" });
            });
            before = Describe(device);
            BoostModule.Install();
            try
            {
                _log.WriteLine("With the effect of a driver:\n" + Describe(device));
                Play(0.25, test => Expect(sound, test, 150, 0.5625f));
            }
            finally { BoostModule.Uninstall(); }
            Assert.Equal(before, Describe(device));
            Change(device, @"\FxProperties", Empty);

            // A list of a driver, and an output on which the user has turned the effects off.
            Change(device, @"\FxProperties", key =>
            {
                key.SetValue("{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},14", new[] { Id.Replace("BD9C", "0000") }); // unknown to Windows, which must go on without it
                key.SetValue("{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5", 1);
            });
            before = Describe(device);
            BoostModule.Install();
            _log.WriteLine("With a list:\n" + Describe(device));
            BoostModule.Uninstall();
            Assert.Equal(before, Describe(device));
            Change(device, @"\FxProperties", Empty);
        }

        private static void Empty(RegistryKey key)
        {
            foreach (string name in key.GetValueNames()) key.DeleteValue(name);
        }

        private static void Change(string device, string path, Action<RegistryKey> action)
        {
            using (var key = BoostModule.OpenProtected(Outputs + device + path)) action(key);
        }

        private void Expect(ISound sound, IMicTest test, int percent, float level)
        {
            sound.SetBoost(percent);
            float peak = Peak(test);
            _log.WriteLine(percent + " %: " + peak);
            Assert.InRange(peak, level * 0.97f, level * 1.03f);
        }

        private static float Peak(IMicTest test)
        {
            Thread.Sleep(700);
            test.TakePeak();
            Thread.Sleep(700);
            Assert.True(test.Error == null, "" + test.Error);
            return test.TakePeak();
        }

        private static void Play(double level, Action<IMicTest> action)
        {
            string file = Path.Combine(Path.GetTempPath(), "quicksound-boost.wav");
            using (var tone = File.Create(file)) RealSoundTests.Tone(level).CopyTo(tone);
            var player = Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \"(New-Object Media.SoundPlayer '" + file + "').PlayLooping(); Start-Sleep 60\"") { UseShellExecute = false, CreateNoWindow = true });
            try
            {
                Thread.Sleep(4000);
                using (var test = new MicTest()) action(test);
            }
            finally
            {
                player.Kill();
                player.WaitForExit();
            }
        }

        private void ShowEngine()
        {
            using (var process = Process.Start(new ProcessStartInfo("tasklist.exe", "/m SoundBoost1.dll") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true }))
                _log.WriteLine(process.StandardOutput.ReadToEnd());
        }

        private static string Describe(string device)
        {
            using (var key = Registry.LocalMachine.OpenSubKey(Outputs + device + @"\FxProperties"))
                return key == null ? "none" : string.Join("\n", key.GetValueNames().OrderBy(n => n).Select(n =>
                    n + " = " + (key.GetValue(n) is string[] list ? "[" + string.Join(", ", list) + "]" : key.GetValue(n) is byte[] bytes ? BitConverter.ToString(bytes) : key.GetValue(n))));
        }
    }
}
