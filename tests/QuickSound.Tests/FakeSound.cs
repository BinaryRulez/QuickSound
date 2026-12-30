using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using QuickSound.Audio;

namespace QuickSound.Tests
{
    /// <summary>A PC with made-up devices and programs.</summary>
    internal sealed class FakeSound : ISound
    {
        public readonly Dictionary<Flow, List<AudioDevice>> All = new Dictionary<Flow, List<AudioDevice>>
        {
            [Flow.Output] = new List<AudioDevice>
            {
                new AudioDevice { Id = "speakers", Name = "Haut-parleurs", Detail = "Realtek(R) Audio", Connected = true, IsDefault = true },
                new AudioDevice { Id = "screen", Name = "LG ULTRAGEAR", Detail = "NVIDIA High Definition Audio", Connected = true },
                new AudioDevice { Id = "headset", Name = "WH-1000XM4", Detail = "Casque", IsBluetooth = true },
                new AudioDevice { Id = "jack", Name = "Casque", Detail = "Realtek(R) Audio" },
            },
            [Flow.Input] = new List<AudioDevice>
            {
                new AudioDevice { Id = "mic", Name = "Réseau de microphones", Detail = "Realtek(R) Audio", Connected = true, IsDefault = true },
                new AudioDevice { Id = "usb", Name = "Microphone", Detail = "Blue Snowball", Connected = true },
                new AudioDevice { Id = "headset-mic", Name = "WH-1000XM4", Detail = "Casque", IsBluetooth = true },
            },
        };
        public readonly List<AppVolume> Programs = new List<AppVolume>
        {
            new AppVolume { Key = "discord", Name = "Discord", Percent = 80, Icon = SystemIcons.Application.ToBitmap() },
            new AppVolume { Key = "firefox", Name = "Firefox", Percent = 100, Icon = SystemIcons.Application.ToBitmap() },
            new AppVolume { Key = "game", Name = "The Witcher 3", Percent = 45, Icon = SystemIcons.Application.ToBitmap() },
            new AppVolume { Key = "", Name = "Sons système", Percent = 30, Muted = true },
        };
        public readonly int[] Percent = { 42, 85 };
        public readonly bool[] Muted = new bool[2];
        public MicBoost Boost = new MicBoost { Levels = new float[] { 0, 10, 20, 30 }, Current = 20 };
        public BoostState State = BoostState.Ready;
        public int SoundBoost = 100;
        public FakeTest Test;

        public List<AudioDevice> Devices(Flow flow) => All[flow];
        public void Use(AudioDevice device)
        {
            var list = All.Values.First(l => l.Contains(device));
            if (!device.Connected) device.Connecting = true;
            else foreach (var other in list) other.IsDefault = other == device;
        }
        public void Tick() { }
        public bool TryGetVolume(Flow flow, out int percent, out bool muted)
        {
            percent = Percent[(int)flow];
            muted = Muted[(int)flow];
            return true;
        }
        public void SetVolume(Flow flow, int percent) => Percent[(int)flow] = percent;
        public void SetMuted(Flow flow, bool muted) => Muted[(int)flow] = muted;
        public MicBoost GetMicBoost() => Boost;
        public void SetMicBoost(float decibels) => Boost.Current = decibels;
        public List<AppVolume> Apps() => Programs;
        public void SetAppVolume(string key, int percent) => Programs.Single(p => p.Key == key).Percent = percent;
        public void SetAppMuted(string key, bool muted) => Programs.Single(p => p.Key == key).Muted = muted;
        public BoostState GetBoostState() => State;
        public void SetBoost(int percent) => SoundBoost = percent;
        public Task InstallBoost()
        {
            State = BoostState.Ready;
            return Task.CompletedTask;
        }
        public IMicTest StartMicTest() => Test = new FakeTest();

        internal sealed class FakeTest : IMicTest
        {
            public float Peak = 0.25f;
            public bool Closed;
            public float TakePeak() => Peak;
            public bool Listen { get; set; }
            public Exception Error { get; set; }
            public void Dispose() => Closed = true;
        }
    }
}
