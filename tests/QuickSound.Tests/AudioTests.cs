using System;
using System.Linq;
using QuickSound.Audio;
using QuickSound.Tray;
using QuickSound.UI;
using Xunit;

namespace QuickSound.Tests
{
    public class AudioTests
    {
        [Theory]
        [InlineData("Microphone Boost", 0, 30, 10, true)]
        [InlineData("Amplification du microphone", 0, 36, 12, true)]
        [InlineData("", 0, 30, 10, true)]
        [InlineData("Master Volume", -17.25, 30, 0.75, false)]
        [InlineData("Volume", -96, 0, 1.5, false)]
        [InlineData("Boost", 0, 0, 0, false)]
        public void Recognises_a_microphone_boost(string name, float min, float max, float step, bool expected) =>
            Assert.Equal(expected, Hardware.IsBoost(name, min, max, step));

        [Fact]
        public void Offers_all_the_levels_or_five()
        {
            Assert.Equal(new float[] { 0, 10, 20, 30 }, Hardware.Levels(0, 30, 10));
            Assert.Equal(new float[] { 0, 12, 24, 36 }, Hardware.Levels(0, 36, 12));
            Assert.Equal(5, Hardware.Levels(0, 30, 1).Length);
            Assert.Equal(30, Hardware.Levels(0, 30, 1).Last());
            Assert.Equal(new float[] { 0, 20 }, Hardware.Levels(0, 20, 0));
        }

        [Fact]
        public void Judges_the_level_over_three_seconds()
        {
            var judge = new LevelJudge();
            Assert.Equal(MicLevel.Silent, judge.Add(0, 0));
            Assert.Equal(MicLevel.Weak, judge.Add(100, 0.01f));     // -40 dB
            Assert.Equal(MicLevel.Normal, judge.Add(200, 0.25f));   // -12 dB
            Assert.Equal(MicLevel.Normal, judge.Add(2000, 0));      // a pause in the sentence
            Assert.Equal(MicLevel.Saturated, judge.Add(3000, 1));
            Assert.Equal(MicLevel.Silent, judge.Add(6100, 0));
        }

        [Fact]
        public void The_clock_of_windows_may_wrap_around_during_a_test()
        {
            var judge = new LevelJudge();
            judge.Add(int.MaxValue, 1);
            Assert.Equal(MicLevel.Saturated, judge.Add(unchecked(int.MaxValue + 100), 0));
            Assert.Equal(MicLevel.Silent, judge.Add(unchecked(int.MaxValue + 4000), 0));
        }

        [Fact]
        public void Our_line_leaves_the_settings_of_equalizer_apo() =>
            Assert.Equal("Preamp: -3 dB\r\nInclude: mine.txt", SoundBoost.RemoveInclude("Include: QuickSound.txt\r\nPreamp: -3 dB\r\nInclude: mine.txt"));

        [Fact]
        public void Small_movements_of_the_wheel_add_up()
        {
            int rest = 50;
            Assert.Equal(0, WheelWatcher.Notches(ref rest));
            rest += 80;
            Assert.Equal(1, WheelWatcher.Notches(ref rest));
            Assert.Equal(10, rest);
            rest = -250;
            Assert.Equal(-2, WheelWatcher.Notches(ref rest));
        }

        [Fact]
        public void The_icon_shows_more_waves_when_louder() =>
            Assert.Equal(new[] { 0, 1, 1, 2, 3, 3 }, new[] { 0, 1, 33, 50, 67, 100 }.Select(SpeakerIcon.Waves));
    }
}
