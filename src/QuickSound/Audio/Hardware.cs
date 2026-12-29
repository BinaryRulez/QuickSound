using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickSound.Audio
{
    /// <summary>What Windows only gives access to through the inside of the sound card.</summary>
    internal static class Hardware
    {
        // ---- Microphone boost ----

        /// <summary>Follows the signal back from Windows to the microphone, and returns the first boost on the way; null if there is none.</summary>
        public static IAudioVolumeLevel FindMicBoost(IMMDevice microphone)
        {
            if (microphone.Activate<IDeviceTopology>().GetConnector(0).GetConnectedTo(out var card) != 0) return null;
            var seen = new HashSet<string>();
            var next = new Queue<IPart>();
            next.Enqueue((IPart)card);
            while (next.Count > 0 && seen.Count < 100)
            {
                var part = next.Dequeue();
                if (!seen.Add(part.GetGlobalId())) continue;
                var level = part.Activate<IAudioVolumeLevel>();
                if (level != null && level.GetChannelCount() > 0)
                {
                    level.GetLevelRange(0, out float min, out float max, out float step);
                    if (IsBoost(part.GetName(), min, max, step)) return level;
                }
                if (part.EnumPartsIncoming(out var before) == 0 && before != null)
                    for (int i = 0; i < before.GetCount(); i++) next.Enqueue(before.GetPart(i));
                // A card is often made of two halves, joined by a pair of connectors.
                else if (part is IConnector connector && connector.GetConnectedTo(out var other) == 0 && other != null) next.Enqueue((IPart)other);
            }
            return null;
        }

        /// <summary>A normal volume goes far below 0 dB in small steps. A boost only amplifies, in steps of 10 dB or so.</summary>
        internal static bool IsBoost(string name, float min, float max, float step)
        {
            if (max < 5 || max <= min) return false;
            bool named = new[] { "boost", "amplif" }.Any(word => (name ?? "").IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
            return named || min >= 0 && step >= 5;
        }

        /// <summary>The levels to offer: all of them, or five when there are many.</summary>
        internal static float[] Levels(float min, float max, float step)
        {
            const int Most = 5;
            int count = step > 0 ? (int)Math.Floor((max - min) / step + 0.01) + 1 : 2;
            if (step <= 0) step = max - min;
            if (count <= Most) return Enumerable.Range(0, count).Select(i => min + i * step).ToArray();
            return Enumerable.Range(0, Most).Select(i => min + (float)Math.Round(i * (count - 1) / (Most - 1.0)) * step).ToArray();
        }

        // ---- Bluetooth ----

        /// <summary>Asks the Bluetooth driver to connect the device. Slow: not to be called by the window.</summary>
        public static void ConnectBluetooth(string id)
        {
            var enumerator = Com.Enumerator();
            var topology = enumerator.GetDevice(id).Activate<IDeviceTopology>();
            string driver = topology.GetConnector(0).GetDeviceIdConnectedTo();
            var control = enumerator.GetDevice(driver).Activate<IKsControl>();
            const int Reconnect = 0, Get = 1;
            var property = new KsProperty { Set = new Guid("7FA06C40-B8F6-4C7E-8556-E8C33A12E54D"), Id = Reconnect, Flags = Get };
            control.KsProperty(ref property, System.Runtime.InteropServices.Marshal.SizeOf(property), IntPtr.Zero, 0, out _);
        }
    }
}
