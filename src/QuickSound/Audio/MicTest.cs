using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace QuickSound.Audio
{
    /// <summary>Records the active microphone, measures it, and plays it back on request. Nothing is kept.</summary>
    internal sealed class MicTest : IMicTest
    {
        private const uint EventCallback = 0x00040000, NoPersist = 0x00080000, BestConversion = 0x08000000, AutoConvert = 0x80000000;
        private const int Silent = 2;
        private const long Second = 10000000; // in units of 100 ns

        private readonly Thread _thread;
        private readonly object _lock = new object();
        private volatile bool _stop, _listen;
        private volatile Exception _error;
        private float _peak;

        public MicTest()
        {
            _thread = new Thread(Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Microphone" };
            _thread.SetApartmentState(ApartmentState.MTA);
            _thread.Start();
        }

        public bool Listen { get => _listen; set => _listen = value; }
        public Exception Error => _error;

        public float TakePeak()
        {
            lock (_lock)
            {
                float peak = _peak;
                _peak = 0;
                return peak;
            }
        }

        public void Dispose()
        {
            _stop = true;
            _thread.Join(1000); // the microphone is free when the test is closed
        }

        private void Run()
        {
            Player player = null;
            IAudioClient client = null;
            IntPtr format = IntPtr.Zero;
            try
            {
                var enumerator = Com.Enumerator();
                var device = enumerator.Default(Flow.Input) ?? throw new InvalidOperationException(Texts.T("aucun micro", "no microphone"));
                client = device.Activate<IAudioClient>();
                format = client.GetMixFormat();
                int channels = Marshal.ReadInt16(format, 2), rate = Marshal.ReadInt32(format, 4), bits = Marshal.ReadInt16(format, 14);
                if (bits != 32) throw new NotSupportedException(bits + " bits"); // Windows always mixes in 32-bit floating point
                using (var ready = new AutoResetEvent(false))
                {
                    client.Initialize(0, EventCallback | NoPersist, Second / 10, 0, format, IntPtr.Zero);
                    client.SetEventHandle(ready.SafeWaitHandle.DangerousGetHandle());
                    var capture = client.GetService<IAudioCaptureClient>();
                    client.Start();
                    while (!_stop)
                    {
                        ready.WaitOne(100);
                        if (_listen && player == null) player = new Player(enumerator, rate);
                        if (!_listen && player != null)
                        {
                            player.Dispose();
                            player = null;
                        }
                        while (!_stop && capture.GetNextPacketSize() > 0)
                        {
                            Marshal.ThrowExceptionForHR(capture.GetBuffer(out var data, out int frames, out int flags, out _, out _));
                            if (frames == 0) break;
                            var samples = new float[frames * channels];
                            if ((flags & Silent) == 0) Marshal.Copy(data, samples, 0, samples.Length);
                            capture.ReleaseBuffer(frames);
                            Measure(samples);
                            player?.Play(samples, channels);
                        }
                    }
                    client.Stop();
                    GC.KeepAlive(ready);
                }
            }
            catch (Exception ex) { _error = ex; } // unplugged, refused by the privacy settings, used by another program…
            finally
            {
                player?.Dispose();
                if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
                if (client != null) Marshal.ReleaseComObject(client);
            }
        }

        private void Measure(float[] samples)
        {
            float peak = 0;
            foreach (float sample in samples) peak = Math.Max(peak, Math.Abs(sample));
            lock (_lock) _peak = Math.Max(_peak, peak);
        }

        /// <summary>Plays the microphone on the active output, about 30 ms late.</summary>
        private sealed class Player : IDisposable
        {
            private readonly IAudioClient _client;
            private readonly IAudioRenderClient _render;
            private readonly int _capacity, _lead, _most;
            private readonly Queue<float> _waiting = new Queue<float>();

            public Player(IMMDeviceEnumerator enumerator, int rate)
            {
                var device = enumerator.Default(Flow.Output) ?? throw new InvalidOperationException(Texts.T("aucune sortie audio", "no audio output"));
                _client = device.Activate<IAudioClient>();
                IntPtr format = Marshal.AllocCoTaskMem(18);
                try
                {
                    // WAVEFORMATEX: stereo, 32-bit floating point, at the rate of the microphone. Windows converts it.
                    Marshal.WriteInt16(format, 0, 3);
                    Marshal.WriteInt16(format, 2, 2);
                    Marshal.WriteInt32(format, 4, rate);
                    Marshal.WriteInt32(format, 8, rate * 8);
                    Marshal.WriteInt16(format, 12, 8);
                    Marshal.WriteInt16(format, 14, 32);
                    Marshal.WriteInt16(format, 16, 0);
                    _client.Initialize(0, AutoConvert | BestConversion | NoPersist, Second / 10, 0, format, IntPtr.Zero);
                }
                finally { Marshal.FreeCoTaskMem(format); }
                _capacity = _client.GetBufferSize();
                _lead = rate / 50;
                _most = rate / 10;
                _render = _client.GetService<IAudioRenderClient>();
                _client.Start();
            }

            public void Play(float[] samples, int channels)
            {
                for (int i = 0; i + channels <= samples.Length; i += channels)
                {
                    float sum = 0;
                    for (int c = 0; c < channels; c++) sum += samples[i + c];
                    _waiting.Enqueue(sum / channels);
                }
                while (_waiting.Count > _most) _waiting.Dequeue(); // never late by more than a tenth of a second

                int queued = _client.GetCurrentPadding();
                int gap = queued == 0 ? _lead : 0; // ran dry: a short silence first, or it would crackle all the time
                int frames = Math.Min(_waiting.Count + gap, _capacity - queued);
                if (frames <= gap) return;
                var stereo = new float[frames * 2];
                for (int i = gap; i < frames; i++) stereo[2 * i] = stereo[2 * i + 1] = _waiting.Dequeue();
                Marshal.Copy(stereo, 0, _render.GetBuffer(frames), stereo.Length);
                _render.ReleaseBuffer(frames, 0);
            }

            public void Dispose()
            {
                try { _client.Stop(); }
                catch (Exception ex) when (Com.IsFailure(ex)) { } // the output is gone
                Marshal.ReleaseComObject(_client);
            }
        }
    }
}
