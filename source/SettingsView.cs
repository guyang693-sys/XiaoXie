// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace XiaoXie
{
    internal sealed class SettingsView : UserControl
    {
        private readonly ToggleSwitch _eyeOn;
        private readonly ToggleSwitch _moveOn;
        private readonly ToggleSwitch _waterOn;
        private readonly ToggleSwitch _sleepOn;
        private readonly ToggleSwitch _soundOn;
        private readonly ToggleSwitch _startupOn;
        private readonly ToggleSwitch _autoYieldOn;
        private readonly ToggleSwitch _preAlertOn;
        private readonly NumericUpDown _eyeMinutes;
        private readonly NumericUpDown _moveMinutes;
        private readonly NumericUpDown _moveDuration;
        private readonly NumericUpDown _waterMinutes;
        private readonly NumericUpDown _windLead;
        private readonly NumericUpDown _overdueEvery;
        private readonly NumericUpDown _idleMinutes;
        private readonly DateTimePicker _bedTime;
        private readonly DateTimePicker _wakeTime;
        private readonly RoundButton _resetButton;
        private readonly RoundButton _saveButton;
        private AppSettings _current;
        private bool _loading;

        public bool IsDirty { get; private set; }
        public event Action<AppSettings> SaveRequested;

        public SettingsView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            _current = AppSettings.CreateDefault();

            _eyeOn = MakeToggle(Theme.Teal);
            _moveOn = MakeToggle(Theme.Orange);
            _waterOn = MakeToggle(Theme.Blue);
            _sleepOn = MakeToggle(Theme.Danger);
            _soundOn = MakeToggle(Theme.Teal);
            _startupOn = MakeToggle(Theme.Teal);
            _autoYieldOn = MakeToggle(Theme.Teal);
            _preAlertOn = MakeToggle(Theme.Teal);
            _eyeMinutes = MakeNumber(5, 120, 20, 5);
            _moveMinutes = MakeNumber(10, 180, 45, 5);
            _moveDuration = MakeNumber(1, 10, 3, 1);
            _waterMinutes = MakeNumber(15, 240, 60, 5);
            _windLead = MakeNumber(5, 120, 30, 5);
            _overdueEvery = MakeNumber(5, 60, 15, 5);
            _idleMinutes = MakeNumber(1, 60, 5, 1);
            _bedTime = MakeTimePicker(23, 30);
            _wakeTime = MakeTimePicker(7, 30);

            _resetButton = new RoundButton();
            _resetButton.Text = "恢复默认设置";
            _resetButton.Width = 124;
            _resetButton.Height = 42;
            _resetButton.BackColor = Theme.Background;
            _resetButton.NormalColor = Color.White;
            _resetButton.HoverColor = Theme.TealSoft;
            _resetButton.BorderColor = Theme.Line;
            _resetButton.TextColor = Theme.Teal;
            _resetButton.Click += ResetClicked;

            _saveButton = new RoundButton();
            _saveButton.Text = "保存并应用";
            _saveButton.Width = 136;
            _saveButton.Height = 42;
            _saveButton.BackColor = Theme.Background;
            _saveButton.NormalColor = Theme.Teal;
            _saveButton.HoverColor = Theme.TealHover;
            _saveButton.TextColor = Color.White;
            _saveButton.Click += SaveClicked;

            Controls.AddRange(new Control[]
            {
                _eyeOn, _eyeMinutes, _moveOn, _moveMinutes, _moveDuration, _waterOn, _waterMinutes,
                _sleepOn, _bedTime, _wakeTime, _windLead, _overdueEvery,
                _soundOn, _startupOn, _autoYieldOn, _preAlertOn,
                _idleMinutes, _resetButton, _saveButton
            });

            LayoutControls();
        }

        public void LoadSettings(AppSettings settings)
        {
            _loading = true;
            _current = settings.Clone();
            _current.Sanitize();
            _eyeOn.Checked = _current.EyeEnabled;
            _eyeMinutes.Value = _current.EyeMinutes;
            _moveOn.Checked = _current.MoveEnabled;
            _moveMinutes.Value = _current.MoveMinutes;
            _moveDuration.Value = _current.MoveDurationMinutes;
            _waterOn.Checked = _current.WaterEnabled;
            _waterMinutes.Value = _current.WaterMinutes;
            _sleepOn.Checked = _current.SleepEnabled;
            _bedTime.Value = new DateTime(2001, 1, 1, _current.BedHour, _current.BedMinute, 0);
            _wakeTime.Value = new DateTime(2001, 1, 1, _current.WakeHour, _current.WakeMinute, 0);
            _windLead.Value = _current.WindDownMinutes;
            _overdueEvery.Value = _current.OverdueMinutes;
            _idleMinutes.Value = _current.IdleResetMinutes;
            _soundOn.Checked = _current.SoundEnabled;
            _startupOn.Checked = _current.StartWithWindows;
            _autoYieldOn.Checked = _current.AutoYieldEnabled;
            _preAlertOn.Checked = _current.PreAlertEnabled;
            _loading = false;
            IsDirty = false;
            Invalidate();
        }

        public AppSettings Collect()
        {
            AppSettings s = _current.Clone();
            s.EyeEnabled = _eyeOn.Checked;
            s.EyeMinutes = (int)_eyeMinutes.Value;
            s.MoveEnabled = _moveOn.Checked;
            s.MoveMinutes = (int)_moveMinutes.Value;
            s.MoveDurationMinutes = (int)_moveDuration.Value;
            s.WaterEnabled = _waterOn.Checked;
            s.WaterMinutes = (int)_waterMinutes.Value;
            s.SleepEnabled = _sleepOn.Checked;
            s.BedHour = _bedTime.Value.Hour;
            s.BedMinute = _bedTime.Value.Minute;
            s.WakeHour = _wakeTime.Value.Hour;
            s.WakeMinute = _wakeTime.Value.Minute;
            s.WindDownMinutes = (int)_windLead.Value;
            s.OverdueMinutes = (int)_overdueEvery.Value;
            s.IdleResetMinutes = (int)_idleMinutes.Value;
            s.SoundEnabled = _soundOn.Checked;
            s.StartWithWindows = _startupOn.Checked;
            s.AutoYieldEnabled = _autoYieldOn.Checked;
            s.PreAlertEnabled = _preAlertOn.Checked;
            s.Sanitize();
            return s;
        }

        private ToggleSwitch MakeToggle(Color accent)
        {
            ToggleSwitch toggle = new ToggleSwitch();
            toggle.AccentColor = accent;
            toggle.CheckedChanged += Changed;
            return toggle;
        }

        private NumericUpDown MakeNumber(int min, int max, int value, int increment)
        {
            NumericUpDown number = new NumericUpDown();
            number.Minimum = min;
            number.Maximum = max;
            number.Value = MathUtil.Clamp(value, min, max);
            number.Increment = increment;
            number.Width = 76;
            number.Font = Theme.F(10.5f);
            number.ForeColor = Theme.Ink;
            number.BackColor = Color.White;
            number.BorderStyle = BorderStyle.FixedSingle;
            number.TextAlign = HorizontalAlignment.Right;
            number.ValueChanged += Changed;
            return number;
        }

        private DateTimePicker MakeTimePicker(int hour, int minute)
        {
            DateTimePicker picker = new DateTimePicker();
            picker.Format = DateTimePickerFormat.Custom;
            picker.CustomFormat = "HH:mm";
            picker.ShowUpDown = true;
            picker.Width = 88;
            picker.Font = Theme.F(10.5f);
            picker.Value = new DateTime(2001, 1, 1, hour, minute, 0);
            picker.ValueChanged += Changed;
            return picker;
        }

        private void Changed(object sender, EventArgs e)
        {
            if (_loading) return;
            IsDirty = true;
            Invalidate();
        }

        private void SaveClicked(object sender, EventArgs e)
        {
            if (SaveRequested != null) SaveRequested(Collect());
        }

        private void ResetClicked(object sender, EventArgs e)
        {
            AppSettings defaults = AppSettings.CreateDefault();
            if (SaveRequested != null) SaveRequested(defaults);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.S))
            {
                if (SaveRequested != null) SaveRequested(Collect());
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutControls();
            Invalidate();
        }

        private void LayoutControls()
        {
            LayoutInfo l = GetLayout();
            int rightPad = 24;
            _eyeOn.Location = new Point((int)l.Eye.Right - rightPad - _eyeOn.Width, (int)l.Eye.Y + 22);
            _moveOn.Location = new Point((int)l.Move.Right - rightPad - _moveOn.Width, (int)l.Move.Y + 22);
            _waterOn.Location = new Point((int)l.Water.Right - rightPad - _waterOn.Width, (int)l.Water.Y + 22);
            _sleepOn.Location = new Point((int)l.Sleep.Right - rightPad - _sleepOn.Width, (int)l.Sleep.Y + 22);
            _soundOn.Location = new Point((int)l.Prefs.Right - rightPad - _soundOn.Width, (int)l.Prefs.Y + 94);
            _startupOn.Location = new Point((int)l.Prefs.Right - rightPad - _startupOn.Width, (int)l.Prefs.Y + 134);
            _autoYieldOn.Location = new Point((int)l.Prefs.Right - rightPad - _autoYieldOn.Width, (int)l.Prefs.Y + 214);
            _preAlertOn.Location = new Point((int)l.Prefs.Right - rightPad - _preAlertOn.Width, (int)l.Prefs.Y + 254);

            _eyeMinutes.Location = NumberLocation(l.Eye, 100);
            _moveMinutes.Location = NumberLocation(l.Move, 100);
            _moveDuration.Location = NumberLocation(l.Move, 142);
            _waterMinutes.Location = NumberLocation(l.Water, 97);
            _windLead.Location = NumberLocation(l.Sleep, 181);
            _overdueEvery.Location = NumberLocation(l.Sleep, 222);
            _bedTime.Location = new Point((int)l.Sleep.Right - 112, (int)l.Sleep.Y + 96);
            _wakeTime.Location = new Point((int)l.Sleep.Right - 112, (int)l.Sleep.Y + 137);
            _idleMinutes.Location = new Point((int)l.Prefs.Right - 208, (int)l.Prefs.Y + 173);

            int buttonY = Math.Max(716, ClientSize.Height - 52);
            _saveButton.Location = new Point(ClientSize.Width - 32 - _saveButton.Width, buttonY);
            _resetButton.Location = new Point(_saveButton.Left - 12 - _resetButton.Width, buttonY);
        }

        private Point NumberLocation(RectangleF card, int offsetY)
        {
            return new Point((int)card.Right - 154, (int)card.Y + offsetY);
        }

        private LayoutInfo GetLayout()
        {
            LayoutInfo l = new LayoutInfo();
            int margin = 32;
            int top = 14;
            int gap = 24;
            int inner = Math.Max(860, ClientSize.Width - margin * 2);
            int colW = (inner - gap) / 2;
            l.Eye = new RectangleF(margin, top, colW, 164);
            l.Move = new RectangleF(margin, top + 178, colW, 194);
            l.Water = new RectangleF(margin, top + 386, colW, 158);
            l.Sleep = new RectangleF(margin + colW + gap, top, colW, 372);
            l.Prefs = new RectangleF(margin + colW + gap, top + 386, colW, 300);
            return l;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Background);
            LayoutInfo l = GetLayout();

            DrawCardHeader(g, l.Eye, Glyph.Eye, Theme.Teal, Theme.TealSoft, "眼睛远眺", "看向 6 米外，让睫状肌放松 20 秒");
            DrawCardHeader(g, l.Move, Glyph.Move, Theme.Orange, Theme.OrangeSoft, "起身活动", "离开座位，走动或伸展，打断连续久坐");
            DrawCardHeader(g, l.Water, Glyph.Water, Theme.Blue, Theme.BlueSoft, "喝水", "小口补充水分，不必等到口渴");
            DrawCardHeader(g, l.Sleep, Glyph.Moon, Theme.Danger, Theme.OrangeSoft, "睡眠与作息", "用固定收尾时间，替熬夜踩刹车");
            DrawPrefsHeader(g, l.Prefs);

            DrawSettingLabel(g, l.Eye, 102, "提醒间隔");
            DrawSuffix(g, l.Eye, 102, "分钟");
            DrawInfoPill(g, l.Eye, "每次远眺 20 秒", Theme.TealSoft, Theme.Teal);

            DrawSettingLabel(g, l.Move, 102, "提醒间隔");
            DrawSuffix(g, l.Move, 102, "分钟");
            DrawSettingLabel(g, l.Move, 144, "活动计时");
            DrawSuffix(g, l.Move, 144, "分钟");

            DrawSettingLabel(g, l.Water, 99, "提醒间隔");
            DrawSuffix(g, l.Water, 99, "分钟");

            DrawSettingLabel(g, l.Sleep, 101, "目标就寝");
            DrawSettingLabel(g, l.Sleep, 142, "目标起床");
            DrawSettingLabel(g, l.Sleep, 183, "提前收尾");
            DrawSuffix(g, l.Sleep, 183, "分钟");
            DrawSettingLabel(g, l.Sleep, 224, "超时后提醒间隔");
            DrawSuffix(g, l.Sleep, 224, "分钟");
            DrawSleepPreview(g, l.Sleep);

            DrawSettingLabel(g, l.Prefs, 94, "提醒音");
            DrawSettingLabel(g, l.Prefs, 134, "开机后自动启动（最小化到托盘）");
            DrawSettingLabel(g, l.Prefs, 174, "离开电脑超过");
            DrawSettingLabel(g, l.Prefs, 214, "全屏或演示时自动延后工作提醒");
            DrawSettingLabel(g, l.Prefs, 254, "休息前 30 秒显示预告");
            DrawIdleSuffix(g, l.Prefs, 174);

            if (IsDirty)
            {
                Theme.DrawText(g, "有未保存的修改", Theme.F(9.5f, FontStyle.Bold), Theme.Orange, new Rectangle(_resetButton.Left - 300, _resetButton.Top + 9, 280, 24), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            }
            else
            {
                Theme.DrawText(g, "设置保存在本机", Theme.F(9.5f), Theme.Muted, new Rectangle(_resetButton.Left - 300, _resetButton.Top + 9, 280, 24), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            }
        }

        private void DrawCardHeader(Graphics g, RectangleF rect, Glyph glyph, Color accent, Color soft, string title, string subtitle)
        {
            Theme.Card(g, rect);
            float x = rect.X + 22;
            float y = rect.Y + 18;
            Theme.FillRound(g, soft, new RectangleF(x, y, 40, 40), 20f);
            Theme.DrawGlyph(g, glyph, new RectangleF(x + 10, y + 10, 20, 20), accent, 1.9f);
            Theme.DrawText(g, title, Theme.F(13.5f, FontStyle.Bold), Theme.Ink, new Rectangle((int)x + 52, (int)y - 2, (int)rect.Width - 150, 27), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, subtitle, Theme.F(9.5f), Theme.Muted, new Rectangle((int)x + 52, (int)y + 23, (int)rect.Width - 134, 23), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            using (Pen line = new Pen(Theme.Line, 1f))
            {
                g.DrawLine(line, rect.X + 22, rect.Y + 78, rect.Right - 22, rect.Y + 78);
            }
        }

        private void DrawPrefsHeader(Graphics g, RectangleF rect)
        {
            Theme.Card(g, rect);
            Theme.DrawText(g, "常驻与提醒方式", Theme.F(13.5f, FontStyle.Bold), Theme.Ink, new Rectangle((int)rect.X + 24, (int)rect.Y + 16, 260, 28), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "所有偏好只保存在本机，不联网、不上传。", Theme.F(9.5f), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 43, (int)rect.Width - 48, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            using (Pen line = new Pen(Theme.Line, 1f))
            {
                g.DrawLine(line, rect.X + 22, rect.Y + 76, rect.Right - 22, rect.Y + 76);
            }
        }

        private void DrawSettingLabel(Graphics g, RectangleF rect, int offsetY, string label)
        {
            Theme.DrawText(g, label, Theme.F(10.5f), Theme.Ink, new Rectangle((int)rect.X + 24, (int)rect.Y + offsetY, (int)rect.Width - 230, 30), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private void DrawSuffix(Graphics g, RectangleF rect, int offsetY, string suffix)
        {
            Theme.DrawText(g, suffix, Theme.F(10f), Theme.Muted, new Rectangle((int)rect.Right - 68, (int)rect.Y + offsetY, 44, 30), TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private void DrawIdleSuffix(Graphics g, RectangleF rect, int offsetY)
        {
            Theme.DrawText(g, "分钟计为休息", Theme.F(9.5f), Theme.Muted, new Rectangle((int)rect.Right - 124, (int)rect.Y + offsetY, 102, 30), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private void DrawInfoPill(Graphics g, RectangleF rect, string text, Color soft, Color accent)
        {
            RectangleF pill = new RectangleF(rect.X + 24, rect.Bottom - 40, 118, 25);
            Theme.FillRound(g, soft, pill, 12.5f);
            Theme.Centered(g, text, Theme.F(9f, FontStyle.Bold), accent, Rectangle.Round(pill));
        }

        private void DrawSleepPreview(Graphics g, RectangleF rect)
        {
            RectangleF area = new RectangleF(rect.X + 24, rect.Y + 270, rect.Width - 48, 56);
            Color soft = Color.FromArgb(255, 243, 234);
            Theme.FillRound(g, soft, area, 8f);
            if (!_sleepOn.Checked)
            {
                Theme.Centered(g, "睡眠提醒已关闭", Theme.F(10.5f, FontStyle.Bold), Theme.Muted, Rectangle.Round(area));
                return;
            }
            DateTime bed = _bedTime.Value;
            DateTime wind = bed.AddMinutes(-(int)_windLead.Value);
            string line = wind.ToString("HH:mm", CultureInfo.InvariantCulture) + " 开始收尾   ·   " +
                          bed.ToString("HH:mm", CultureInfo.InvariantCulture) + " 就寝   ·   " +
                          _wakeTime.Value.ToString("HH:mm", CultureInfo.InvariantCulture) + " 起床";
            Theme.Centered(g, line, Theme.F(10.5f, FontStyle.Bold), Theme.Danger, Rectangle.Round(area));
        }

        private sealed class LayoutInfo
        {
            public RectangleF Eye;
            public RectangleF Move;
            public RectangleF Water;
            public RectangleF Sleep;
            public RectangleF Prefs;
        }
    }
}
