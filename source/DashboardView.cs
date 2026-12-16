// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace XiaoXie
{
    internal sealed class DashboardView : UserControl
    {
        private DashboardState _state;
        private RectangleF _primaryRect;
        private RectangleF _secondaryRect;
        private RectangleF _sleepButtonRect;
        private int _hover;

        public event Action<ReminderKind> StartReminder;
        public event Action ResumeRequested;
        public event Action PauseRequested;
        public event Action OpenSettingsRequested;
        public event Action WindDownRequested;

        public DashboardView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
        }

        public void SetState(DashboardState state)
        {
            _state = state;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Background);
            if (_state == null) return;

            int margin = 32;
            int gap = 16;
            int top = 14;
            int innerW = Math.Max(760, ClientSize.Width - margin * 2);
            int statsW = Math.Min(358, (int)(innerW * 0.37));
            int nowW = innerW - statsW - gap;
            RectangleF nowRect = new RectangleF(margin, top, nowW, 248);
            RectangleF statsRect = new RectangleF(margin + nowW + gap, top, statsW, 248);
            DrawNowCard(g, nowRect);
            DrawStatsCard(g, statsRect);

            Theme.DrawText(g, "今天的轻提醒", Theme.F(13f, FontStyle.Bold), Theme.Ink, new Rectangle(margin, 278, 260, 26), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "按身体活动自动开启下一轮", Theme.F(9.5f), Theme.Muted, new Rectangle(ClientSize.Width - margin - 260, 279, 260, 24), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);

            int cardsY = 311;
            int cardsH = 144;
            int cardW = (innerW - gap * 2) / 3;
            int lastW = innerW - cardW * 2 - gap * 2;
            DrawScheduleCard(g, new RectangleF(margin, cardsY, cardW, cardsH), "眼睛远眺", _state.Eye);
            DrawScheduleCard(g, new RectangleF(margin + cardW + gap, cardsY, cardW, cardsH), "起身活动", _state.Move);
            DrawScheduleCard(g, new RectangleF(margin + (cardW + gap) * 2, cardsY, lastW, cardsH), "喝水", _state.Water);

            int sleepY = 473;
            int sleepH = Math.Max(170, ClientSize.Height - sleepY - 22);
            RectangleF sleepRect = new RectangleF(margin, sleepY, innerW, sleepH);
            DrawSleepCard(g, sleepRect);
        }

        private void DrawNowCard(Graphics g, RectangleF rect)
        {
            Theme.Card(g, rect);
            float x = rect.X + 28;
            float y = rect.Y + 20;
            Color accent = _state.NextAccent;

            using (SolidBrush dot = new SolidBrush(accent))
            {
                g.FillEllipse(dot, x, y + 5, 7, 7);
            }
            Theme.DrawText(g, _state.NextEyebrow, Theme.F(10f, FontStyle.Bold), accent, new Rectangle((int)x + 14, (int)y - 1, (int)rect.Width - 190, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, _state.NextTitle, Theme.F(21f, FontStyle.Bold), Theme.Ink, new Rectangle((int)x, (int)y + 25, (int)rect.Width - 174, 38), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Theme.DrawText(g, _state.NextSubtitle, Theme.F(10.5f), Theme.Muted, new Rectangle((int)x, (int)y + 70, (int)rect.Width - 174, 40), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            Theme.DrawText(g, _state.NextTimeText, Theme.F(29f, FontStyle.Bold), accent, new Rectangle((int)x - 1, (int)y + 112, (int)rect.Width - 176, 50), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            DrawProgressRing(g, new RectangleF(rect.Right - 143, rect.Y + 48, 112, 112), accent, _state.NextSoft, _state.Progress);
            Theme.Centered(g, "本轮进度", Theme.F(9.5f), Theme.Muted, new Rectangle((int)rect.Right - 148, (int)rect.Y + 168, 122, 20));

            int buttonY = (int)rect.Bottom - 60;
            _primaryRect = new RectangleF(x, buttonY, 158, 42);
            _secondaryRect = new RectangleF(_primaryRect.Right + 12, buttonY, 134, 42);

            bool primaryEnabled = _state.Status != ReminderStatus.Away;
            Color primaryFill = accent;
            if (!primaryEnabled) primaryFill = Theme.Blend(accent, Color.White, 0.56);
            else if (_hover == 1) primaryFill = Theme.Blend(accent, Color.Black, 0.10);
            Theme.FillRound(g, primaryFill, _primaryRect, 8f);
            Theme.Centered(g, PrimaryLabel(), Theme.F(10.5f, FontStyle.Bold), Color.White, Rectangle.Round(_primaryRect));

            if (ShowSecondary())
            {
                Color secondaryFill = _hover == 2 ? Theme.Blend(_state.NextSoft, accent, 0.09) : Color.White;
                Theme.FillRound(g, secondaryFill, _secondaryRect, 8f);
                Theme.DrawRound(g, Theme.Blend(accent, Color.White, 0.55), _secondaryRect, 8f, 1f);
                Theme.Centered(g, "暂停 30 分钟", Theme.F(10.5f, FontStyle.Bold), accent, Rectangle.Round(_secondaryRect));
            }
        }

        private void DrawProgressRing(Graphics g, RectangleF rect, Color accent, Color soft, double progress)
        {
            Theme.FillRound(g, soft, rect, rect.Width / 2f);
            using (Pen basePen = new Pen(Theme.Blend(accent, Color.White, 0.80), 8f))
            using (Pen arc = new Pen(accent, 8f))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                RectangleF inner = new RectangleF(rect.X + 11, rect.Y + 11, rect.Width - 22, rect.Height - 22);
                g.DrawEllipse(basePen, inner);
                double p = Math.Max(0, Math.Min(1, progress));
                if (p >= 0.999)
                {
                    g.DrawEllipse(arc, inner);
                }
                else if (p > 0.005)
                {
                    arc.StartCap = LineCap.Flat;
                    g.DrawArc(arc, inner, -90f, (float)(360.0 * p));
                }
            }
            int percent = (int)Math.Round(Math.Max(0, Math.Min(1, progress)) * 100);
            Theme.Centered(g, percent.ToString(CultureInfo.InvariantCulture) + "%", Theme.F(15f, FontStyle.Bold), accent, new Rectangle((int)rect.X, (int)rect.Y + 12, (int)rect.Width, 54));
            Theme.Centered(g, "节奏", Theme.F(9f), Theme.Muted, new Rectangle((int)rect.X, (int)rect.Y + 57, (int)rect.Width, 24));
        }

        private void DrawStatsCard(Graphics g, RectangleF rect)
        {
            Theme.Card(g, rect);
            Theme.DrawText(g, "今日已完成", Theme.F(13.5f, FontStyle.Bold), Theme.Ink, new Rectangle((int)rect.X + 24, (int)rect.Y + 18, 180, 28), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            string date = DateTime.Now.ToString("MM月dd日", CultureInfo.GetCultureInfo("zh-CN"));
            Theme.DrawText(g, date, Theme.F(9.5f), Theme.Muted, new Rectangle((int)rect.Right - 112, (int)rect.Y + 19, 88, 26), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);

            DrawStatRow(g, rect, 57, Glyph.Eye, Theme.Teal, Theme.TealSoft, "远眺", _state.DoneEye.ToString(CultureInfo.InvariantCulture) + " 次");
            DrawStatRow(g, rect, 97, Glyph.Move, Theme.Orange, Theme.OrangeSoft, "起身活动", _state.DoneMove.ToString(CultureInfo.InvariantCulture) + " 次");
            DrawStatRow(g, rect, 137, Glyph.Water, Theme.Blue, Theme.BlueSoft, "喝水", _state.DoneWater.ToString(CultureInfo.InvariantCulture) + " 次");
            DrawStatRow(g, rect, 177, Glyph.Moon, Theme.Danger, Theme.OrangeSoft, "连续在线", _state.SittingMinutes.ToString(CultureInfo.InvariantCulture) + " 分钟");
        }

        private void DrawStatRow(Graphics g, RectangleF card, int offsetY, Glyph glyph, Color accent, Color soft, string label, string value)
        {
            float x = card.X + 24;
            float y = card.Y + offsetY;
            Theme.FillRound(g, soft, new RectangleF(x, y, 30, 30), 15f);
            Theme.DrawGlyph(g, glyph, new RectangleF(x + 7, y + 7, 16, 16), accent, 1.6f);
            Theme.DrawText(g, label, Theme.F(11.5f), Theme.Ink, new Rectangle((int)x + 43, (int)y - 1, 110, 32), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, value, Theme.F(11.5f, FontStyle.Bold), accent, new Rectangle((int)card.Right - 128, (int)y - 1, 104, 32), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private void DrawScheduleCard(Graphics g, RectangleF rect, string title, ReminderSlotInfo slot)
        {
            Theme.Card(g, rect);
            Color accent = slot.Enabled ? slot.Accent : Theme.Muted;
            Color soft = slot.Enabled ? slot.Soft : Color.FromArgb(239, 243, 240);
            float x = rect.X + 20;
            float y = rect.Y + 18;
            Theme.FillRound(g, soft, new RectangleF(x, y, 40, 40), 20f);
            Theme.DrawGlyph(g, slot.Icon, new RectangleF(x + 10, y + 10, 20, 20), accent, 1.9f);
            Theme.DrawText(g, title, Theme.F(12.5f, FontStyle.Bold), slot.Enabled ? Theme.Ink : Theme.Muted, new Rectangle((int)x + 52, (int)y - 2, (int)rect.Width - 84, 28), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, slot.Status, Theme.F(9.5f, FontStyle.Bold), accent, new Rectangle((int)x + 52, (int)y + 25, (int)rect.Width - 84, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            using (Pen line = new Pen(Theme.Line, 1f))
            {
                g.DrawLine(line, rect.X + 20, rect.Y + 78, rect.Right - 20, rect.Y + 78);
            }
            Theme.DrawText(g, slot.Cadence, Theme.F(9.5f), Theme.Muted, new Rectangle((int)rect.X + 20, (int)rect.Y + 91, (int)rect.Width - 40, 42), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
        }

        private void DrawSleepCard(Graphics g, RectangleF rect)
        {
            bool disabled = _state.SleepPhase == SleepPhase.Disabled;
            Color fill = disabled ? Theme.SurfaceSoft : Theme.OrangeSoft;
            Color border = disabled ? Theme.Line : Color.FromArgb(242, 214, 198);
            Color accent = disabled ? Theme.Muted : Theme.Danger;
            Theme.FillRound(g, fill, rect, 8f);
            Theme.DrawRound(g, border, rect, 8f, 1f);

            float x = rect.X + 24;
            float y = rect.Y + 22;
            float textX = x + 64;
            Theme.FillRound(g, disabled ? Color.FromArgb(235, 240, 236) : Color.FromArgb(255, 223, 204), new RectangleF(x, y + 2, 46, 46), 23f);
            Theme.DrawGlyph(g, Glyph.Moon, new RectangleF(x + 11, y + 13, 24, 24), accent, 2.0f);
            Theme.DrawText(g, "今晚的收尾计划", Theme.F(10f, FontStyle.Bold), accent, new Rectangle((int)textX, (int)y - 2, 280, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, _state.SleepHeadline, Theme.F(17f, FontStyle.Bold), disabled ? Theme.Muted : Theme.Ink, new Rectangle((int)textX, (int)y + 19, (int)rect.Width - 282, 36), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            Theme.DrawText(g, _state.SleepSummary, Theme.F(10.5f), Theme.Muted, new Rectangle((int)textX, (int)y + 58, (int)rect.Width - 286, 45), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis);

            bool buttonEnabled = !disabled && _state.SleepPhase != SleepPhase.Quiet;
            _sleepButtonRect = new RectangleF(rect.Right - 146, rect.Y + 48, 122, 42);
            Color buttonFill = buttonEnabled ? Theme.Orange : Color.FromArgb(240, 228, 220);
            if (buttonEnabled && _hover == 3) buttonFill = Theme.OrangeHover;
            Theme.FillRound(g, buttonFill, _sleepButtonRect, 8f);
            string buttonText = disabled ? "去设置" : _state.SleepPhase == SleepPhase.Quiet ? "今晚已静音" : "现在收尾";
            Theme.Centered(g, buttonText, Theme.F(10.5f, FontStyle.Bold), disabled || _state.SleepPhase == SleepPhase.Quiet ? Theme.Muted : Color.White, Rectangle.Round(_sleepButtonRect));

            if (rect.Height >= 176)
            {
                float timelineY = rect.Bottom - 40;
                DrawMilestone(g, textX, timelineY, _state.WindText, "开始收尾", accent, 0);
                DrawMilestone(g, textX + 164, timelineY, _state.BedText, "目标就寝", accent, 1);
                DrawMilestone(g, textX + 328, timelineY, _state.WakeText, "目标起床", accent, 2);
            }
        }

        private void DrawMilestone(Graphics g, float x, float y, string time, string label, Color accent, int index)
        {
            using (SolidBrush dot = new SolidBrush(index == 1 ? accent : Color.White))
            using (Pen ring = new Pen(accent, 1.5f))
            {
                g.FillEllipse(dot, x, y, 10, 10);
                g.DrawEllipse(ring, x, y, 10, 10);
            }
            Theme.DrawText(g, time, Theme.F(10.5f, FontStyle.Bold), Theme.Ink, new Rectangle((int)x + 18, (int)y - 12, 52, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, label, Theme.F(9.5f), Theme.Muted, new Rectangle((int)x + 66, (int)y - 12, 78, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private string PrimaryLabel()
        {
            if (_state.Status == ReminderStatus.Paused || _state.Status == ReminderStatus.Quiet) return "恢复提醒";
            if (_state.Status == ReminderStatus.Away) return "正在休息";
            if (!_state.NextKind.HasValue) return "打开提醒设置";
            ReminderKind kind = _state.NextKind.Value;
            if (kind == ReminderKind.Eye) return "现在远眺";
            if (kind == ReminderKind.Move) return "现在活动";
            if (kind == ReminderKind.Water) return "喝杯水";
            if (kind == ReminderKind.WindDown) return "现在收尾";
            return "准备睡觉";
        }

        private bool ShowSecondary()
        {
            return _state.Status == ReminderStatus.Active && _state.NextKind.HasValue;
        }

        private void UpdateHitTest(Point location)
        {
            if (_state == null) return;
            int next = 0;
            if (_primaryRect.Contains(location) && _state.Status != ReminderStatus.Away) next = 1;
            else if (ShowSecondary() && _secondaryRect.Contains(location)) next = 2;
            else if (_sleepButtonRect.Contains(location) && _state.SleepPhase != SleepPhase.Quiet) next = 3;
            if (next != _hover)
            {
                _hover = next;
                Cursor = next == 0 ? Cursors.Default : Cursors.Hand;
                Invalidate();
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            UpdateHitTest(e.Location);
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hover != 0)
            {
                _hover = 0;
                Cursor = Cursors.Default;
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _state != null)
            {
                PointF p = new PointF(e.X, e.Y);
                if (_primaryRect.Contains(p) && _state.Status != ReminderStatus.Away)
                {
                    if (_state.Status == ReminderStatus.Paused || _state.Status == ReminderStatus.Quiet)
                    {
                        if (ResumeRequested != null) ResumeRequested();
                    }
                    else if (_state.NextKind.HasValue)
                    {
                        if (StartReminder != null) StartReminder(_state.NextKind.Value);
                    }
                    else
                    {
                        if (OpenSettingsRequested != null) OpenSettingsRequested();
                    }
                    return;
                }
                if (ShowSecondary() && _secondaryRect.Contains(p))
                {
                    if (PauseRequested != null) PauseRequested();
                    return;
                }
                if (_sleepButtonRect.Contains(p) && _state.SleepPhase != SleepPhase.Quiet)
                {
                    if (_state.SleepPhase == SleepPhase.Disabled)
                    {
                        if (OpenSettingsRequested != null) OpenSettingsRequested();
                    }
                    else
                    {
                        if (WindDownRequested != null) WindDownRequested();
                    }
                    return;
                }
            }
            base.OnMouseUp(e);
        }
    }
}
