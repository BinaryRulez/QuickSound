using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using static QuickSound.Texts;

namespace QuickSound.Audio
{
    internal sealed class WindowsSound : ISound
    {
        private const int Active = 1, Unplugged = 8;
        private const int BluetoothTimeoutMs = 20000;
        private static readonly PropertyKey
            EndpointName = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 2),   // "Haut-parleurs"
            CardName = new PropertyKey("026E516E-B814-414B-83CD-856D6FEF4822", 2),       // "Realtek(R) Audio"
            Bus = new PropertyKey("A45C254E-DF1C-4EFD-8020-67D146A850E0", 24);           // "HDAUDIO", "BTHENUM"

        private readonly IMMDeviceEnumerator _enumerator = Com.Enumerator();
        private readonly Dictionary<string, List<ISimpleAudioVolume>> _apps = new Dictionary<string, List<ISimpleAudioVolume>>();
        private readonly Dictionary<string, (string Name, Image Icon)> _programs = new Dictionary<string, (string, Image)>();
        private string _boostOwner; // the microphone that _micBoost belongs to
        private IAudioVolumeLevel _micBoost;
        private string _connecting; // the Bluetooth device being connected
        private int _connectingSince;

        // ---- Devices ----

        public List<AudioDevice> Devices(Flow flow)
        {
            var devices = new List<AudioDevice>();
            try
            {
                string active = _enumerator.Default(flow)?.GetId();
                var all = _enumerator.EnumAudioEndpoints(flow, Active | Unplugged);
                for (int i = all.GetCount() - 1; i >= 0; i--)
                {
                    try { devices.Add(Read(all.Item(i), active)); }
                    catch (Exception ex) when (Com.IsFailure(ex)) { } // removed in the meantime
                }
            }
            catch (Exception ex) when (Com.IsFailure(ex)) { } // the audio service is restarting
            return devices.OrderByDescending(d => d.Connected).ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(d => d.Id).ToList();
        }

        private AudioDevice Read(IMMDevice device, string active)
        {
            const int ReadOnly = 0;
            var store = device.OpenPropertyStore(ReadOnly);
            string id = device.GetId(), name = store.ReadText(EndpointName) ?? "?", card = store.ReadText(CardName) ?? "";
            bool isBluetooth = (store.ReadText(Bus) ?? "").StartsWith("BTH", StringComparison.OrdinalIgnoreCase);
            // "Casque" says nothing about a Bluetooth headset: its own name comes first.
            bool swap = isBluetooth && card != "";
            return new AudioDevice
            {
                Id = id, Name = swap ? card : name, Detail = swap ? name : card, IsBluetooth = isBluetooth,
                Connected = device.GetState() == Active, IsDefault = id == active, Connecting = id == _connecting,
            };
        }

        public void Use(AudioDevice device)
        {
            if (device.Connected)
            {
                _connecting = null;
                MakeDefault(device.Id);
            }
            else if (device.IsBluetooth)
            {
                _connecting = device.Id;
                _connectingSince = Environment.TickCount;
                // The outcome is read from the state of the device, in Tick.
                Task.Run(() => Hardware.ConnectBluetooth(device.Id)).ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted);
            }
        }

        public void Tick()
        {
            if (_connecting == null) return;
            try
            {
                if (_enumerator.GetDevice(_connecting).GetState() == Active) MakeDefault(_connecting);
                else if (Environment.TickCount - _connectingSince < BluetoothTimeoutMs) return;
            }
            catch (Exception ex) when (Com.IsFailure(ex)) { }
            _connecting = null;
        }

        private static void MakeDefault(string id)
        {
            try
            {
                var policy = (IPolicyConfig)new PolicyConfigClient();
                for (int role = 0; role < 3; role++) policy.SetDefaultEndpoint(id, role); // sounds, music, calls
            }
            catch (Exception ex) when (Com.IsFailure(ex)) { } // unplugged in the meantime
        }

        // ---- Volume ----

        /// <summary>The device is looked up each time, so that a change is followed at once.</summary>
        private IAudioEndpointVolume Endpoint(Flow flow) => _enumerator.Default(flow)?.Activate<IAudioEndpointVolume>();

        public bool TryGetVolume(Flow flow, out int percent, out bool muted)
        {
            percent = 0;
            muted = false;
            try
            {
                var endpoint = Endpoint(flow);
                if (endpoint == null) return false;
                percent = ToPercent(endpoint.GetMasterVolumeLevelScalar());
                muted = endpoint.GetMute();
                return true;
            }
            catch (Exception ex) when (Com.IsFailure(ex)) { return false; }
        }

        public void SetVolume(Flow flow, int percent)
        {
            try { Endpoint(flow)?.SetMasterVolumeLevelScalar(ToLevel(percent), ref Com.NoContext); }
            catch (Exception ex) when (Com.IsFailure(ex)) { }
        }

        public void SetMuted(Flow flow, bool muted)
        {
            try { Endpoint(flow)?.SetMute(muted, ref Com.NoContext); }
            catch (Exception ex) when (Com.IsFailure(ex)) { }
        }

        private static int ToPercent(float level) => (int)Math.Round(level * 100);
        private static float ToLevel(int percent) => Math.Max(0, Math.Min(100, percent)) / 100f;

        // ---- Microphone boost ----

        private IAudioVolumeLevel FindMicBoost()
        {
            var microphone = _enumerator.Default(Flow.Input);
            string id = microphone?.GetId();
            if (id == _boostOwner) return _micBoost;
            _micBoost = null;
            _boostOwner = id;
            if (microphone != null) _micBoost = Hardware.FindMicBoost(microphone);
            return _micBoost;
        }

        public MicBoost GetMicBoost()
        {
            try
            {
                var boost = FindMicBoost();
                if (boost == null) return null;
                boost.GetLevelRange(0, out float min, out float max, out float step);
                return new MicBoost { Levels = Hardware.Levels(min, max, step), Current = boost.GetLevel(0) };
            }
            catch (Exception ex) when (Com.IsFailure(ex)) { return null; } // a driver without a usable description
        }

        public void SetMicBoost(float decibels)
        {
            try { FindMicBoost()?.SetLevelUniform(decibels, ref Com.NoContext); }
            catch (Exception ex) when (Com.IsFailure(ex)) { }
        }

        // ---- Programs ----

        public List<AppVolume> Apps()
        {
            var apps = new Dictionary<string, AppVolume>();
            _apps.Clear();
            int self = Process.GetCurrentProcess().Id;
            try
            {
                var outputs = _enumerator.EnumAudioEndpoints(Flow.Output, Active);
                for (int i = 0; i < outputs.GetCount(); i++)
                {
                    var sessions = outputs.Item(i).Activate<IAudioSessionManager2>().GetSessionEnumerator();
                    for (int j = 0; j < sessions.GetCount(); j++)
                    {
                        try
                        {
                            object session = sessions.GetSession(j);
                            var control = (IAudioSessionControl2)session;
                            const int Expired = 2;
                            if (control.GetState() == Expired) continue;
                            bool isSystem = control.IsSystemSoundsSession() == 0;
                            control.GetProcessId(out int process);
                            if (!isSystem && (process == 0 || process == self)) continue;
                            Add(apps, isSystem ? "" : PathOf(process), (ISimpleAudioVolume)session);
                        }
                        catch (Exception ex) when (Com.IsFailure(ex)) { } // the program has just closed
                    }
                }
            }
            catch (Exception ex) when (Com.IsFailure(ex)) { }
            return apps.Values.OrderBy(a => a.Key == "").ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        private void Add(Dictionary<string, AppVolume> apps, string path, ISimpleAudioVolume volume)
        {
            if (path == null) return;
            int percent = ToPercent(volume.GetMasterVolume());
            bool muted = volume.GetMute();
            if (!_apps.TryGetValue(path, out var volumes)) _apps[path] = volumes = new List<ISimpleAudioVolume>();
            volumes.Add(volume);
            if (apps.TryGetValue(path, out var app))
            {
                // Several streams of one program: they move together.
                app.Percent = Math.Max(app.Percent, percent);
                app.Muted &= muted;
                return;
            }
            var program = path == "" ? (T("Sons système", "System sounds"), null) : Describe(path);
            apps[path] = new AppVolume { Key = path, Name = program.Item1, Icon = program.Item2, Percent = percent, Muted = muted };
        }

        private (string, Image) Describe(string path)
        {
            if (_programs.TryGetValue(path, out var known)) return known;
            string name = null;
            Image icon = null;
            try
            {
                name = FileVersionInfo.GetVersionInfo(path).FileDescription;
                using (var found = Icon.ExtractAssociatedIcon(path)) icon = found?.ToBitmap();
            }
            catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is UnauthorizedAccessException) { }
            if (string.IsNullOrWhiteSpace(name)) name = Path.GetFileNameWithoutExtension(path);
            return _programs[path] = (name.Trim(), icon);
        }

        private void ForApp(string key, Action<ISimpleAudioVolume> action)
        {
            if (!_apps.TryGetValue(key, out var volumes)) return;
            foreach (var volume in volumes)
            {
                try { action(volume); }
                catch (Exception ex) when (Com.IsFailure(ex)) { } // the program has just closed
            }
        }

        public void SetAppVolume(string key, int percent) => ForApp(key, v => v.SetMasterVolume(ToLevel(percent), ref Com.NoContext));
        public void SetAppMuted(string key, bool muted) => ForApp(key, v => v.SetMute(muted, ref Com.NoContext));

        private static string PathOf(int process)
        {
            const int QueryLimited = 0x1000; // enough, even for a program run as administrator
            IntPtr handle = OpenProcess(QueryLimited, false, process);
            if (handle == IntPtr.Zero) return null;
            try
            {
                var path = new StringBuilder(1024);
                int length = path.Capacity;
                return QueryFullProcessImageName(handle, 0, path, ref length) ? path.ToString() : null;
            }
            finally { CloseHandle(handle); }
        }

        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(int access, bool inherit, int process);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int length);

        // ---- Sound boost and microphone test ----

        public BoostState GetBoostState()
        {
            try
            {
                string id = _enumerator.Default(Flow.Output)?.GetId();
                return id == null ? BoostState.NotInstalled : SoundBoost.State(id);
            }
            catch (Exception ex) when (Com.IsFailure(ex)) { return BoostState.NotInstalled; }
        }

        public void SetBoost(int percent)
        {
            try { SoundBoost.Set(percent); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { } // being read: the next change will do
        }

        public IMicTest StartMicTest() => new MicTest();
    }
}
