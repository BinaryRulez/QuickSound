using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using QuickSound.Audio;

namespace QuickSound.UI
{
    internal static class Shapes
    {
        public static GraphicsPath Rounded(RectangleF area, float radius)
        {
            var path = new GraphicsPath();
            float d = Math.Max(1, Math.Min(2 * radius, Math.Min(area.Width, area.Height)));
            path.AddArc(area.Left, area.Top, d, d, 180, 90);
            path.AddArc(area.Right - d, area.Top, d, d, 270, 90);
            path.AddArc(area.Right - d, area.Bottom - d, d, d, 0, 90);
            path.AddArc(area.Left, area.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void Fill(Graphics g, RectangleF area, float radius, Color color)
        {
            if (area.Width <= 0 || area.Height <= 0) return;
            using (var path = Rounded(area, radius))
            using (var brush = new SolidBrush(color)) g.FillPath(brush, path);
        }
    }

    /// <summary>A button drawn by hand: rounded, yellow when chosen.</summary>
    internal class FlatButton : Button
    {
        protected readonly float Zoom;
        protected bool Hover;
        private bool _chosen;

        public FlatButton(float zoom)
        {
            Zoom = zoom;
            Cursor = Cursors.Hand;
            UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public bool Chosen
        {
            get => _chosen;
            set
            {
                if (_chosen == value) return;
                _chosen = value;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { Hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var area = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            Shapes.Fill(g, area, 7 * Zoom, Chosen ? Theme.Accent : Hover && Enabled ? Theme.CardHover : Theme.Card);
            if (Focused && ShowFocusCues)
                using (var path = Shapes.Rounded(area, 7 * Zoom))
                using (var pen = new Pen(Theme.Fore)) g.DrawPath(pen, path);
            PaintContent(g);
        }

        protected virtual void PaintContent(Graphics g) =>
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, !Enabled ? Theme.Off : Chosen ? Color.Black : Theme.Fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    /// <summary>Loudspeaker or microphone: a click turns the sound off or on again.</summary>
    internal sealed class MuteButton : FlatButton
    {
        private readonly bool _isMicrophone;
        private bool _off;
        private int _percent = 100;

        public MuteButton(float zoom, bool isMicrophone = false) : base(zoom)
        {
            _isMicrophone = isMicrophone;
        }

        public void Set(int percent, bool off)
        {
            if (_percent == percent && _off == off) return;
            _percent = percent;
            _off = off;
            Invalidate();
        }

        protected override void PaintContent(Graphics g)
        {
            float size = 18 * Zoom;
            var area = new RectangleF((Width - size) / 2, (Height - size) / 2, size, size);
            var color = !Enabled ? Theme.Off : _off ? Theme.Bad : Theme.Accent;
            if (!_isMicrophone)
            {
                SpeakerIcon.Draw(g, area, _off ? -1 : SpeakerIcon.Waves(_percent), color);
                return;
            }
            float u = size / 16;
            Shapes.Fill(g, new RectangleF(area.X + 5.5f * u, area.Y + 0.5f * u, 5 * u, 9 * u), 2.5f * u, color);
            using (var pen = new Pen(color, 1.4f * u) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawArc(pen, area.X + 3 * u, area.Y + 2.5f * u, 10 * u, 9.5f * u, 0, 180);
                g.DrawLine(pen, area.X + 8 * u, area.Y + 12 * u, area.X + 8 * u, area.Y + 15 * u);
                if (_off) g.DrawLine(pen, area.X + 1.5f * u, area.Y + 1.5f * u, area.X + 14.5f * u, area.Y + 14.5f * u);
            }
        }
    }

    internal sealed class Slider : Control
    {
        private readonly float _zoom;
        private int _value, _wheel;

        /// <summary>The user has moved it.</summary>
        public event Action<int> Moved;

        public int Minimum { get; set; }
        public int Maximum { get; set; } = 100;
        public int Step { get; set; } = 2;

        public Slider(float zoom)
        {
            _zoom = zoom;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true);
        }

        public bool IsDragged => Capture;

        /// <summary>Set by the program: no event, and nothing while the user holds it.</summary>
        public int Value
        {
            get => _value;
            set
            {
                value = Math.Max(Minimum, Math.Min(Maximum, value));
                if (_value == value || IsDragged) return;
                _value = value;
                Invalidate();
            }
        }

        private void Change(int value)
        {
            value = Math.Max(Minimum, Math.Min(Maximum, value));
            if (_value == value) return;
            _value = value;
            Invalidate();
            Moved?.Invoke(value);
        }

        private float Knob => 8 * _zoom;

        private void MoveTo(int x)
        {
            float share = (x - Knob) / Math.Max(1, Width - 2 * Knob);
            Change((int)Math.Round(Minimum + share * (Maximum - Minimum)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (e.Button == MouseButtons.Left) MoveTo(e.X);
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Capture) MoveTo(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            _wheel += e.Delta;
            int notches = _wheel / 120;
            _wheel -= notches * 120;
            Change(_value + notches * Step);
            if (e is HandledMouseEventArgs handled) handled.Handled = true; // the list behind must not scroll as well
        }

        protected override bool IsInputKey(Keys key) => key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down || base.IsInputKey(key);

        protected override void OnKeyDown(KeyEventArgs e)
        {
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: Change(_value - Step); break;
                case Keys.Right: case Keys.Up: Change(_value + Step); break;
                case Keys.Home: Change(Minimum); break;
                case Keys.End: Change(Maximum); break;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float thick = 6 * _zoom, middle = Height / 2f, width = Width - 2 * Knob;
            float x = Knob + width * (_value - Minimum) / Math.Max(1, Maximum - Minimum);
            Shapes.Fill(g, new RectangleF(Knob, middle - thick / 2, width, thick), thick / 2, Theme.Track);
            if (x > Knob + 1) Shapes.Fill(g, new RectangleF(Knob, middle - thick / 2, x - Knob, thick), thick / 2, Enabled ? Theme.Accent : Theme.Off);
            float knob = Knob - (Focused && ShowFocusCues ? 0 : _zoom);
            using (var brush = new SolidBrush(Enabled ? Theme.Fore : Theme.Off)) g.FillEllipse(brush, x - knob, middle - knob, 2 * knob, 2 * knob);
        }
    }

    /// <summary>One device of a list: a click makes it the active one.</summary>
    internal sealed class DeviceRow : FlatButton
    {
        private readonly Font _small;

        public DeviceRow(float zoom, Font small) : base(zoom)
        {
            _small = small;
            AccessibleRole = AccessibleRole.RadioButton;
        }

        public AudioDevice Device { get; private set; }

        public static string State(AudioDevice device)
        {
            if (device.Connecting) return Texts.T("Connexion…", "Connecting…");
            if (device.Connected) return null;
            return device.IsBluetooth ? Texts.T("Déconnecté", "Disconnected") : Texts.T("Non branché", "Not plugged in");
        }

        public void Show(AudioDevice device)
        {
            Device = device;
            Text = device.Name;
            Enabled = device.CanUse;
            AccessibleName = device.Name + ", " + device.Detail + (device.IsDefault ? Texts.T(", actif", ", active") : "") + (State(device) == null ? "" : ", " + State(device));
            Invalidate();
        }

        protected override void PaintContent(Graphics g)
        {
            float dot = 16 * Zoom, x = 12 * Zoom, y = (Height - dot) / 2;
            using (var pen = new Pen(Device.IsDefault ? Theme.Accent : Device.Connected ? Theme.Muted : Theme.Off, 2 * Zoom)) g.DrawEllipse(pen, x, y, dot, dot);
            if (Device.IsDefault)
                using (var brush = new SolidBrush(Theme.Accent)) g.FillEllipse(brush, x + dot / 4, y + dot / 4, dot / 2, dot / 2);

            const TextFormatFlags Flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter;
            int left = (int)(40 * Zoom), right = Width - (int)(12 * Zoom), half = Height / 2;
            string state = State(Device);
            if (state != null)
            {
                int width = TextRenderer.MeasureText(g, state, _small, new Size(int.MaxValue, Height), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 2;
                TextRenderer.DrawText(g, state, _small, new Rectangle(right - width, 0, width, Height), Device.Connecting ? Theme.Accent : Theme.Warning, Flags);
                right -= width + (int)(8 * Zoom);
            }
            TextRenderer.DrawText(g, Device.Name, Font, new Rectangle(left, (int)(4 * Zoom), right - left, half - (int)(3 * Zoom)), Device.Connected ? Theme.Fore : Theme.Muted, Flags);
            string detail = Device.Detail + (Device.IsBluetooth ? (Device.Detail == "" ? "" : " · ") + "Bluetooth" : "");
            TextRenderer.DrawText(g, detail, _small, new Rectangle(left, half, right - left, half - (int)(4 * Zoom)), Device.Connected ? Theme.Muted : Theme.Off, Flags);
        }
    }

    /// <summary>The level of the microphone, on a scale from -60 to 0 dB: too weak, normal, saturated.</summary>
    internal sealed class LevelBar : Control
    {
        private float _level, _held;

        public LevelBar()
        {
            AccessibleRole = AccessibleRole.ProgressBar;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        /// <param name="peak">From 0 to 1. The bar falls slowly, so that short sounds can be seen.</param>
        public void Add(float peak)
        {
            float level = LevelJudge.Position(LevelJudge.Decibels(peak));
            _level = Math.Max(level, _level - 0.05f);
            _held = Math.Max(_level, _held - 0.008f);
            Invalidate();
        }

        public void Clear()
        {
            _level = _held = 0;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            float normal = LevelJudge.Position(LevelJudge.NormalFrom), saturated = LevelJudge.Position(-3);
            Part(g, 0, normal, Theme.Warning);
            Part(g, normal, saturated, Theme.Good);
            Part(g, saturated, 1, Theme.Bad);
            if (_held > 0.01f)
                using (var brush = new SolidBrush(Theme.Fore)) g.FillRectangle(brush, Math.Min(Width - 3, _held * Width), 0, 3, Height);
        }

        private void Part(Graphics g, float from, float to, Color color)
        {
            float gap = Math.Max(1, Width / 300f), left = from * Width, right = to * Width - (to < 1 ? gap : 0);
            using (var dark = new SolidBrush(ControlPaint.Dark(color, 0.35f))) g.FillRectangle(dark, left, 0, right - left, Height);
            if (_level > from)
                using (var bright = new SolidBrush(color)) g.FillRectangle(bright, left, 0, Math.Min(right, _level * Width) - left, Height);
        }
    }
}
