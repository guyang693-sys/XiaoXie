// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace XiaoXie
{
    internal sealed class ScreenView : UserControl
    {
        private readonly ScreenController _controller;
        private readonly ScreenSettings _settings;
        private readonly SliderControl _brightnessSlider;
        private readonly SliderControl _nightSlider;
        private readonly ToggleSwitch _nightToggle;
        private readonly System.Windows.Forms.Timer _brightnessTimer;
        private readonly List<HitTarget> _hits;
        private string _hoverKey;
        private int _brightnessValue;
        private int _nightIntensityValue;
        private int _pendingBrightness;

        public bool NightEnabled
        {
            get { return _controller.Night.Enabled; }
        }

        public int NightIntensity
        {
            get { return _nightIntensityValue; }
        }

        public int BrightnessValue
        {
            get { return _brightnessValue; }
        }

        public ScreenView(ScreenController controller)
        {
            _controller = controller;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            _hits = new List<HitTarget>();
            _hoverKey = "";
            _settings = ScreenSettingsStore.Load();
            _settings.Sanitize();
            _nightIntensityValue = _settings.NightIntensity;

            _brightnessSlider = new SliderControl();
            _brightnessSlider.BackColor = Theme.Surface;
            _brightnessSlider.AccentColor = Theme.Orange;
            _brightnessSlider.Configure(5, 100, 80, 1);
            _brightnessSlider.ValueChanged += BrightnessSliderChanged;
            _brightnessSlider.ValueCommitted += delegate { ApplyBrightnessNow(); };

            _nightSlider = new SliderControl();
            _nightSlider.BackColor = Theme.Surface;
            _nightSlider.AccentColor = Theme.Danger;
            _nightSlider.Configure(10, 60, _nightIntensityValue, 1);
            _nightSlider.ValueChanged += NightSliderChanged;

            _nightToggle = new ToggleSwitch();
            _nightToggle.BackColor = Theme.Surface;
            _nightToggle.AccentColor = Theme.Danger;
            _nightToggle.Checked = _settings.NightModeEnabled;
            _nightToggle.CheckedChanged += delegate { ApplyNightMode(); };

            Controls.Add(_brightnessSlider);
            Controls.Add(_nightSlider);
            Controls.Add(_nightToggle);

            _brightnessTimer = new System.Windows.Forms.Timer();
            _brightnessTimer.Interval = 130;
            _brightnessTimer.Tick += delegate
            {
                _brightnessTimer.Stop();
                ApplyBrightnessNow();
            };

            _controller.Night.SetEnabled(_settings.NightModeEnabled, _nightIntensityValue);
            RefreshBrightness();
            LayoutControls();
        }

        public void SetNightModeFromTray(bool enabled)
        {
            _nightToggle.Checked = enabled;
            ApplyNightMode();
        }

        private void LayoutControls()
        {
            LayoutInfo layout = GetLayout();
            _brightnessSlider.Location = new Point((int)layout.Brightness.X + 22, (int)layout.Brightness.Y + 104);
            _brightnessSlider.Width = (int)layout.Brightness.Width - 44;
            _nightSlider.Location = new Point((int)layout.Night.X + 22, (int)layout.Night.Y + 117);
            _nightSlider.Width = (int)layout.Night.Width - 44;
            _nightToggle.Location = new Point((int)layout.Night.Right - 24 - _nightToggle.Width, (int)layout.Night.Y + 22);
        }

        private void RefreshBrightness()
        {
            bool ok = _controller.Brightness.Refresh();
            if (ok)
            {
                _brightnessValue = MathUtil.Clamp(_controller.Brightness.CurrentPercent, 5, 100);
            }
            else
            {
                _brightnessValue = 80;
            }
            _brightnessSlider.Value = _brightnessValue;
            _brightnessSlider.Enabled = ok;
            _brightnessSlider.Invalidate();
            Invalidate();
        }

        private void BrightnessSliderChanged(object sender, EventArgs e)
        {
            _brightnessValue = _brightnessSlider.Value;
            _pendingBrightness = _brightnessValue;
            _brightnessTimer.Stop();
            _brightnessTimer.Start();
            Invalidate();
        }

        private void ApplyBrightnessNow()
        {
            _brightnessTimer.Stop();
            if (!_controller.Brightness.IsSupported) return;
            _pendingBrightness = MathUtil.Clamp(_brightnessValue, 5, 100);
            if (_pendingBrightness == _controller.Brightness.CurrentPercent)
            {
                Invalidate();
                return;
            }
            bool ok = _controller.Brightness.SetBrightness(_pendingBrightness);
            if (ok)
            {
                _brightnessValue = _pendingBrightness;
            }
            else
            {
                _brightnessValue = _controller.Brightness.CurrentPercent;
                _brightnessSlider.Value = _brightnessValue;
            }
            Invalidate();
        }

        private void NightSliderChanged(object sender, EventArgs e)
        {
            _nightIntensityValue = _nightSlider.Value;
            _settings.NightIntensity = _nightIntensityValue;
            _controller.Night.SetIntensity(_nightIntensityValue);
            ScreenSettingsStore.Save(_settings);
            Invalidate();
        }

        private void ApplyNightMode()
        {
            _settings.NightModeEnabled = _nightToggle.Checked;
            _settings.NightIntensity = _nightIntensityValue;
            _controller.Night.SetEnabled(_settings.NightModeEnabled, _nightIntensityValue);
            ScreenSettingsStore.Save(_settings);
            Invalidate();
        }

        private void SetBrightnessPreset(int percent)
        {
            if (!_controller.Brightness.IsSupported) return;
            _brightnessValue = MathUtil.Clamp(percent, 5, 100);
            _brightnessSlider.Value = _brightnessValue;
            ApplyBrightnessNow();
        }

        private void SetNightPreset(int intensity)
        {
            _nightIntensityValue = MathUtil.Clamp(intensity, 10, 60);
            _nightSlider.Value = _nightIntensityValue;
            _settings.NightIntensity = _nightIntensityValue;
            _controller.Night.SetIntensity(_nightIntensityValue);
            ScreenSettingsStore.Save(_settings);
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutControls();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _brightnessTimer != null)
            {
                _brightnessTimer.Stop();
                _brightnessTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private LayoutInfo GetLayout()
        {
            LayoutInfo l = new LayoutInfo();
            int margin = 32;
            int top = 14;
            int gap = 18;
            int inner = Math.Max(860, ClientSize.Width - margin * 2);
            int col = (inner - gap) / 2;
            l.Brightness = new RectangleF(margin, top, col, 326);
            l.Night = new RectangleF(margin + col + gap, top, col, 326);
            l.Info = new RectangleF(margin, top + 342, inner, Math.Max(180, ClientSize.Height - (top + 342) - 22));
            return l;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Background);
            _hits.Clear();
            LayoutInfo layout = GetLayout();
            DrawBrightnessCard(g, layout.Brightness);
            DrawNightCard(g, layout.Night);
            DrawInfoCard(g, layout.Info);
        }

        private void DrawBrightnessCard(Graphics g, RectangleF rect)
        {
            Theme.Card(g, rect);
            float x = rect.X + 24;
            float y = rect.Y + 18;
            Theme.FillRound(g, Theme.OrangeSoft, new RectangleF(x, y, 42, 42), 21f);
            DrawSun(g, new RectangleF(x + 11, y + 11, 20, 20), Theme.Orange);
            Theme.DrawText(g, "屏幕亮度", Theme.F(15f, FontStyle.Bold), Theme.Ink, new Rectangle((int)x + 54, (int)y - 3, 220, 30), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            string subtitle = _controller.Brightness.IsSupported
                ? _controller.Brightness.InterfaceName + " · " + _controller.Brightness.MonitorSummary
                : "等待检测可控显示器";
            Theme.DrawText(g, subtitle, Theme.F(9.5f), Theme.Muted, new Rectangle((int)x + 54, (int)y + 24, 270, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            string valueText = _controller.Brightness.IsSupported ? _brightnessValue.ToString(CultureInfo.InvariantCulture) + "%" : "—";
            Theme.DrawText(g, valueText, Theme.F(25f, FontStyle.Bold), _controller.Brightness.IsSupported ? Theme.Orange : Theme.Muted, new Rectangle((int)rect.Right - 128, (int)y - 4, 104, 45), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "拖动滑块", Theme.F(9f), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 84, 130, 20), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "5% 较暗", Theme.F(9f), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 149, 110, 20), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "100% 较亮", Theme.F(9f), Theme.Muted, new Rectangle((int)rect.Right - 134, (int)rect.Y + 149, 110, 20), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);

            Theme.DrawText(g, "快捷亮度", Theme.F(9.3f, FontStyle.Bold), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 184, 120, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            int[] presets = { 30, 50, 70, 85, 100 };
            int px = (int)rect.X + 24;
            for (int i = 0; i < presets.Length; i++)
            {
                int value = presets[i];
                RectangleF chip = new RectangleF(px, rect.Y + 211, 58, 31);
                string key = "brightPreset:" + value.ToString(CultureInfo.InvariantCulture);
                bool selected = _controller.Brightness.IsSupported && Math.Abs(_brightnessValue - value) <= 1;
                DrawPillButton(g, chip, value.ToString(CultureInfo.InvariantCulture) + "%", key, selected, _controller.Brightness.IsSupported, Theme.Orange, Theme.OrangeSoft);
                if (_controller.Brightness.IsSupported) AddHit(key, chip);
                px += 66;
            }

            RectangleF strip = new RectangleF(rect.X + 22, rect.Y + 260, rect.Width - 44, 48);
            if (_controller.Brightness.IsSupported)
            {
                Theme.FillRound(g, Theme.SurfaceSoft, strip, 8f);
                using (SolidBrush dot = new SolidBrush(Theme.Orange))
                {
                    g.FillEllipse(dot, strip.X + 15, strip.Y + 20, 8, 8);
                }
                Theme.DrawText(g, _controller.Brightness.InterfaceName + " 已连接", Theme.F(9.8f, FontStyle.Bold), Theme.Ink, new Rectangle((int)strip.X + 31, (int)strip.Y, 170, (int)strip.Height), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

                RectangleF refresh = new RectangleF(strip.Right - 178, strip.Y + 9, 78, 30);
                RectangleF restore = new RectangleF(strip.Right - 92, strip.Y + 9, 78, 30);
                DrawStripButton(g, refresh, "重新检测", "refresh", true, Theme.Teal);
                DrawStripButton(g, restore, "恢复初始", "restore", _brightnessValue != _controller.Brightness.InitialPercent, Theme.Teal);
                AddHit("refresh", refresh);
                if (_brightnessValue != _controller.Brightness.InitialPercent) AddHit("restore", restore);
            }
            else
            {
                Theme.FillRound(g, Theme.DangerSoft, strip, 8f);
                Theme.DrawText(g, "未检测到可控亮度接口", Theme.F(9.8f, FontStyle.Bold), Theme.Danger, new Rectangle((int)strip.X + 14, (int)strip.Y, 230, (int)strip.Height), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                RectangleF refresh = new RectangleF(strip.Right - 96, strip.Y + 9, 82, 30);
                DrawStripButton(g, refresh, "重新检测", "refresh", true, Theme.Danger);
                AddHit("refresh", refresh);
            }
        }

        private void DrawNightCard(Graphics g, RectangleF rect)
        {
            Theme.Card(g, rect);
            float x = rect.X + 24;
            float y = rect.Y + 18;
            Theme.FillRound(g, Theme.OrangeSoft, new RectangleF(x, y, 42, 42), 21f);
            Theme.DrawGlyph(g, Glyph.Moon, new RectangleF(x + 11, y + 11, 20, 20), Theme.Danger, 2.0f);
            Theme.DrawText(g, "夜间模式", Theme.F(15f, FontStyle.Bold), Theme.Ink, new Rectangle((int)x + 54, (int)y - 3, 220, 30), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "暖色护眼覆盖层 · 点击穿透 · 全屏生效", Theme.F(9.5f), Theme.Muted, new Rectangle((int)x + 54, (int)y + 24, 320, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            Theme.DrawText(g, "暖色强度", Theme.F(9.3f, FontStyle.Bold), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 86, 120, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, _nightIntensityValue.ToString(CultureInfo.InvariantCulture) + "%", Theme.F(13f, FontStyle.Bold), Theme.Danger, new Rectangle((int)rect.Right - 108, (int)rect.Y + 82, 84, 28), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "轻柔", Theme.F(9f), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 161, 80, 20), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "深暖", Theme.F(9f), Theme.Muted, new Rectangle((int)rect.Right - 104, (int)rect.Y + 161, 80, 20), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);

            Theme.DrawText(g, "快捷强度", Theme.F(9.3f, FontStyle.Bold), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 191, 120, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            int[] presets = { 20, 35, 50, 60 };
            string[] presetLabels = { "轻柔 20%", "标准 35%", "深暖 50%", "睡前 60%" };
            int px = (int)rect.X + 24;
            for (int i = 0; i < presets.Length; i++)
            {
                int value = presets[i];
                RectangleF chip = new RectangleF(px, rect.Y + 217, 94, 31);
                string key = "nightPreset:" + value.ToString(CultureInfo.InvariantCulture);
                bool selected = Math.Abs(_nightIntensityValue - value) <= 1;
                DrawPillButton(g, chip, presetLabels[i], key, selected, true, Theme.Danger, Theme.OrangeSoft);
                AddHit(key, chip);
                px += 102;
            }

            RectangleF strip = new RectangleF(rect.X + 22, rect.Y + 260, rect.Width - 44, 48);
            bool enabled = _controller.Night.Enabled;
            Theme.FillRound(g, enabled ? Theme.OrangeSoft : Theme.SurfaceSoft, strip, 8f);
            using (SolidBrush dot = new SolidBrush(enabled ? Theme.Danger : Color.FromArgb(171, 185, 179)))
            {
                g.FillEllipse(dot, strip.X + 15, strip.Y + 20, 8, 8);
            }
            string status = enabled
                ? "已开启 · 覆盖 " + _controller.Night.OverlayCount.ToString(CultureInfo.InvariantCulture) + " 块屏幕"
                : "已关闭，开启后立即呈现暖色";
            Theme.DrawText(g, status, Theme.F(9.8f, FontStyle.Bold), enabled ? Theme.Danger : Theme.Muted, new Rectangle((int)strip.X + 31, (int)strip.Y, (int)strip.Width - 48, (int)strip.Height), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void DrawInfoCard(Graphics g, RectangleF rect)
        {
            Theme.Card(g, rect);
            Theme.DrawText(g, "工作方式与边界", Theme.F(14f, FontStyle.Bold), Theme.Ink, new Rectangle((int)rect.X + 24, (int)rect.Y + 18, 300, 30), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "夜间模式与亮度控制彼此独立，可随时关闭；它们不会暂停健康提醒。", Theme.F(9.7f), Theme.Muted, new Rectangle((int)rect.X + 24, (int)rect.Y + 48, (int)rect.Width - 48, 23), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            using (Pen line = new Pen(Theme.Line, 1f))
            {
                g.DrawLine(line, rect.X + 24, rect.Y + 82, rect.Right - 24, rect.Y + 82);
            }

            float colGap = 34f;
            float colW = (rect.Width - 48f - colGap) / 2f;
            float leftX = rect.X + 24;
            float rightX = leftX + colW + colGap;
            float titleY = rect.Y + 102;
            DrawInfoHeader(g, leftX, titleY, Theme.Danger, "夜间模式");
            DrawInfoHeader(g, rightX, titleY, Theme.Blue, "亮度控制");

            DrawInfoLine(g, leftX, titleY + 42, colW - 16, Theme.Danger, "暖色覆盖层点击穿透，不挡住鼠标和键盘操作。");
            DrawInfoLine(g, leftX, titleY + 82, colW - 16, Theme.Danger, "不修改显卡色温，也不写入显示器硬件设置。");
            DrawInfoLine(g, leftX, titleY + 122, colW - 16, Theme.Danger, "关闭开关、退出小歇或锁屏后恢复原本色彩。");

            DrawInfoLine(g, rightX, titleY + 42, colW - 16, Theme.Blue, "优先用 DDC/CI 调整外接显示器的真实背光亮度。");
            DrawInfoLine(g, rightX, titleY + 82, colW - 16, Theme.Blue, "没有 DDC/CI 时自动尝试 Windows 系统亮度接口。");
            DrawInfoLine(g, rightX, titleY + 122, colW - 16, Theme.Blue, "多台可控显示器会同步调整；可在显示器菜单开启 DDC/CI。");
        }

        private static void DrawInfoHeader(Graphics g, float x, float y, Color accent, string text)
        {
            Theme.FillRound(g, accent, new RectangleF(x, y + 4, 5, 20), 2.5f);
            Theme.DrawText(g, text, Theme.F(11.5f, FontStyle.Bold), Theme.Ink, new Rectangle((int)x + 14, (int)y, 200, 28), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private static void DrawInfoLine(Graphics g, float x, float y, float width, Color accent, string text)
        {
            using (SolidBrush dot = new SolidBrush(Theme.Blend(accent, Color.White, 0.35)))
            {
                g.FillEllipse(dot, x + 1, y + 10, 6, 6);
            }
            Theme.DrawText(g, text, Theme.F(10.2f), Theme.Muted, new Rectangle((int)x + 16, (int)y, (int)width, 34), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.VerticalCenter);
        }

        private void DrawPillButton(Graphics g, RectangleF rect, string text, string key, bool selected, bool enabled, Color accent, Color soft)
        {
            Color fill;
            Color fore;
            Color border;
            if (!enabled)
            {
                fill = Color.FromArgb(244, 247, 245);
                fore = Color.FromArgb(170, 182, 177);
                border = Theme.Line;
            }
            else if (selected)
            {
                fill = accent;
                fore = Color.White;
                border = accent;
            }
            else
            {
                fill = _hoverKey == key ? Theme.Blend(soft, accent, 0.10) : Color.White;
                fore = accent;
                border = Theme.Blend(accent, Color.White, 0.55);
            }
            Theme.FillRound(g, fill, rect, 15.5f);
            Theme.DrawRound(g, border, rect, 15.5f, 1f);
            Theme.Centered(g, text, Theme.F(9.2f, FontStyle.Bold), fore, Rectangle.Round(rect));
        }

        private void DrawStripButton(Graphics g, RectangleF rect, string text, string key, bool enabled, Color accent)
        {
            Color fill = enabled && _hoverKey == key ? Theme.TealSoft : Color.White;
            if (accent == Theme.Danger && enabled && _hoverKey == key) fill = Theme.DangerSoft;
            Theme.FillRound(g, fill, rect, 7f);
            Theme.DrawRound(g, Theme.Blend(accent, Color.White, 0.58), rect, 7f, 1f);
            Theme.Centered(g, text, Theme.F(8.8f, FontStyle.Bold), enabled ? accent : Color.FromArgb(171, 184, 178), Rectangle.Round(rect));
        }

        private static void DrawSun(Graphics g, RectangleF rect, Color color)
        {
            using (Pen pen = new Pen(color, 1.8f))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = rect.X + rect.Width / 2f;
                float cy = rect.Y + rect.Height / 2f;
                g.DrawEllipse(pen, cx - 4.2f, cy - 4.2f, 8.4f, 8.4f);
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4.0;
                    float x1 = cx + (float)Math.Cos(angle) * 7.6f;
                    float y1 = cy + (float)Math.Sin(angle) * 7.6f;
                    float x2 = cx + (float)Math.Cos(angle) * 10f;
                    float y2 = cy + (float)Math.Sin(angle) * 10f;
                    g.DrawLine(pen, x1, y1, x2, y2);
                }
            }
        }

        private void AddHit(string key, RectangleF rect)
        {
            HitTarget hit = new HitTarget();
            hit.Key = key;
            hit.Rect = rect;
            _hits.Add(hit);
        }

        private string HitAt(Point p)
        {
            PointF point = new PointF(p.X, p.Y);
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (_hits[i].Rect.Contains(point)) return _hits[i].Key;
            }
            return "";
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            string key = HitAt(e.Location);
            if (!String.Equals(key, _hoverKey, StringComparison.Ordinal))
            {
                _hoverKey = key;
                Cursor = key.Length == 0 ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hoverKey.Length > 0)
            {
                _hoverKey = "";
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                string key = HitAt(e.Location);
                if (key == "refresh")
                {
                    RefreshBrightness();
                }
                else if (key == "restore" && _controller.Brightness.IsSupported)
                {
                    SetBrightnessPreset(_controller.Brightness.InitialPercent);
                }
                else if (key.StartsWith("brightPreset:", StringComparison.Ordinal))
                {
                    int value;
                    if (Int32.TryParse(key.Substring(13), out value)) SetBrightnessPreset(value);
                }
                else if (key.StartsWith("nightPreset:", StringComparison.Ordinal))
                {
                    int value;
                    if (Int32.TryParse(key.Substring(12), out value)) SetNightPreset(value);
                }
            }
            base.OnMouseUp(e);
        }

        private sealed class LayoutInfo
        {
            public RectangleF Brightness;
            public RectangleF Night;
            public RectangleF Info;
        }

        private sealed class HitTarget
        {
            public string Key;
            public RectangleF Rect;
        }
    }
}
