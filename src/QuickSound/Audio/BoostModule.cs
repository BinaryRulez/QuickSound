using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace QuickSound.Audio
{
    /// <summary>
    /// Puts SoundBoost.dll (src/SoundBoost, carried inside this exe) into the sound engine of Windows, and takes it out.
    /// Everything that changes something here needs administrator rights: see <c>--boost-on</c> and <c>--boost-off</c>.
    /// </summary>
    internal static class BoostModule
    {
        private const string Id = "{BD9C1C32-6C3F-4B1C-9E0D-5F2A7E9B41D6}"; // also in SoundBoost.cpp
        private const string FileName = "SoundBoost1.dll"; // another number for another module: the installed one is then replaced
        private const string ClassKey = @"SOFTWARE\Classes\CLSID\" + Id, EngineKey = @"SOFTWARE\Classes\AudioEngine\AudioProcessingObjects\" + Id;
        private const string OwnKey = @"SOFTWARE\QuickSound", BoostKey = OwnKey + @"\Boost", DevicesKey = BoostKey + @"\Devices";
        private const string AudioKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Audio", AnyModule = "DisableProtectedAudioDG";
        private const string OutputsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";

        // The effects of an output, named by Windows in three generations. Up to Windows 8: 1 and 2. Since: 5, 6 and 7, one for each stage
        // (stream, mode, endpoint). Since Windows 10: 13, 14 and 15, the same stages, each with a list instead of a single effect.
        private const string Effect = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},", Modes = "{d3993a3f-99c2-4402-b5ec-a92a0367664b},";
        private const string NormalMode = "{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}";
        private const string EffectsOff = "{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},5";
        private const string CombinedBluetooth = "{b3f8fa53-0004-438e-9003-51a46e139bfc},41"; // Windows 11: such an output has no endpoint stage

        private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "QuickSound");
        private static string Library => Path.Combine(Folder, FileName);

        /// <summary>Compiled for 64-bit Intel and AMD processors, and only when the C++ tools were there.</summary>
        public static bool Exists => RuntimeInformation.OSArchitecture == Architecture.X64 && Assembly.GetExecutingAssembly().GetManifestResourceInfo("SoundBoost.dll") != null;

        private static RegistryKey Open(string path) => Registry.LocalMachine.OpenSubKey(path);

        public static bool IsInstalled
        {
            get
            {
                using (var file = Open(ClassKey + @"\InprocServer32"))
                using (var audio = Open(AudioKey))
                    return string.Equals(file?.GetValue(null) as string, Library, StringComparison.OrdinalIgnoreCase) && File.Exists(Library) && audio?.GetValue(AnyModule) is int any && any == 1;
            }
        }

        /// <param name="device">"{guid}". A new driver may have taken the module out.</param>
        public static bool IsOn(string device)
        {
            using (var effects = Open(OutputsKey + "\\" + device + @"\FxProperties"))
                return effects != null && new[] { 14, 15 }.Any(stage => Contains(List(effects, Effect + stage)));
        }

        /// <summary>What the module applies. Any user may change it.</summary>
        public static void Set(int percent)
        {
            using (var key = Registry.LocalMachine.OpenSubKey(BoostKey, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.SetValue | RegistryRights.QueryValues))
                key?.SetValue("Percent", percent, RegistryValueKind.DWord);
        }

        // ---- With administrator rights ----

        /// <summary>Installs the module, on every output that Windows knows and has seen lately. The sound stops for a few seconds.</summary>
        public static void Install() => WithoutSound(() =>
        {
            Directory.CreateDirectory(Folder);
            using (var source = Assembly.GetExecutingAssembly().GetManifestResourceStream("SoundBoost.dll"))
            using (var content = new MemoryStream())
            {
                source.CopyTo(content);
                Retry(() => File.WriteAllBytes(Library, content.ToArray()));
            }

            using (var key = Registry.LocalMachine.CreateSubKey(ClassKey)) key.SetValue(null, "QuickSound");
            using (var key = Registry.LocalMachine.CreateSubKey(ClassKey + @"\InprocServer32"))
            {
                key.SetValue(null, Library);
                key.SetValue("ThreadingModel", "Both");
            }
            using (var key = Registry.LocalMachine.CreateSubKey(EngineKey))
            {
                key.SetValue("FriendlyName", "QuickSound");
                key.SetValue("Copyright", "BinaryRulez");
                foreach (var value in new Dictionary<string, int>
                {
                    ["MajorVersion"] = 1, ["MinorVersion"] = 0, ["Flags"] = 15, ["MinInputConnections"] = 1, ["MaxInputConnections"] = 1,
                    ["MinOutputConnections"] = 1, ["MaxOutputConnections"] = 1, ["MaxInstances"] = -1, ["NumAPOInterfaces"] = 1,
                }) key.SetValue(value.Key, value.Value, RegistryValueKind.DWord);
                key.SetValue("APOInterface0", "{FD7F2B29-24D0-4B5C-B177-592C39F9CA10}");
            }

            using (var key = Registry.LocalMachine.CreateSubKey(BoostKey))
            {
                var access = key.GetAccessControl();
                var users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
                access.AddAccessRule(new RegistryAccessRule(users, RegistryRights.ReadKey | RegistryRights.SetValue, AccessControlType.Allow)); // this key only
                key.SetAccessControl(access);
                if (key.GetValue("Percent") == null) key.SetValue("Percent", 100, RegistryValueKind.DWord);
            }
            // Without this Windows only loads the modules that Microsoft has signed.
            using (var audio = Registry.LocalMachine.CreateSubKey(AudioKey))
            using (var own = Registry.LocalMachine.CreateSubKey(DevicesKey))
            {
                bool already = audio.GetValue(AnyModule) is int any && any == 1;
                if (!already) own.SetValue(AnyModule, 1, RegistryValueKind.DWord); // ours to undo
                audio.SetValue(AnyModule, 1, RegistryValueKind.DWord);
            }

            using (var outputs = Open(OutputsKey))
                foreach (string device in outputs.GetSubKeyNames())
                    using (var output = outputs.OpenSubKey(device))
                    {
                        const int NotPresent = 4;
                        if (output.GetValue("DeviceState") is int state && (state & NotPresent) == 0) TurnOn(device);
                    }
        });

        /// <summary>Puts everything back.</summary>
        public static void Uninstall() => WithoutSound(() =>
        {
            bool restore = false;
            using (var own = Open(DevicesKey))
            {
                restore = own?.GetValue(AnyModule) != null;
                foreach (string device in own?.GetSubKeyNames() ?? new string[0]) TurnOff(device);
            }
            using (var other = Open(@"SOFTWARE\EqualizerAPO")) restore &= other == null; // needs it too
            if (restore)
                using (var audio = Registry.LocalMachine.CreateSubKey(AudioKey)) audio.DeleteValue(AnyModule, false);
            Registry.LocalMachine.DeleteSubKeyTree(EngineKey, false);
            Registry.LocalMachine.DeleteSubKeyTree(ClassKey, false);
            Registry.LocalMachine.DeleteSubKeyTree(OwnKey, false);
            if (Directory.Exists(Folder)) Retry(() => Directory.Delete(Folder, true));
        });

        private static void TurnOn(string device)
        {
            if (IsOn(device)) return;
            string path = OutputsKey + "\\" + device;
            bool isNew, combined;
            using (var effects = Open(path + @"\FxProperties")) isNew = effects == null;
            using (var properties = Open(path + @"\Properties")) combined = properties?.GetValue(CombinedBluetooth) != null;
            using (var effects = OpenProtected(path + @"\FxProperties"))
            using (var own = Registry.LocalMachine.CreateSubKey(DevicesKey + "\\" + device))
            {
                var added = new List<string>(own.GetValue("Added") as string[] ?? new string[0]);
                void Add(string name, string[] value)
                {
                    added.Add(name);
                    own.SetValue("Added", added.Distinct().ToArray(), RegistryValueKind.MultiString); // before the change: it can always be undone
                    effects.SetValue(name, value, RegistryValueKind.MultiString);
                }

                if (isNew) own.SetValue("NewKey", 1, RegistryValueKind.DWord);
                bool hasLists = new[] { 13, 14, 15 }.Any(stage => effects.GetValue(Effect + stage) != null);
                if (!hasLists)
                {
                    // Lists replace the single effects: those of the driver are kept by copying them.
                    bool isOld = new[] { 5, 6, 7 }.All(stage => effects.GetValue(Effect + stage) == null);
                    foreach (var (from, to) in isOld ? new[] { (1, 13), (2, 14) } : new[] { (5, 13), (6, 14), (7, 15) })
                    {
                        var single = List(effects, Effect + from);
                        if (single.Length > 0) Add(Effect + to, single);
                    }
                }
                int last = combined ? 14 : 15;
                string name = Effect + last, modes = Modes + (last - 8);
                var list = List(effects, name).Concat(new[] { Id }).ToArray();
                if (effects.GetValue(name) == null || added.Contains(name)) Add(name, list);
                else effects.SetValue(name, list, RegistryValueKind.MultiString);
                if (effects.GetValue(modes) == null) Add(modes, new[] { NormalMode });
                if (effects.GetValue(EffectsOff) is int off && off != 0)
                {
                    own.SetValue("EffectsOff", off, RegistryValueKind.DWord);
                    effects.DeleteValue(EffectsOff);
                }
            }
        }

        private static void TurnOff(string device)
        {
            string path = OutputsKey + "\\" + device;
            using (var output = Open(path)) if (output == null) return; // no longer exists
            using (var own = Open(DevicesKey + "\\" + device))
            {
                bool isOn = IsOn(device), isEmpty;
                if (!isOn) return; // a new driver has already put its own effects back
                using (var effects = OpenProtected(path + @"\FxProperties"))
                {
                    foreach (string name in own.GetValue("Added") as string[] ?? new string[0]) effects.DeleteValue(name, false);
                    foreach (string name in new[] { Effect + 14, Effect + 15 })
                    {
                        var list = List(effects, name);
                        if (Contains(list)) effects.SetValue(name, list.Where(id => !IsOurs(id)).ToArray(), RegistryValueKind.MultiString);
                    }
                    if (own.GetValue("EffectsOff") is int off) effects.SetValue(EffectsOff, off, RegistryValueKind.DWord);
                    isEmpty = effects.ValueCount == 0 && effects.SubKeyCount == 0;
                }
                if (isEmpty && own.GetValue("NewKey") != null)
                    using (var output = OpenProtected(path)) output.DeleteSubKey("FxProperties", false);
            }
        }

        private static string[] List(RegistryKey key, string name)
        {
            object value = key.GetValue(name);
            return (value as string[] ?? (value is string one ? new[] { one } : new string[0])).Where(id => id.Trim() != "").ToArray();
        }

        private static bool IsOurs(string id) => string.Equals(id, Id, StringComparison.OrdinalIgnoreCase);
        private static bool Contains(string[] list) => list.Any(IsOurs);

        /// <summary>Stops the sound of Windows meanwhile: its engine keeps the module open, and only reads the effects when it starts.</summary>
        private static void WithoutSound(Action action)
        {
            using (var audio = new ServiceController("AudioSrv"))
            {
                var others = audio.DependentServices.Where(s => s.Status == ServiceControllerStatus.Running).ToList();
                bool wasRunning = audio.Status != ServiceControllerStatus.Stopped;
                try
                {
                    if (wasRunning)
                    {
                        audio.Stop(); // and those that depend on it
                        audio.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
                    }
                    action();
                }
                finally
                {
                    if (wasRunning)
                    {
                        audio.Refresh();
                        if (audio.Status == ServiceControllerStatus.StopPending) audio.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
                        if (audio.Status == ServiceControllerStatus.Stopped) Retry(audio.Start);
                        audio.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(30));
                        foreach (var other in others)
                        {
                            try { other.Refresh(); if (other.Status == ServiceControllerStatus.Stopped) other.Start(); }
                            catch (InvalidOperationException) { } // started by another
                        }
                    }
                }
            }
        }

        private static void Retry(Action action)
        {
            for (int left = 40; ; left--)
            {
                try { action(); return; }
                catch (Exception ex) when (left > 0 && (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException)) { Thread.Sleep(250); }
            }
        }

        // ---- Keys that belong to Windows ----

        /// <summary>
        /// Opens or creates a key that even administrators may only read. The right to restore backups opens it
        /// for this once; taking its ownership, as others do, would leave it changed.
        /// </summary>
        internal static RegistryKey OpenProtected(string path)
        {
            Allow("SeBackupPrivilege");
            Allow("SeRestorePrivilege");
            const int BackupRestore = 4, AllAccess = 0xF003F, Use64Bit = 0x100;
            int error = RegCreateKeyEx(new IntPtr(unchecked((int)0x80000002)), path, 0, null, BackupRestore, AllAccess | Use64Bit, IntPtr.Zero, out var handle, out _);
            if (error != 0) throw new System.ComponentModel.Win32Exception(error);
            return RegistryKey.FromHandle(handle);
        }

        private static void Allow(string privilege)
        {
            const int AdjustAndQuery = 0x28, Enabled = 2;
            if (!OpenProcessToken(GetCurrentProcess(), AdjustAndQuery, out IntPtr token)) throw new System.ComponentModel.Win32Exception();
            try
            {
                var wanted = new TokenPrivilege { Count = 1, Attributes = Enabled };
                if (!LookupPrivilegeValue(null, privilege, out wanted.Id) || !AdjustTokenPrivileges(token, false, ref wanted, 0, IntPtr.Zero, IntPtr.Zero) || Marshal.GetLastWin32Error() != 0)
                    throw new System.ComponentModel.Win32Exception();
            }
            finally { CloseHandle(token); }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct TokenPrivilege { public int Count; public long Id; public int Attributes; }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int RegCreateKeyEx(IntPtr root, string path, int reserved, string type, int options, int access, IntPtr security, out SafeRegistryHandle key, out int outcome);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool LookupPrivilegeValue(string system, string name, out long id);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, int access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr token, bool disableAll, ref TokenPrivilege wanted, int size, IntPtr before, IntPtr length);
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    }
}
