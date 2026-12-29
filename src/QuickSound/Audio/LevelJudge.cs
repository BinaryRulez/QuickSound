using System;
using System.Collections.Generic;
using System.Linq;

namespace QuickSound.Audio
{
    internal enum MicLevel { Silent, Weak, Normal, Saturated }

    /// <summary>Says whether a microphone is loud enough, from its peaks over the last seconds: speech has pauses.</summary>
    internal sealed class LevelJudge
    {
        // Decibels below the loudest sound that can be recorded (0 dB).
        public const float Floor = -60, WeakFrom = -50, NormalFrom = -26, SaturatedFrom = -0.5f;
        private const int WindowMs = 3000;

        private readonly Queue<(int Time, float Level)> _peaks = new Queue<(int, float)>();

        public MicLevel Add(int time, float peak)
        {
            _peaks.Enqueue((time, Decibels(peak)));
            while (time - _peaks.Peek().Time > WindowMs) _peaks.Dequeue();
            float loudest = _peaks.Max(p => p.Level);
            return loudest >= SaturatedFrom ? MicLevel.Saturated : loudest >= NormalFrom ? MicLevel.Normal : loudest >= WeakFrom ? MicLevel.Weak : MicLevel.Silent;
        }

        public static float Decibels(float peak) => peak <= 0.001f ? Floor : (float)(20 * Math.Log10(peak));

        /// <summary>Position on the bar, from 0 to 1.</summary>
        public static float Position(float decibels) => Math.Max(0, Math.Min(1, 1 - decibels / Floor));
    }
}
