using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.Win32;
using QuickSound.Audio;
using Xunit;
using Xunit.Abstractions;
namespace QuickSound.Tests
{
    [Collection("Real sound")]
    public class Probe
    {
        readonly ITestOutputHelper _log;
        public Probe(ITestOutputHelper log) => _log = log;
        const string Id = "{BD9C1C32-6C3F-4B1C-9E0D-5F2A7E9B41D6}", E = "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},", M = "{d3993a3f-99c2-4402-b5ec-a92a0367664b},", N = "{C18E2F7E-933D-4965-B7D1-1EEF228D2AF3}";
        string Run(string f, string a)
        {
            using (var p = Process.Start(new ProcessStartInfo(f, a) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true })) { string s = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(); return s; }
        }
        [Fact]
        public void Try()
        {
            if (Environment.GetEnvironmentVariable("QUICKSOUND_VIRTUAL_CABLE") != "1") return;
            var sound = new WindowsSound();
            foreach (Flow flow in new[] { Flow.Output, Flow.Input })
            {
                foreach (var d in sound.Devices(flow)) _log.WriteLine(flow + " " + d.Name + " " + d.Id);
                sound.Use(sound.Devices(flow).First(d => d.Connected && d.Detail.Contains("VB-Audio")));
                sound.SetVolume(flow, 100); sound.SetMuted(flow, false);
            }
            BoostModule.Install();
            _log.WriteLine("COM: " + Run("powershell.exe", "-NoProfile -Command \"[Activator]::CreateInstance([Type]::GetTypeFromCLSID('" + Id + "')).GetType().FullName\""));
            _log.WriteLine("signature flag: " + Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Audio", "DisableProtectedAudioDG", null));
            sound.SetBoost(150);
            var tries = new (string, Action<RegistryKey>)[]
            {
                ("legacy 7", k => { k.SetValue(E + 7, Id); k.SetValue(M + 7, new[] { N }); }),
                ("legacy 5", k => { k.SetValue(E + 5, Id); k.SetValue(M + 5, new[] { N }); }),
                ("legacy 6", k => { k.SetValue(E + 6, Id); k.SetValue(M + 6, new[] { N }); }),
                ("legacy 1", k => k.SetValue(E + 1, Id)),
                ("list 15 with title and association", k => { k.SetValue("{b725f130-47ef-101a-a5f1-02608c9eebac},10", "QuickSound"); k.SetValue(E + 0, "{00000000-0000-0000-0000-000000000000}"); k.SetValue(E + 15, new[] { Id }); k.SetValue(M + 7, new[] { N }); }),
                ("list 13", k => { k.SetValue(E + 13, new[] { Id }); k.SetValue(M + 5, new[] { N }); }),
                ("list 14", k => { k.SetValue(E + 14, new[] { Id }); k.SetValue(M + 6, new[] { N }); }),
                ("5 and list 15", k => { k.SetValue(E + 5, Id); k.SetValue(M + 5, new[] { N }); k.SetValue(E + 15, new[] { Id }); k.SetValue(M + 7, new[] { N }); }),
            };
            foreach (var (name, set) in tries)
            {
                using (var outputs = Registry.LocalMachine.OpenSubKey(RealBoostTests.Outputs))
                    foreach (string device in outputs.GetSubKeyNames())
                    {
                        using (var k = BoostModule.OpenProtected(RealBoostTests.Outputs + device)) k.DeleteSubKeyTree("FxProperties", false);
                        using (var k = BoostModule.OpenProtected(RealBoostTests.Outputs + device + @"\FxProperties")) set(k);
                    }
                Run("powershell.exe", "-NoProfile -Command Restart-Service AudioSrv -Force");
                try
                {
                    RealBoostTests.Play(0.25, test => _log.WriteLine(name + ": " + RealBoostTests.Peak(test)));
                }
                catch (Exception ex) { _log.WriteLine(name + ": " + ex.Message); }
            }
            _log.WriteLine(Run("powershell.exe", "-NoProfile -Command \"Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-CodeIntegrity/Operational','Microsoft-Windows-Audio/Operational','Application','System';StartTime=(Get-Date).AddMinutes(-3)} -MaxEvents 60 | ? { $_.ProviderName -match 'Audio|CodeInt|Error' -or $_.Message -match 'audiodg' } | select -First 25 | % { $_.ProviderName+' '+$_.Id+' '+$_.Message }\""));
            _log.WriteLine(Run("cmd.exe", "/c ver & tasklist /fi \"imagename eq audiodg.exe\""));
            BoostModule.Uninstall();
        }
    }
}
