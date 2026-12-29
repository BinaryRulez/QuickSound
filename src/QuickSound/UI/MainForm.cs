using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using QuickSound.Audio;
using static QuickSound.Texts;

namespace QuickSound.UI
{
    internal enum Page { Output, Input, Apps }

    /// <summary>
    /// The window: one page for the output, one for the microphone, one for the programs.
    /// Closing it only hides it; the app stays in the notification area.
    /// </summary>
    internal sealed class MainForm : Form
    {
        // Layout in pixels at 100 % scaling.
        private const int W = 420, H = 600, Pad = 14, Inner = W - 2 * Pad, PageTop = 58, PageHeight = H - PageTop;
        private const int RowHeight = 46, RowGap = 6, AppHeight = 58, CheckTop = PageHeight - 34;
        private const int SlowMs = 1000;

        private readonly ISound _sound;
        private readonly Settings _settings;
        private readonly float _zoom;
        private readonly Font _bold, _normal, _small;
        private readonly Panel[] _pages = new Panel[3];
        private readonly FlatButton[] _tabs = new FlatButton[3];
        private readonly Volume[] _volumes = new Volume[2];
        private readonly Panel[] _lists = new Panel[2];
        private readonly CheckBox[] _hide = new CheckBox[2];
        private readonly Label[] _headers = new Label[2];

        private readonly Label _boostTitle, _boostText, _boostValue;
        private readonly Slider _boost;
        private readonly FlatButton _boostSetUp;
        private readonly Timer _boostDelay = new Timer { Interval = 150 };
        private BoostState _boostState;

        private readonly Label _micBoostTitle, _micBoostText;
        private readonly List<FlatButton> _micBoosts = new List<FlatButton>();
        private float[] _micLevels = new float[0];

        private readonly FlatButton _test;
        private readonly CheckBox _listen;
        private readonly LevelBar _level;
        private readonly Label _verdict;
        private readonly Timer _testTimer = new Timer { Interval = 40 };
        private IMicTest _micTest;
        private LevelJudge _judge;
        private string _testedDevice;

        private readonly Panel _apps;
        private readonly Label _noApp;
        private readonly Dictionary<string, AppRow> _appRows = new Dictionary<string, AppRow>();

        private Page _page;
        private int _nextSlow, _leftAt;

        /// <summary>Mute button, slider and number.</summary>
        private sealed class Volume
        {
            public Label Title, Value;
            public MuteButton Mute;
            public Slider Slider;
            public bool Muted;
        }

        private sealed class AppRow
        {
            public Panel Panel;
            public Volume Volume;
        }

        public MainForm(ISound sound, Settings settings, float zoom)
        {
            _sound = sound;
            _settings = settings;
            _zoom = zoom;
            _bold = Theme.Font(10, zoom, true);
            _normal = Theme.Font(10, zoom);
            _small = Theme.Font(8.5f, zoom);

            Text = "QuickSound";
            AutoScaleMode = AutoScaleMode.None; // sizes are scaled by hand
            BackColor = Theme.Back;
            ForeColor = Theme.Fore;
            Font = _normal;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size(Px(W), Px(H));

            const int Gap = 6, TabWidth = (Inner - 2 * Gap) / 3;
            for (int i = 0; i < 3; i++)
            {
                var page = (Page)i;
                _tabs[i] = Add(this, new FlatButton(zoom) { Font = _bold }, Pad + i * (TabWidth + Gap), 12, TabWidth, 34);
                _tabs[i].Click += (s, e) => ShowPage(page);
                _pages[i] = Add(this, new Panel { Visible = false }, 0, PageTop, W, PageHeight);
            }

            // ---- Output ----
            var output = _pages[0];
            _volumes[0] = AddVolume(output, Flow.Output, 0);
            _boostTitle = AddLabel(output, _bold, Theme.Fore, Pad, 66, 200, 22);
            _boost = Add(output, new Slider(zoom) { Minimum = 100, Maximum = SoundBoost.Most, Step = 10 }, Pad + 42, 90, Inner - 42 - 60, 32);
            _boostValue = AddLabel(output, _normal, Theme.Fore, W - Pad - 60, 90, 60, 32, ContentAlignment.MiddleRight);
            _boost.Moved += value =>
            {
                _boostValue.Text = Percent(value);
                _boostDelay.Stop();
                _boostDelay.Start(); // each change rewrites a file: only once the slider rests
            };
            _boostDelay.Tick += (s, e) => ApplyBoost();
            _boostText = AddLabel(output, _small, Theme.Muted, Pad, 88, Inner - 150, 36);
            _boostSetUp = Add(output, new FlatButton(zoom) { Font = _normal }, W - Pad - 140, 90, 140, 32);
            _boostSetUp.Click += (s, e) => SetUpBoost();
            AddList(output, Flow.Output, 138);

            // ---- Microphone ----
            var input = _pages[1];
            _volumes[1] = AddVolume(input, Flow.Input, 0);
            _micBoostTitle = AddLabel(input, _bold, Theme.Fore, Pad, 66, Inner, 22);
            _micBoostText = AddLabel(input, _small, Theme.Muted, Pad, 90, Inner, 30);
            _test = Add(input, new FlatButton(zoom) { Font = _bold }, Pad, 136, 160, 34);
            _test.Click += (s, e) => { if (_micTest == null) StartTest(); else StopTest(); };
            _listen = Add(input, new CheckBox { ForeColor = Theme.Fore, Font = _normal }, Pad + 174, 136, Inner - 174, 34);
            _listen.CheckedChanged += (s, e) => { if (_micTest != null) _micTest.Listen = _listen.Checked; };
            _level = Add(input, new LevelBar(), Pad, 180, Inner, 14);
            _verdict = AddLabel(input, _normal, Theme.Muted, Pad, 198, Inner, 24);
            _testTimer.Tick += (s, e) => UpdateTest();
            AddList(input, Flow.Input, 232);

            // ---- Programs ----
            _apps = Add(_pages[2], new Panel { AutoScroll = true }, Pad, 0, W - Pad, PageHeight - 8);
            _noApp = AddLabel(_pages[2], _normal, Theme.Muted, Pad, 0, Inner, 60);
            _noApp.BringToFront();

            _boost.Value = settings.Boost;
            ApplyTexts();
            ShowPage(Page.Output);
        }

        private int Px(float value) => (int)Math.Round(value * _zoom);

        private T Add<T>(Control parent, T control, int x, int y, int width, int height) where T : Control
        {
            control.Bounds = new Rectangle(Px(x), Px(y), Px(width), Px(height));
            parent.Controls.Add(control);
            return control;
        }

        private Label AddLabel(Control parent, Font font, Color color, int x, int y, int width, int height, ContentAlignment align = ContentAlignment.MiddleLeft) =>
            Add(parent, new Label { Font = font, ForeColor = color, TextAlign = align, UseMnemonic = false, AutoEllipsis = true }, x, y, width, height);

        private Volume AddVolume(Control parent, Flow flow, int y)
        {
            var volume = AddVolume(parent, Pad, y, Inner, flow == Flow.Input, _bold, _normal);
            volume.Mute.Click += (s, e) => { _sound.SetMuted(flow, !volume.Muted); RefreshVolume(flow); };
            volume.Slider.Moved += value =>
            {
                _sound.SetVolume(flow, value);
                if (volume.Muted && value > 0) _sound.SetMuted(flow, false);
                RefreshVolume(flow);
            };
            return volume;
        }

        private Volume AddVolume(Control parent, int x, int y, int width, bool isMicrophone, Font titleFont, Font valueFont) => new Volume
        {
            Title = AddLabel(parent, titleFont, Theme.Fore, x, y, width, 22),
            Mute = Add(parent, new MuteButton(_zoom, isMicrophone), x, y + 24, 34, 32),
            Slider = Add(parent, new Slider(_zoom), x + 42, y + 24, width - 42 - 60, 32),
            Value = AddLabel(parent, valueFont, Theme.Fore, x + width - 60, y + 24, 60, 32, ContentAlignment.MiddleRight),
        };

        private void AddList(Control parent, Flow flow, int y)
        {
            int i = (int)flow;
            _headers[i] = AddLabel(parent, _bold, Theme.Fore, Pad, y, Inner, 24);
            _lists[i] = Add(parent, new Panel { AutoScroll = true }, Pad, y + 28, W - Pad, CheckTop - y - 32);
            _hide[i] = Add(parent, new CheckBox { ForeColor = Theme.Muted, Font = _normal, Checked = _settings.HideDisconnected }, Pad, CheckTop, Inner, 26);
            _hide[i].CheckedChanged += (s, e) =>
            {
                if (_settings.HideDisconnected == _hide[i].Checked) return;
                _settings.HideDisconnected = _hide[i].Checked;
                _settings.Save();
                ApplySettings();
            };
        }

        // ---- Texts and pages ----

        public void ApplyTexts()
        {
            _tabs[0].Text = T("Sortie", "Output");
            _tabs[1].Text = T("Micro", "Microphone");
            _tabs[2].Text = T("Applications", "Apps");
            _volumes[0].Title.Text = T("Volume général", "Main volume");
            _volumes[1].Title.Text = T("Volume du micro", "Microphone volume");
            foreach (var volume in _volumes)
            {
                volume.Slider.AccessibleName = volume.Title.Text;
                volume.Mute.AccessibleName = T("Couper ou remettre : ", "Mute or unmute: ") + volume.Title.Text;
            }
            _boostTitle.Text = _boost.AccessibleName = T("Boost du son", "Sound boost");
            _micBoostTitle.Text = "Mic boost";
            _headers[0].Text = T("Périphérique de sortie", "Output device");
            _headers[1].Text = T("Périphérique d'entrée", "Input device");
            foreach (var hide in _hide) hide.Text = T("Masquer les périphériques non connectés", "Hide devices that are not connected");
            _listen.Text = T("Retour audio (risque d'écho)", "Hear myself (may echo)");
            _noApp.Text = T("Aucune application n'utilise le son pour l'instant.", "No app is using sound right now.");
            _boostValue.Text = Percent(_boost.Value);
            ShowTest();
            ShowBoost();
        }

        /// <summary>After a change of settings made elsewhere.</summary>
        public void ApplySettings()
        {
            foreach (var hide in _hide) hide.Checked = _settings.HideDisconnected;
            RefreshAll();
        }

        public void ShowPage(Page page)
        {
            if (page != Page.Input) StopTest();
            _page = page;
            for (int i = 0; i < 3; i++)
            {
                _tabs[i].Chosen = i == (int)page;
                _pages[i].Visible = i == (int)page;
            }
            RefreshAll();
        }

        // ---- Following Windows ----

        /// <summary>To be called ten times a second while the window is open.</summary>
        public void Tick()
        {
            if (_page != Page.Apps) RefreshVolume((Flow)_page);
            if (Environment.TickCount - _nextSlow >= 0) RefreshAll();
        }

        public void RefreshAll()
        {
            _nextSlow = Environment.TickCount + SlowMs;
            if (_page == Page.Apps)
            {
                RefreshApps();
                return;
            }
            RefreshVolume((Flow)_page);
            RefreshDevices((Flow)_page);
            if (_page == Page.Input) RefreshMicBoost();
            else ShowBoost();
        }

        private void RefreshVolume(Flow flow)
        {
            bool exists = _sound.TryGetVolume(flow, out int percent, out bool muted);
            Show(_volumes[(int)flow], percent, muted, exists);
        }

        private static void Show(Volume volume, int percent, bool muted, bool exists = true)
        {
            volume.Muted = muted;
            volume.Slider.Enabled = volume.Mute.Enabled = exists;
            volume.Slider.Value = percent;
            volume.Mute.Set(percent, muted);
            SetText(volume.Value, !exists ? "–" : muted ? T("coupé", "muted") : Percent(volume.Slider.Value));
        }

        private static void SetText(Control control, string text)
        {
            if (control.Text != text) control.Text = text;
        }

        private void RefreshDevices(Flow flow)
        {
            var devices = Listed(_sound.Devices(flow), _settings.HideDisconnected);
            var list = _lists[(int)flow];
            var rows = list.Controls.OfType<DeviceRow>().ToList();
            list.SuspendLayout();
            while (rows.Count > devices.Count)
            {
                rows[rows.Count - 1].Dispose();
                rows.RemoveAt(rows.Count - 1);
            }
            while (rows.Count < devices.Count)
            {
                var row = new DeviceRow(_zoom, _small) { Font = _normal };
                row.Click += (s, e) =>
                {
                    if (row.Device.IsDefault || row.Device.Connecting) return;
                    _sound.Use(row.Device);
                    RefreshAll();
                };
                Add(list, row, 0, 0, Inner, RowHeight);
                row.Top = list.AutoScrollPosition.Y + rows.Count * Px(RowHeight + RowGap);
                rows.Add(row);
            }
            bool scrolls = rows.Count * Px(RowHeight + RowGap) > list.Height;
            int width = Px(Inner) - (scrolls ? SystemInformation.VerticalScrollBarWidth : 0);
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Width = width;
                rows[i].Show(devices[i]);
            }
            list.ResumeLayout();
            // Another microphone: the test goes on with it.
            string active = devices.FirstOrDefault(d => d.IsDefault)?.Id;
            if (flow == Flow.Input && _micTest != null && active != _testedDevice) StartTest();
        }

        /// <summary>A device being connected stays in the list: the user has just chosen it.</summary>
        public static List<AudioDevice> Listed(List<AudioDevice> devices, bool hideDisconnected) =>
            devices.Where(d => d.Connected || d.Connecting || !hideDisconnected).ToList();

        // ---- Sound boost ----

        private void ShowBoost()
        {
            _boostState = _sound.GetBoostState();
            bool ready = _boostState == BoostState.Ready;
            _boost.Visible = _boostValue.Visible = ready;
            _boostText.Visible = _boostSetUp.Visible = !ready;
            SetText(_boostText, _boostState == BoostState.NotInstalled
                ? T("Pour dépasser 100 %, il faut Equalizer APO (gratuit), une seule fois.", "Going above 100% takes Equalizer APO (free), once.")
                : T("Equalizer APO n'est pas activé pour cette sortie.", "Equalizer APO is not enabled for this output."));
            SetText(_boostSetUp, _boostState == BoostState.NotInstalled ? T("Télécharger", "Download") : T("Activer", "Enable"));
        }

        private void SetUpBoost()
        {
            try
            {
                if (_boostState == BoostState.NotOnThisDevice)
                {
                    SoundBoost.ChooseDevices();
                    return;
                }
                string text = T(
                    "1. Lance le fichier téléchargé.\n2. Dans la fenêtre d'Equalizer APO, coche ta sortie audio.\n3. Redémarre le PC.\n\nLe réglage du boost apparaît ensuite ici.\n\nTélécharger maintenant ?",
                    "1. Run the downloaded file.\n2. In the Equalizer APO window, tick your audio output.\n3. Restart the PC.\n\nThe boost setting then appears here.\n\nDownload now?");
                if (MessageBox.Show(this, text, "Equalizer APO", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                    Process.Start(new ProcessStartInfo(SoundBoost.DownloadPage) { UseShellExecute = true })?.Dispose();
            }
            catch (System.ComponentModel.Win32Exception) { } // administrator rights refused, or no browser
        }

        private void ApplyBoost()
        {
            _boostDelay.Stop();
            _settings.Boost = _boost.Value;
            _settings.Save();
            _sound.SetBoost(_boost.Value);
        }

        // ---- Microphone boost ----

        private void RefreshMicBoost()
        {
            var boost = _sound.GetMicBoost();
            var levels = boost?.Levels ?? new float[0];
            SetText(_micBoostText, boost == null ? T("Ce micro n'a pas de mic boost. Utilise le volume ci-dessus.", "This microphone has no mic boost. Use the volume above.") : "");
            _micBoostText.Visible = boost == null;
            if (!levels.SequenceEqual(_micLevels))
            {
                foreach (var button in _micBoosts) button.Dispose();
                _micBoosts.Clear();
                _micLevels = levels;
                int width = levels.Length == 0 ? 0 : Math.Min(90, (Inner - 6 * (levels.Length - 1)) / levels.Length);
                for (int i = 0; i < levels.Length; i++)
                {
                    float level = levels[i];
                    var button = Add(_pages[1], new FlatButton(_zoom) { Font = _normal, Text = Decibels(level) }, Pad + i * (width + 6), 90, width, 32);
                    button.Click += (s, e) => { _sound.SetMicBoost(level); RefreshMicBoost(); };
                    _micBoosts.Add(button);
                }
            }
            if (boost == null) return;
            float nearest = levels.OrderBy(l => Math.Abs(l - boost.Current)).First();
            for (int i = 0; i < levels.Length; i++) _micBoosts[i].Chosen = levels[i] == nearest;
        }

        private static string Decibels(float level) => (level > 0 ? "+" : "") + Math.Round(level) + " dB";

        // ---- Microphone test ----

        public void StartTest()
        {
            StopTest();
            ShowPage(Page.Input);
            _testedDevice = _sound.Devices(Flow.Input).FirstOrDefault(d => d.IsDefault)?.Id;
            if (_testedDevice == null)
            {
                ShowVerdict(T("Aucun micro n'est branché.", "No microphone is plugged in."), Theme.Warning);
                return;
            }
            _judge = new LevelJudge();
            _micTest = _sound.StartMicTest();
            _micTest.Listen = _listen.Checked;
            _testTimer.Start();
            ShowTest();
        }

        public void StopTest()
        {
            _testTimer.Stop();
            _micTest?.Dispose();
            _micTest = null;
            _level?.Clear();
            ShowTest();
        }

        private void ShowTest()
        {
            if (_test == null) return;
            _test.Chosen = _micTest != null;
            _test.Text = _micTest != null ? T("Arrêter le test", "Stop the test") : T("Tester le micro", "Test the microphone");
            if (_micTest == null) ShowVerdict(T("Lance le test et parle normalement.", "Start the test and speak normally."), Theme.Muted);
        }

        private void ShowVerdict(string text, Color color)
        {
            SetText(_verdict, text);
            _verdict.ForeColor = color;
        }

        private void UpdateTest()
        {
            var error = _micTest.Error;
            if (error != null)
            {
                StopTest();
                const int AccessDenied = unchecked((int)0x80070005), InUse = unchecked((int)0x8889000A);
                ShowVerdict(error.HResult == AccessDenied ? T("Windows bloque le micro : Paramètres > Confidentialité > Microphone.", "Windows blocks the microphone: Settings > Privacy > Microphone.")
                    : error.HResult == InUse ? T("Une autre application réserve ce micro.", "Another app has reserved this microphone.")
                    : T("Test impossible : ", "Cannot test: ") + error.Message, Theme.Bad);
                return;
            }
            float peak = _micTest.TakePeak();
            _level.Add(peak);
            var level = _judge.Add(Environment.TickCount, peak);
            if (_volumes[1].Muted) ShowVerdict(T("Le micro est coupé : clique sur son icône.", "The microphone is muted: click its icon."), Theme.Bad);
            else if (level == MicLevel.Saturated) ShowVerdict(T("Saturé : baisse le volume ou le mic boost.", "Saturated: lower the volume or the mic boost."), Theme.Bad);
            else if (level == MicLevel.Normal) ShowVerdict(T("Normal : ton micro fonctionne bien.", "Normal: your microphone works well."), Theme.Good);
            else if (level == MicLevel.Weak) ShowVerdict(T("Faible : monte le volume ou le mic boost.", "Weak: raise the volume or the mic boost."), Theme.Warning);
            else ShowVerdict(T("Aucun son : parle dans le micro.", "No sound: speak into the microphone."), Theme.Muted);
        }

        // ---- Programs ----

        private void RefreshApps()
        {
            var apps = _sound.Apps();
            _noApp.Visible = apps.Count == 0;
            _apps.SuspendLayout();
            foreach (string gone in _appRows.Keys.Except(apps.Select(a => a.Key)).ToList())
            {
                _appRows[gone].Panel.Dispose();
                _appRows.Remove(gone);
            }
            for (int i = 0; i < apps.Count; i++)
            {
                var app = apps[i];
                if (!_appRows.TryGetValue(app.Key, out var row)) _appRows[app.Key] = row = AddApp(app);
                int top = _apps.AutoScrollPosition.Y + i * Px(AppHeight + RowGap);
                if (row.Panel.Top != top) row.Panel.Top = top;
                Show(row.Volume, app.Percent, app.Muted);
            }
            _apps.ResumeLayout();
        }

        private AppRow AddApp(AppVolume app)
        {
            const int Width = Inner - 8; // room for the scroll bar
            var row = new AppRow { Panel = Add(_apps, new Panel(), 0, 0, Width, AppHeight) };
            if (app.Icon != null) Add(row.Panel, new PictureBox { Image = app.Icon, SizeMode = PictureBoxSizeMode.Zoom }, 4, 1, 20, 20);
            var volume = row.Volume = AddVolume(row.Panel, 0, 0, Width, false, _normal, _normal);
            volume.Title.Left = Px(app.Icon == null ? 0 : 32);
            volume.Title.Width = Px(Width) - volume.Title.Left;
            volume.Title.Text = volume.Slider.AccessibleName = app.Name;
            volume.Mute.AccessibleName = T("Couper ou remettre : ", "Mute or unmute: ") + app.Name;
            string key = app.Key;
            volume.Mute.Click += (s, e) => { _sound.SetAppMuted(key, !volume.Muted); RefreshApps(); };
            volume.Slider.Moved += value =>
            {
                _sound.SetAppVolume(key, value);
                if (volume.Muted && value > 0) _sound.SetAppMuted(key, false);
                Show(volume, value, volume.Muted && value == 0);
            };
            return row;
        }

        // ---- Window ----

        /// <summary>A click on the icon opens the window, or closes it when it is in front.</summary>
        public void Toggle()
        {
            // The click itself has just taken the focus away.
            bool wasInFront = Visible && (ActiveForm == this || Environment.TickCount - _leftAt < 400);
            if (wasInFront) Hide();
            else BringUp();
        }

        /// <summary>Shows the window above the notification area.</summary>
        public void BringUp()
        {
            if (!Visible)
            {
                var area = Screen.PrimaryScreen.WorkingArea;
                Location = new Point(Math.Max(area.Left, area.Right - Width - Px(12)), Math.Max(area.Top, area.Bottom - Height - Px(12)));
                RefreshAll();
                Show();
            }
            WindowState = FormWindowState.Normal;
            Activate();
            SetForegroundWindow(Handle);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            _leftAt = Environment.TickCount;
            base.OnDeactivate(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            if (!Visible) StopTest(); // the microphone is never open behind the user's back
            base.OnVisibleChanged(e);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keys)
        {
            if (keys != Keys.Escape) return base.ProcessCmdKey(ref message, keys);
            Hide();
            return true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            const int UseImmersiveDarkMode = 20;
            int on = 1;
            try { DwmSetWindowAttribute(Handle, UseImmersiveDarkMode, ref on, sizeof(int)); }
            catch (DllNotFoundException) { } // only the colour of the title bar
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true; // the program stays in the notification area
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _micTest?.Dispose();
                _micTest = null;
                _testTimer.Dispose();
                _boostDelay.Dispose();
            }
            base.Dispose(disposing);
            if (!disposing) return;
            _bold.Dispose();
            _normal.Dispose();
            _small.Dispose();
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
    }
}
