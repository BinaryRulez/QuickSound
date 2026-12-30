using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BinaryRulez;
using QuickSound.Audio;
using QuickSound.Setup;
using QuickSound.UI;
using static QuickSound.Texts;
using Timer = System.Windows.Forms.Timer;

namespace QuickSound.Tray
{
    internal sealed class TrayApplication : ApplicationContext
    {
        private const int WheelStep = 2; // like the volume icon of Windows
        private const int DayMs = 24 * 3600 * 1000;

        private readonly Settings _settings;
        private readonly ISound _sound;
        private readonly EventWaitHandle _exitEvent, _showEvent;
        private readonly ContextMenuStrip _menu = new ContextMenuStrip();
        private readonly NotifyIcon _tray = new NotifyIcon();
        private readonly Timer _timer = new Timer { Interval = 100 };
        private readonly Dictionary<int, Icon> _icons = new Dictionary<int, Icon>();
        private readonly WheelWatcher _wheel;
        private readonly UpdateMenu _updates;
        private readonly MainForm _window;
        private int _nextUpdateCheck = Environment.TickCount + 60000;
        private bool _closed;

        public TrayApplication(Settings settings, ISound sound, EventWaitHandle exitEvent, EventWaitHandle showEvent)
        {
            _settings = settings;
            _sound = sound;
            _exitEvent = exitEvent;
            _showEvent = showEvent;

            _window = new MainForm(sound, settings, FitZoom()) { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) };
            _tray.ContextMenuStrip = _menu;
            _updates = new UpdateMenu(_tray, AppInfo.Name, AppInfo.Version, FindUpdate, () => French);
            _menu.Items.Add("…"); // an empty menu never opens
            _menu.Opening += (s, e) => { FillMenu(); e.Cancel = false; };
            _tray.MouseUp += (s, e) => { if (e.Button == MouseButtons.Left) _window.Toggle(); };
            _wheel = new WheelWatcher(_tray, Turn);
            _timer.Tick += (s, e) => Tick();
        }

        /// <summary>The scaling of the screen, or less if the window would not fit.</summary>
        private static float FitZoom()
        {
            using (var g = Graphics.FromHwnd(IntPtr.Zero))
                return Math.Min(g.DpiX / 96f, Screen.PrimaryScreen.WorkingArea.Height / 660f);
        }

        public void Start(bool openWindow)
        {
            var handle = _window.Handle; // also makes the window able to receive calls before it is first shown
            ShowState();
            _tray.Visible = true;
            _timer.Start();
            Installer.EnableAutostart(); // launching the app again turns the automatic start back on
            SoundBoost.LeaveEqualizerApo();
            if (_settings.Boost > 100) _sound.SetBoost(_settings.Boost);
            if (openWindow) _window.BringUp();
            // An update leaves its installer in the temp folder; it is removed once that installer has finished.
            Task.Delay(TimeSpan.FromSeconds(20)).ContinueWith(_ => Updater.CleanupDownloads());
        }

        private void Tick()
        {
            if (_exitEvent.WaitOne(0)) // an installer or an update: the automatic start is kept
            {
                Shutdown();
                return;
            }
            if (_showEvent.WaitOne(0)) _window.BringUp();
            _wheel.Tick();
            _sound.Tick();
            ShowState();
            if (_window.Visible) _window.Tick();
            if (_settings.AutoUpdate && Environment.TickCount - _nextUpdateCheck > 0) CheckForUpdate();
        }

        // ---- Icon ----

        private void ShowState()
        {
            bool exists = _sound.TryGetVolume(Flow.Output, out int percent, out bool muted);
            int waves = !exists || muted ? -1 : SpeakerIcon.Waves(percent);
            if (!_icons.TryGetValue(waves, out var icon)) _icons[waves] = icon = SpeakerIcon.Create(SystemInformation.SmallIconSize.Width, waves, Theme.Accent);
            if (_tray.Icon != icon) _tray.Icon = icon;
            string text = !exists ? T("Aucune sortie audio", "No audio output") : "Volume" + T(" : ", ": ") + Percent(percent) + (muted ? T(" (coupé)", " (muted)") : "");
            if (_tray.Text != text) _tray.Text = text;
        }

        private void Turn(int notches)
        {
            if (!_sound.TryGetVolume(Flow.Output, out int percent, out bool muted)) return;
            _sound.SetVolume(Flow.Output, Math.Max(0, Math.Min(100, percent + notches * WheelStep)));
            if (muted && notches > 0) _sound.SetMuted(Flow.Output, false);
            ShowState();
        }

        // ---- Menu ----

        internal void FillMenu()
        {
            while (_menu.Items.Count > 0) _menu.Items[0].Dispose();
            var open = Item(T("Ouvrir QuickSound", "Open QuickSound"), false, _window.BringUp);
            _menu.Items.Add(open);
            _sound.TryGetVolume(Flow.Output, out _, out bool muted);
            _menu.Items.Add(Item(T("Couper le son", "Mute"), muted, () => { _sound.SetMuted(Flow.Output, !muted); ShowState(); }));
            _menu.Items.Add(new ToolStripSeparator());

            _menu.Items.Add(DeviceMenu(T("Sortie", "Output"), Flow.Output));
            _menu.Items.Add(DeviceMenu(T("Micro", "Microphone"), Flow.Input));
            _menu.Items.Add(Item(T("Masquer les périphériques non connectés", "Hide devices that are not connected"), _settings.HideDisconnected, () =>
            {
                _settings.HideDisconnected = !_settings.HideDisconnected;
                _settings.Save();
                _window.ApplySettings();
            }));
            _menu.Items.Add(Item(T("Tester le micro", "Test the microphone"), false, () => { _window.BringUp(); _window.StartTest(); }));

            _menu.Items.Add(new ToolStripSeparator());
            _updates.AddTo(_menu.Items);
            _menu.Items.Add(Item(T("La rechercher chaque jour", "Check every day"), _settings.AutoUpdate, () => { _settings.AutoUpdate = !_settings.AutoUpdate; _settings.Save(); }));
            _menu.Items.Add(SubMenu("Language / Langue", new[] { ("auto", T("Automatique", "Automatic")), ("fr", "Français"), ("en", "English") }
                .Select(l => Item(l.Item2, _settings.Language == l.Item1, () => SetLanguage(l.Item1)))));
            _menu.Items.Add(Item("QuickSound " + AppInfo.VersionText + T(" sur GitHub", " on GitHub"), false, () =>
                Process.Start(new ProcessStartInfo(AppInfo.RepositoryUrl) { UseShellExecute = true })?.Dispose()));
            if (_sound.GetBoostState() >= BoostState.NotOnThisDevice)
                _menu.Items.Add(Item(T("Retirer le boost du son…", "Remove the sound boost…"), false, () => Task.Run(() => SoundBoost.Uninstall())));
            _menu.Items.Add(Item(T("Désinstaller…", "Uninstall…"), false, Uninstall));
            _menu.Items.Add(Item(T("Quitter", "Quit"), false, Quit));
        }

        private ToolStripMenuItem DeviceMenu(string text, Flow flow)
        {
            var devices = UI.MainForm.Listed(_sound.Devices(flow), _settings.HideDisconnected);
            var menu = SubMenu(text, devices.Select(device =>
            {
                string state = DeviceRow.State(device);
                string name = (device.Name + (device.Detail == "" ? "" : " (" + device.Detail + ")")).Replace("&", "&&");
                var item = Item(name + (state == null ? "" : " · " + state), device.IsDefault, () => _sound.Use(device));
                item.Enabled = device.CanUse;
                return item;
            }));
            menu.Enabled = devices.Count > 0;
            return menu;
        }

        private static ToolStripMenuItem Item(string text, bool isChecked, Action action) =>
            new ToolStripMenuItem(text, null, (s, e) => action()) { Checked = isChecked };

        private static ToolStripMenuItem SubMenu(string text, IEnumerable<ToolStripMenuItem> items)
        {
            var menu = new ToolStripMenuItem(text);
            menu.DropDownItems.AddRange(items.ToArray<ToolStripItem>());
            return menu;
        }

        private void SetLanguage(string language)
        {
            _settings.Language = language;
            _settings.Save();
            Use(language);
            _window.ApplyTexts();
            _window.RefreshAll();
            ShowState();
        }

        // ---- Updates ----

        private async void CheckForUpdate()
        {
            _nextUpdateCheck = Environment.TickCount + DayMs;
            await _updates.Search(false);
        }

        private static AppUpdate FindUpdate()
        {
            GitHubRelease release = Updater.GetLatestRelease();
            if (!Updater.IsNewer(release.Version, AppInfo.Version)) return null;
            // The new version closes this one through the exit event, installs itself and starts.
            return new AppUpdate(release.Version, () => Installer.Launch(Updater.Download(release), "--install"));
        }

        // ---- End ----

        private void Uninstall()
        {
            if (MessageBox.Show(Installer.ConfirmText, AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            _timer.Stop();
            _window.Hide();
            _tray.Visible = false;
            Installer.RemoveInstallation(false); // the folder itself is deleted shortly after this process exits
            MessageBox.Show(Installer.DoneText, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
            Shutdown();
        }

        /// <summary>Closes, and does not start with the next session.</summary>
        private void Quit()
        {
            Installer.DisableAutostart();
            Shutdown();
        }

        private void Shutdown()
        {
            if (_closed) return;
            _closed = true;
            _timer.Stop();
            _wheel.Dispose();
            _window.Hide();
            _tray.Visible = false;
            _sound.SetBoost(100); // without the app, nothing could lower it again
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Shutdown();
                _timer.Dispose();
                _window.Dispose();
                _tray.Dispose();
                _updates.Dispose();
                _menu.Dispose();
                foreach (var icon in _icons.Values) icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
