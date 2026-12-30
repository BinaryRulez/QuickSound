using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;

namespace QuickSound.Audio
{
    internal enum Flow { Output = 0, Input = 1 }

    internal sealed class AudioDevice
    {
        public string Id;
        public string Name;     // what the user recognises: "Haut-parleurs", "WH-1000XM4"
        public string Detail;   // the other half of the Windows name: "Realtek(R) Audio", "Casque"
        public bool Connected, IsDefault, IsBluetooth, Connecting;

        /// <summary>Only a Bluetooth device can be connected from here; an unplugged one needs its cable.</summary>
        public bool CanUse => Connected || IsBluetooth;
    }

    internal sealed class AppVolume
    {
        public string Key, Name;
        public Image Icon;
        public int Percent;
        public bool Muted;
    }

    /// <summary>The "microphone boost" of a sound card: an amplifier with a few fixed steps, in decibels.</summary>
    internal sealed class MicBoost
    {
        public float[] Levels;
        public float Current;
    }

    internal enum BoostState { Impossible, NotInstalled, NotOnThisDevice, Ready }

    internal interface IMicTest : IDisposable
    {
        /// <summary>The highest level since the last call, from 0 to 1.</summary>
        float TakePeak();
        /// <summary>The user hears the microphone.</summary>
        bool Listen { get; set; }
        /// <summary>Why the test has stopped, or null.</summary>
        Exception Error { get; }
    }

    /// <summary>Everything the window and the menu need from Windows. The tests replace it.</summary>
    internal interface ISound
    {
        List<AudioDevice> Devices(Flow flow);
        /// <summary>Makes it the active device, for calls too. A Bluetooth device is connected first.</summary>
        void Use(AudioDevice device);
        /// <summary>To be called regularly: finishes what <see cref="Use"/> has started.</summary>
        void Tick();

        /// <returns>False when there is no device.</returns>
        bool TryGetVolume(Flow flow, out int percent, out bool muted);
        void SetVolume(Flow flow, int percent);
        void SetMuted(Flow flow, bool muted);

        /// <summary>Null when the active microphone has none.</summary>
        MicBoost GetMicBoost();
        void SetMicBoost(float decibels);

        List<AppVolume> Apps();
        void SetAppVolume(string key, int percent);
        void SetAppMuted(string key, bool muted);

        BoostState GetBoostState();
        void SetBoost(int percent);
        /// <summary>Installs what the boost needs, or turns it on for new outputs. Windows asks for administrator rights.</summary>
        Task InstallBoost();

        IMicTest StartMicTest();
    }
}
