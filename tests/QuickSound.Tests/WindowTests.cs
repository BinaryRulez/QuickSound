using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using QuickSound.Audio;
using QuickSound.UI;
using Xunit;

namespace QuickSound.Tests
{
    public class WindowTests
    {
        /// <summary>Windows Forms needs a thread of its own kind. Pictures go to the folder in QUICKSOUND_PICTURES, if any.</summary>
        private static void InWindow(Action<MainForm, FakeSound> test, float zoom = 1)
        {
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    Texts.Use("fr");
                    var sound = new FakeSound();
                    using (var window = new MainForm(sound, new Settings(), zoom))
                    {
                        window.Location = new Point(0, 0);
                        window.Show();
                        test(window, sound);
                    }
                }
                catch (Exception ex) { error = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (error != null) throw new Xunit.Sdk.XunitException(error.ToString());
        }

        private static void Photograph(Form window, string name)
        {
            Application.DoEvents();
            string folder = Environment.GetEnvironmentVariable("QUICKSOUND_PICTURES");
            if (string.IsNullOrEmpty(folder)) return;
            Directory.CreateDirectory(folder);
            using (var picture = new Bitmap(window.Width, window.Height))
            {
                window.DrawToBitmap(picture, new Rectangle(Point.Empty, window.Size));
                picture.Save(Path.Combine(folder, name + ".png"), ImageFormat.Png);
            }
        }

        private static IEnumerable<T> Find<T>(Control parent) where T : Control =>
            parent.Controls.Cast<Control>().SelectMany(c => Find<T>(c).Concat(c.OfType(typeof(T)).Cast<T>()));

        private static FlatButton Button(MainForm window, string text) => Find<FlatButton>(window).Single(b => b.Text == text && b.Visible);

        [Theory]
        [InlineData(1f), InlineData(1.5f)]
        public void Shows_every_page(float zoom) => InWindow((window, sound) =>
        {
            Photograph(window, "sortie-" + zoom * 100);
            sound.State = BoostState.NotInstalled;
            window.RefreshAll();
            Photograph(window, "sortie-sans-boost-" + zoom * 100);
            window.StartTest();
            for (int i = 0; i < 20; i++) { Thread.Sleep(20); Application.DoEvents(); }
            Photograph(window, "micro-" + zoom * 100);
            window.ShowPage(Page.Apps);
            Photograph(window, "applications-" + zoom * 100);
        }, zoom);

        [Fact]
        public void One_click_installs_the_boost() => InWindow((window, sound) =>
        {
            sound.State = BoostState.NotInstalled;
            window.RefreshAll();
            var install = Button(window, "Installer");
            install.PerformClick();
            Application.DoEvents();
            Assert.False(install.Visible);
            sound.State = BoostState.Impossible;
            window.RefreshAll();
            Assert.DoesNotContain(Find<FlatButton>(window), b => b.Visible && b == install);
        });

        [Fact]
        public void A_click_makes_a_device_active() => InWindow((window, sound) =>
        {
            Find<DeviceRow>(window).Single(r => r.Text == "LG ULTRAGEAR").PerformClick();
            Assert.Equal("screen", sound.All[Flow.Output].Single(d => d.IsDefault).Id);
            Assert.False(Find<DeviceRow>(window).Single(r => r.Text == "Casque").Enabled); // needs its cable
            Find<DeviceRow>(window).Single(r => r.Text == "WH-1000XM4").PerformClick();
            Assert.True(sound.All[Flow.Output].Single(d => d.Id == "headset").Connecting);
        });

        [Fact]
        public void Disconnected_devices_can_be_hidden_except_the_one_being_connected()
        {
            var devices = new FakeSound().All[Flow.Output];
            Assert.Equal(4, MainForm.Listed(devices, false).Count);
            Assert.Equal(2, MainForm.Listed(devices, true).Count);
            devices[2].Connecting = true;
            Assert.Equal(3, MainForm.Listed(devices, true).Count);
        }

        [Fact]
        public void The_microphone_is_closed_with_the_test_the_page_and_the_window() => InWindow((window, sound) =>
        {
            window.StartTest();
            Button(window, "Arrêter le test").PerformClick();
            Assert.True(sound.Test.Closed);
            window.StartTest();
            window.ShowPage(Page.Output);
            Assert.True(sound.Test.Closed);
            window.StartTest();
            Assert.False(sound.Test.Closed);
            window.Hide();
            Assert.True(sound.Test.Closed);
        });

        [Fact]
        public void Mic_boost_offers_the_levels_of_the_card() => InWindow((window, sound) =>
        {
            window.ShowPage(Page.Input);
            Assert.True(Button(window, "+20 dB").Chosen);
            Button(window, "+30 dB").PerformClick();
            Assert.Equal(30, sound.Boost.Current);
            Assert.True(Button(window, "+30 dB").Chosen);
            sound.Boost = null;
            window.RefreshAll();
            Assert.DoesNotContain(Find<FlatButton>(window), b => b.Text.EndsWith("dB"));
        });

        [Fact]
        public void A_program_that_closes_leaves_the_list() => InWindow((window, sound) =>
        {
            window.ShowPage(Page.Apps);
            sound.Programs.RemoveAt(0);
            window.RefreshAll();
            Assert.DoesNotContain(Find<Label>(window), l => l.Text == "Discord");
            Assert.Contains(Find<Label>(window), l => l.Text == "Firefox");
        });
    }

    internal static class Types
    {
        public static IEnumerable<Control> OfType(this Control control, Type type) => type.IsInstanceOfType(control) ? new[] { control } : new Control[0];
    }
}
