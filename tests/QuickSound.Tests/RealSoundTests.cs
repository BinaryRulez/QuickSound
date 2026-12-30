using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using QuickSound.Audio;
using QuickSound.Tray;
using QuickSound.UI;
using Xunit;
using Xunit.Abstractions;

namespace QuickSound.Tests
{
    /// <summary>
    /// The real Windows audio service. Only runs where QUICKSOUND_VIRTUAL_CABLE is set, with VB-CABLE installed:
    /// what is played on its output comes back on its microphone.
    /// </summary>
    [Collection("Real sound")]
    public class RealSoundTests
    {
        private static readonly bool HasCable = Environment.GetEnvironmentVariable("QUICKSOUND_VIRTUAL_CABLE") == "1";
        private readonly ITestOutputHelper _log;

        public RealSoundTests(ITestOutputHelper log) => _log = log;

        [Fact]
        public void Controls_devices_volume_programs_and_microphone()
        {
            if (!HasCable) return;
            var sound = new WindowsSound();
            foreach (Flow flow in new[] { Flow.Output, Flow.Input })
            {
                var devices = sound.Devices(flow);
                foreach (var d in devices) _log.WriteLine(flow + ": " + d.Name + " | " + d.Detail + " | connected " + d.Connected + " | default " + d.IsDefault);
                Assert.NotEmpty(devices);
                foreach (var device in devices.Where(d => d.Connected))
                {
                    sound.Use(device);
                    Assert.Equal(device.Id, sound.Devices(flow).Single(d => d.IsDefault).Id);
                }
                sound.Use(devices.First(d => d.Connected && d.Detail.Contains("VB-Audio")));

                sound.SetVolume(flow, 37);
                sound.SetMuted(flow, true);
                Assert.True(sound.TryGetVolume(flow, out int percent, out bool muted));
                Assert.Equal(37, percent);
                Assert.True(muted);
                sound.SetVolume(flow, 100);
                sound.SetMuted(flow, false);
                sound.SetMuted(flow, false); // already so: must not fail
            }
            var boost = sound.GetMicBoost();
            _log.WriteLine("Mic boost: " + (boost == null ? "none" : string.Join(" ", boost.Levels)));

            // Another program plays, so that it is also found in the mixer.
            string file = Path.Combine(Path.GetTempPath(), "quicksound-tone.wav");
            using (var tone = File.Create(file)) Tone(0.25).CopyTo(tone);
            var player = Process.Start(new ProcessStartInfo("powershell.exe",
                "-NoProfile -Command \"(New-Object Media.SoundPlayer '" + file + "').PlayLooping(); Start-Sleep 60\"") { UseShellExecute = false, CreateNoWindow = true });
            try
            {
                Thread.Sleep(5000);
                using (var test = sound.StartMicTest())
                {
                    float peak = Listen(test);
                    Assert.InRange(peak, 0.15f, 0.4f);

                    var apps = sound.Apps();
                    foreach (var app in apps) _log.WriteLine("App: " + app.Name + " " + app.Percent + " % " + app.Key);
                    string key = apps.Single(a => a.Key.EndsWith("powershell.exe", StringComparison.OrdinalIgnoreCase)).Key;
                    sound.SetAppVolume(key, 20);
                    Assert.Equal(20, sound.Apps().Single(a => a.Key == key).Percent);
                    Assert.True(Listen(test) < peak / 2);
                    sound.SetAppVolume(key, 100);
                    sound.SetAppMuted(key, true);
                    Assert.True(Listen(test) < 0.001f);
                    sound.SetAppMuted(key, false);

                    // The cable is played into itself: only checks that it runs, and stops.
                    test.Listen = true;
                    Listen(test);
                    test.Listen = false;
                    Listen(test);
                }
            }
            finally { player.Kill(); }
        }

        [Fact]
        public void The_wheel_over_the_icon_reaches_the_app()
        {
            if (!HasCable) return; // needs a desktop with a taskbar as well
            int notches = 0;
            var thread = new Thread(() =>
            {
                using (var tray = new NotifyIcon { Icon = SpeakerIcon.Create(16, 3, Theme.Accent), Visible = true })
                using (var watcher = new WheelWatcher(tray, n => notches += n))
                {
                    Wait(1500);
                    var icon = watcher.FindIcon();
                    _log.WriteLine("Icon: " + icon);
                    if (icon.HasValue) Cursor.Position = new Point(icon.Value.X + icon.Value.Width / 2, icon.Value.Y + icon.Value.Height / 2);
                    watcher.Start();
                    Wheel(240);
                    Cursor.Position = new Point(300, 300);
                    Wait(200);
                    Wheel(120); // elsewhere: not for us
                    watcher.Tick();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Equal(2, notches);
        }

        private static void Wheel(int amount)
        {
            const int WheelEvent = 0x0800;
            mouse_event(WheelEvent, 0, 0, amount, IntPtr.Zero);
            Wait(500);
        }

        private static void Wait(int time)
        {
            for (int i = 0; i < time; i += 20) { Thread.Sleep(20); Application.DoEvents(); }
        }

        [DllImport("user32.dll")] private static extern void mouse_event(int flags, int x, int y, int data, IntPtr extra);

        private float Listen(IMicTest test)
        {
            Thread.Sleep(300);
            test.TakePeak();
            Thread.Sleep(700);
            Assert.True(test.Error == null, "" + test.Error);
            float peak = test.TakePeak();
            _log.WriteLine("Peak " + peak);
            return peak;
        }

        internal static Stream Tone(double level)
        {
            const int Rate = 48000;
            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            writer.Write("RIFF".ToCharArray()); writer.Write(36 + Rate * 2); writer.Write("WAVEfmt ".ToCharArray());
            writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(Rate); writer.Write(Rate * 2); writer.Write((short)2); writer.Write((short)16);
            writer.Write("data".ToCharArray()); writer.Write(Rate * 2);
            for (int i = 0; i < Rate; i++) writer.Write((short)(level * short.MaxValue * Math.Sin(2 * Math.PI * 440 * i / Rate)));
            stream.Position = 0;
            return stream;
        }
    }
}
