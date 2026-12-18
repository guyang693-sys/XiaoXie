// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XiaoXie
{
    internal sealed class AlertManager
    {
        private readonly Queue<ReminderRequest> _queue = new Queue<ReminderRequest>();
        private readonly HealthEngine _engine;
        private readonly Func<bool> _soundEnabled;
        private readonly Action _stateChanged;
        private readonly Action<ReminderKind> _videoRequested;
        private ReminderForm _active;
        private bool _suppressQueue;
        private int _moveSuggestionIndex;
        private int _eyeSuggestionIndex;
        private int _waterSuggestionIndex;

        private static readonly string[] MoveSuggestions =
        {
            "站起来，慢慢转肩 10 次",
            "走到窗边，看向最远处",
            "双手向上伸，深呼吸 3 次",
            "靠墙站直，放松肩颈",
            "去倒一杯水，顺便走两步",
            "原地抬膝 20 次，动作放慢"
        };

        private static readonly string[] EyeSuggestions =
        {
            "看向 6 米外，慢慢眨眼",
            "让视线离开屏幕，望向窗外",
            "放松眉心，看向远处 20 秒"
        };

        private static readonly string[] WaterSuggestions =
        {
            "小口喝几口温水，别等口渴才喝",
            "起身接一杯水，顺便走两步",
            "补水时放松肩颈，慢一点吞咽",
            "喝几口水，再回来继续手头的事"
        };

        public AlertManager(HealthEngine engine, Func<bool> soundEnabled, Action stateChanged, Action<ReminderKind> videoRequested)
        {
            _engine = engine;
            _soundEnabled = soundEnabled;
            _stateChanged = stateChanged;
            _videoRequested = videoRequested;
        }

        public bool HasActive
        {
            get { return _active != null; }
        }

        public void Enqueue(ReminderRequest request)
        {
            if (request == null) return;
            _queue.Enqueue(request);
            ShowNext();
        }

        public void CloseAllSilently()
        {
            _suppressQueue = true;
            _queue.Clear();
            if (_active != null) _active.CloseSilently();
            _suppressQueue = false;
        }

        private void ShowNext()
        {
            if (_active != null || _queue.Count == 0) return;
            ReminderRequest request = _queue.Dequeue();
            string suggestion = "";
            if (request.Kind == ReminderKind.Move)
            {
                suggestion = MoveSuggestions[_moveSuggestionIndex % MoveSuggestions.Length];
                _moveSuggestionIndex++;
            }
            else if (request.Kind == ReminderKind.Eye)
            {
                suggestion = EyeSuggestions[_eyeSuggestionIndex % EyeSuggestions.Length];
                _eyeSuggestionIndex++;
            }
            else if (request.Kind == ReminderKind.Water)
            {
                suggestion = WaterSuggestions[_waterSuggestionIndex % WaterSuggestions.Length];
                _waterSuggestionIndex++;
            }
            if (request.IsPreAlert) suggestion = "";
            request.Suggestion = suggestion;

            ReminderForm form = new ReminderForm(request, suggestion);
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            form.Location = new Point(area.Right - form.Width - 24, area.Bottom - form.Height - 24);
            _active = form;
            form.FormClosed += ActiveFormClosed;
            if (!request.IsPreAlert && _soundEnabled != null && _soundEnabled())
            {
                try
                {
                    if (request.Kind == ReminderKind.WindDown || request.Kind == ReminderKind.Bedtime || request.Kind == ReminderKind.Overdue)
                        SystemSounds.Exclamation.Play();
                    else
                        SystemSounds.Asterisk.Play();
                }
                catch
                {
                }
            }
            form.ShowCardWithoutActivation();
        }

        private void ActiveFormClosed(object sender, FormClosedEventArgs e)
        {
            ReminderForm form = sender as ReminderForm;
            _active = null;
            if (form != null)
            {
                _engine.HandleOutcome(form.Request, form.Outcome, form.Request.SnoozeMinutes, DateTime.Now);
                if (_stateChanged != null) _stateChanged();
            }
            if (form != null && form.OpenVideoAfterClose && _videoRequested != null)
            {
                _videoRequested(form.Request.Kind);
            }
            if (!_suppressQueue) ShowNext();
        }
    }

    internal sealed class ReminderForm : Form
    {
        internal const double AutoDismissSeconds = 5.0;
        internal const double CardOpacity = 0.94;
        private const int SwShowNoActivate = 4;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpNoActivate = 0x0010;
        private const uint SwpShowWindow = 0x0040;
        private static readonly IntPtr HwndTopmost = new IntPtr(-1);
        private readonly ReminderRequest _request;
        private readonly string _suggestion;
        private readonly Color _accent;
        private readonly Color _soft;
        private readonly Color _card;
        private readonly Timer _countdownTimer;
        private readonly Timer _fadeTimer;
        private bool _counting;
        private DateTime _endsAt;
        private DateTime _finishAt;
        private int _remainingSeconds;
        private int _totalSeconds;
        private bool _finalized;
        private bool _silentClose;
        private bool _hoverPrimary;
        private bool _hoverSecondary;
        private bool _hoverVideo;
        private bool _hoverClose;
        private double _opacity;
        private bool _fadingOut;
        private bool _lifecycleStarted;
        private DateTime _lastActivityAt;
        private int _lastHintSeconds;
        public ReminderOutcome Outcome;

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

        public ReminderRequest Request
        {
            get { return _request; }
        }

        public bool OpenVideoAfterClose { get; private set; }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x00020000;
                // Keep reminder cards out of the foreground so typing is never interrupted.
                cp.ExStyle |= 0x08000000;
                return cp;
            }
        }

        public ReminderForm(ReminderRequest request, string suggestion)
        {
            _request = request;
            _suggestion = suggestion;
            Outcome = request.IsPreAlert ? ReminderOutcome.DismissedSilently : ReminderOutcome.Snoozed;

            if (request.Kind == ReminderKind.Eye)
            {
                _accent = Theme.Teal;
                _soft = Theme.TealSoft;
                _card = Color.FromArgb(252, 254, 252);
            }
            else if (request.Kind == ReminderKind.Move)
            {
                _accent = Theme.Orange;
                _soft = Theme.OrangeSoft;
                _card = Color.FromArgb(255, 253, 249);
            }
            else if (request.Kind == ReminderKind.Water)
            {
                _accent = Theme.Blue;
                _soft = Theme.BlueSoft;
                _card = Color.FromArgb(251, 253, 255);
            }
            else
            {
                _accent = Theme.Danger;
                _soft = Theme.OrangeSoft;
                _card = Color.FromArgb(255, 249, 244);
            }

            bool compact = request.Kind == ReminderKind.Water || request.IsPreAlert;
            bool sleep = request.Kind == ReminderKind.WindDown || request.Kind == ReminderKind.Bedtime || request.Kind == ReminderKind.Overdue;
            Width = request.IsPreAlert ? 480 : (compact ? 470 : (sleep ? 600 : 560));
            Height = compact ? 252 : 292;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            KeyPreview = true;
            DoubleBuffered = true;
            BackColor = _card;
            Text = request.Title;
            AutoScaleMode = AutoScaleMode.None;
            Opacity = 0.01;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _countdownTimer = new Timer();
            _countdownTimer.Interval = 200;
            _countdownTimer.Tick += CountdownTick;

            _fadeTimer = new Timer();
            _fadeTimer.Interval = 20;
            _fadeTimer.Tick += FadeTick;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            UpdateWindowRegion();
        }

        private void UpdateWindowRegion()
        {
            using (GraphicsPath path = Theme.RoundRect(new RectangleF(0, 0, Width, Height), 12f))
            {
                Region = new Region(path);
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            BeginLifecycle();
        }

        internal void ShowCardWithoutActivation()
        {
            IntPtr handle = Handle;
            UpdateWindowRegion();
            BeginLifecycle();
            ShowWindow(handle, SwShowNoActivate);
            SetWindowPos(handle, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate | SwpShowWindow);
        }

        private void BeginLifecycle()
        {
            if (_lifecycleStarted) return;
            _lifecycleStarted = true;
            _lastActivityAt = DateTime.Now;
            _lastHintSeconds = (int)AutoDismissSeconds;
            _fadeTimer.Start();
        }

        private void FadeTick(object sender, EventArgs e)
        {
            if (_counting || _finalized) return;
            if (_fadingOut)
            {
                _opacity -= 0.11;
                if (_opacity <= 0.01)
                {
                    Finish(DefaultDismissOutcome());
                    return;
                }
                Opacity = _opacity;
                return;
            }

            if (_opacity < CardOpacity)
            {
                _opacity = Math.Min(CardOpacity, _opacity + 0.085);
                Opacity = _opacity;
                return;
            }

            double idleSeconds = (DateTime.Now - _lastActivityAt).TotalSeconds;
            if (idleSeconds >= AutoDismissSeconds)
            {
                _fadingOut = true;
                return;
            }
            int seconds = Math.Max(1, (int)Math.Ceiling(AutoDismissSeconds - idleSeconds));
            if (seconds != _lastHintSeconds)
            {
                _lastHintSeconds = seconds;
                Invalidate();
            }
        }

        private ReminderOutcome DefaultDismissOutcome()
        {
            return _request.IsPreAlert ? ReminderOutcome.DismissedSilently : ReminderOutcome.Snoozed;
        }

        private void NoteUserActivity()
        {
            if (_finalized || _counting || _fadingOut) return;
            _lastActivityAt = DateTime.Now;
            if (_lastHintSeconds != (int)AutoDismissSeconds)
            {
                _lastHintSeconds = (int)AutoDismissSeconds;
                Invalidate();
            }
        }

        private void StartCountdown()
        {
            _fadeTimer.Stop();
            _opacity = CardOpacity;
            Opacity = CardOpacity;
            int right = Right;
            int bottom = Bottom;
            Height = 370;
            Location = new Point(right - Width, bottom - Height);
            UpdateWindowRegion();
            _counting = true;
            _totalSeconds = Math.Max(1, _request.DurationSeconds);
            _remainingSeconds = _totalSeconds;
            _endsAt = DateTime.Now.AddSeconds(_totalSeconds);
            _finishAt = DateTime.MinValue;
            _countdownTimer.Start();
            Invalidate();
        }

        private void CountdownTick(object sender, EventArgs e)
        {
            double left = (_endsAt - DateTime.Now).TotalMilliseconds;
            int seconds = Math.Max(0, (int)Math.Ceiling(left / 1000.0));
            if (seconds != _remainingSeconds)
            {
                _remainingSeconds = seconds;
                Invalidate();
            }
            if (seconds == 0)
            {
                DateTime now = DateTime.Now;
                if (_finishAt == DateTime.MinValue)
                {
                    _finishAt = now.AddMilliseconds(900);
                    Invalidate();
                }
                else if (now >= _finishAt)
                {
                    Finish(ReminderOutcome.Completed);
                }
            }
        }

        private void Finish(ReminderOutcome outcome)
        {
            if (_finalized) return;
            _finalized = true;
            Outcome = outcome;
            _countdownTimer.Stop();
            _fadeTimer.Stop();
            Close();
        }

        public void CloseSilently()
        {
            _silentClose = true;
            _finalized = true;
            Outcome = ReminderOutcome.DismissedSilently;
            _countdownTimer.Stop();
            _fadeTimer.Stop();
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_finalized && !_silentClose)
            {
                _finalized = true;
                Outcome = DefaultDismissOutcome();
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _countdownTimer.Dispose();
            _fadeTimer.Dispose();
            base.OnFormClosed(e);
        }

        private RectangleF PrimaryRect
        {
            get
            {
                int width = _counting ? 158 : Math.Max(124, Math.Min(260, TextRenderer.MeasureText(_request.PrimaryText, Theme.F(10.5f, FontStyle.Bold)).Width + 42));
                return new RectangleF(28, Height - 68, width, 44);
            }
        }

        private RectangleF SecondaryRect
        {
            get
            {
                RectangleF primary = ShowVideoButton ? VideoRect : PrimaryRect;
                int width = _request.Kind == ReminderKind.Water ? 128 : 126;
                return new RectangleF(primary.Right + 12, Height - 68, width, 44);
            }
        }

        private RectangleF VideoRect
        {
            get
            {
                RectangleF primary = PrimaryRect;
                return new RectangleF(primary.Right + 12, Height - 68, 112, 44);
            }
        }

        private bool ShowVideoButton
        {
            get { return !_counting && !_request.IsPreAlert && _request.Kind == ReminderKind.Move; }
        }

        private RectangleF CloseRect
        {
            get { return new RectangleF(Width - 52, 22, 30, 30); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            RectangleF card = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, _card, card, 12f);
            Theme.DrawRound(g, Theme.Blend(_accent, Color.White, 0.72), card, 12f, 1f);
            Theme.FillRound(g, _accent, new RectangleF(0, 22, 4, Height - 44), 2f);

            DrawClose(g);
            if (_counting) DrawCountdown(g);
            else DrawPrompt(g);
        }

        private void DrawPrompt(Graphics g)
        {
            Glyph glyph = _request.Kind == ReminderKind.Eye ? Glyph.Eye : _request.Kind == ReminderKind.Move ? Glyph.Move : _request.Kind == ReminderKind.Water ? Glyph.Water : Glyph.Moon;
            Theme.FillRound(g, _soft, new RectangleF(28, 24, 46, 46), 23f);
            Theme.DrawGlyph(g, glyph, new RectangleF(40, 36, 22, 22), _accent, 2.1f);
            Theme.DrawText(g, _request.Title, Theme.F(18f, FontStyle.Bold), Theme.Ink, new Rectangle(88, 23, Width - 148, 38), TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

            if (_request.Kind == ReminderKind.Overdue && _request.OverdueMinutes > 0)
            {
                string badge = "超过目标 " + _request.OverdueMinutes + " 分钟";
                int badgeWidth = TextRenderer.MeasureText(badge, Theme.F(9f, FontStyle.Bold)).Width + 22;
                RectangleF badgeRect = new RectangleF(88, 60, badgeWidth, 24);
                Theme.FillRound(g, _soft, badgeRect, 12f);
                Theme.Centered(g, badge, Theme.F(9f, FontStyle.Bold), _accent, Rectangle.Round(badgeRect));
            }
            else if (_request.Kind == ReminderKind.Bedtime || _request.Kind == ReminderKind.WindDown)
            {
                string badge = _request.Kind == ReminderKind.WindDown ? "睡前收尾" : "就寝时间";
                int badgeWidth = TextRenderer.MeasureText(badge, Theme.F(9f, FontStyle.Bold)).Width + 22;
                RectangleF badgeRect = new RectangleF(88, 60, badgeWidth, 24);
                Theme.FillRound(g, _soft, badgeRect, 12f);
                Theme.Centered(g, badge, Theme.F(9f, FontStyle.Bold), _accent, Rectangle.Round(badgeRect));
            }

            int messageTop = (_request.Kind == ReminderKind.WindDown || _request.Kind == ReminderKind.Bedtime || _request.Kind == ReminderKind.Overdue) ? 98 : 86;
            string message = _request.Message;
            if (!_request.IsPreAlert && !String.IsNullOrWhiteSpace(_request.Suggestion))
                message += " " + _request.Suggestion + "。";
            Theme.DrawText(g, message, Theme.F(11.5f), Theme.Ink, new Rectangle(28, messageTop, Width - 56, 76), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

            DrawButtons(g);
            DrawAutoDismissHint(g);
        }

        private void DrawCountdown(Graphics g)
        {
            float ringSize = 144f;
            RectangleF ring = new RectangleF(50, 122, ringSize, ringSize);
            Theme.FillRound(g, _soft, ring, ringSize / 2f);
            using (Pen basePen = new Pen(Theme.Blend(_accent, Color.White, 0.78), 9f))
            using (Pen progress = new Pen(_accent, 9f))
            {
                progress.StartCap = LineCap.Round;
                progress.EndCap = LineCap.Round;
                g.DrawEllipse(basePen, ring);
                double elapsed = _totalSeconds <= 0 ? 0 : 1.0 - (double)_remainingSeconds / _totalSeconds;
                if (elapsed > 0.001)
                {
                    progress.StartCap = LineCap.Flat;
                    g.DrawArc(progress, ring, -90f, (float)(360.0 * Math.Min(1.0, elapsed)));
                }
            }
            string time = _remainingSeconds >= 60
                ? (_remainingSeconds / 60).ToString("00") + ":" + (_remainingSeconds % 60).ToString("00")
                : "00:" + _remainingSeconds.ToString("00");
            Theme.Centered(g, time, Theme.F(21f, FontStyle.Bold), _accent, new Rectangle(50, 122, 144, 144));

            int rightX = 228;
            Theme.DrawText(g, _remainingSeconds == 0 ? "时间到，做得很好" : "正在休息", Theme.F(10f, FontStyle.Bold), _accent, new Rectangle(rightX, 114, Width - rightX - 28, 24), TextFormatFlags.SingleLine);
            string suggestion = !String.IsNullOrWhiteSpace(_suggestion) ? _suggestion : "让身体慢下来";
            Theme.DrawText(g, suggestion, Theme.F(17f, FontStyle.Bold), Theme.Ink, new Rectangle(rightX, 146, Width - rightX - 28, 78), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);
            string support = !String.IsNullOrWhiteSpace(_request.CountdownSupport)
                ? _request.CountdownSupport
                : (_request.Kind == ReminderKind.Eye
                    ? "把视线放远，慢慢眨眼；计时结束会自动记录。"
                    : "离开屏幕，慢慢活动，不必追求幅度；计时结束会自动记录。");
            Theme.DrawText(g, support, Theme.F(10.5f), Theme.Muted, new Rectangle(rightX, 232, Width - rightX - 28, 52), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

            RectangleF primary = PrimaryRect;
            Color primaryFill = _hoverPrimary ? Theme.Blend(_accent, Color.Black, 0.09) : _accent;
            Theme.FillRound(g, primaryFill, primary, 8f);
            Theme.Centered(g, _remainingSeconds == 0 ? "完成" : "我已完成", Theme.F(10.5f, FontStyle.Bold), Color.White, Rectangle.Round(primary));
            Theme.DrawText(g, "关闭会按“稍后再提醒”处理", Theme.F(9.5f), Theme.Muted, new Rectangle(204, Height - 57, Width - 232, 24), TextFormatFlags.Right | TextFormatFlags.SingleLine);
        }

        private void DrawButtons(Graphics g)
        {
            RectangleF primary = PrimaryRect;
            Color fill = _hoverPrimary ? Theme.Blend(_accent, Color.Black, 0.09) : _accent;
            Theme.FillRound(g, fill, primary, 8f);
            Theme.Centered(g, _request.PrimaryText, Theme.F(10.5f, FontStyle.Bold), Color.White, Rectangle.Round(primary));

            if (ShowVideoButton)
            {
                RectangleF video = VideoRect;
                Color videoFill = _hoverVideo ? Theme.Blend(_soft, _accent, 0.12) : _soft;
                Theme.FillRound(g, videoFill, video, 8f);
                Theme.DrawRound(g, Theme.Blend(_accent, Color.White, 0.52), video, 8f, 1f);
                using (SolidBrush triangle = new SolidBrush(_accent))
                {
                    float px = video.X + 17;
                    float py = video.Y + 15;
                    g.FillPolygon(triangle, new PointF[]
                    {
                        new PointF(px, py),
                        new PointF(px + 12, py + 7),
                        new PointF(px, py + 14)
                    });
                }
                Theme.Centered(g, "跟做视频", Theme.F(10.5f, FontStyle.Bold), _accent, new Rectangle((int)video.X + 20, (int)video.Y, (int)video.Width - 24, (int)video.Height));
            }

            if (_request.IsPreAlert) return;
            RectangleF secondary = SecondaryRect;
            Color fill2 = _hoverSecondary ? Theme.Blend(_soft, _accent, 0.10) : Color.White;
            Theme.FillRound(g, fill2, secondary, 8f);
            Theme.DrawRound(g, Theme.Blend(_accent, Color.White, 0.55), secondary, 8f, 1f);
            Theme.Centered(g, _request.SecondaryText, Theme.F(10.5f, FontStyle.Bold), _accent, Rectangle.Round(secondary));
        }

        private void DrawAutoDismissHint(Graphics g)
        {
            int seconds = Math.Max(1, _lastHintSeconds);
            Theme.DrawText(g, seconds + " 秒后自动收起", Theme.F(9f), Theme.Muted,
                new Rectangle(Width - 136, Height - 57, 122, 24),
                TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private void DrawClose(Graphics g)
        {
            RectangleF r = CloseRect;
            if (_hoverClose) Theme.FillRound(g, Color.FromArgb(242, 236, 231), r, 15f);
            using (Pen pen = new Pen(Theme.Muted, 1.7f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = r.X + r.Width / 2f;
                float cy = r.Y + r.Height / 2f;
                g.DrawLine(pen, cx - 5f, cy - 5f, cx + 5f, cy + 5f);
                g.DrawLine(pen, cx + 5f, cy - 5f, cx - 5f, cy + 5f);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            PointF p = new PointF(e.X, e.Y);
            bool hp = PrimaryRect.Contains(p);
            bool hs = !_counting && SecondaryRect.Contains(p);
            bool hv = ShowVideoButton && VideoRect.Contains(p);
            bool hc = CloseRect.Contains(p);
            if (hp != _hoverPrimary || hs != _hoverSecondary || hv != _hoverVideo || hc != _hoverClose)
            {
                _hoverPrimary = hp;
                _hoverSecondary = hs;
                _hoverVideo = hv;
                _hoverClose = hc;
                Cursor = (hp || hs || hv || hc) ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverPrimary = false;
            _hoverSecondary = false;
            _hoverVideo = false;
            _hoverClose = false;
            Cursor = Cursors.Default;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            NoteUserActivity();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            NoteUserActivity();
            if (e.Button == MouseButtons.Left)
            {
                PointF p = new PointF(e.X, e.Y);
                if (CloseRect.Contains(p))
                {
                    Finish(DefaultDismissOutcome());
                    return;
                }
                if (PrimaryRect.Contains(p))
                {
                    if (_request.IsPreAlert)
                    {
                        Finish(ReminderOutcome.DismissedSilently);
                        return;
                    }
                    if (_counting || _request.Kind == ReminderKind.Water || _request.Kind == ReminderKind.WindDown ||
                        _request.Kind == ReminderKind.Bedtime || _request.Kind == ReminderKind.Overdue)
                    {
                        Finish(ReminderOutcome.Completed);
                    }
                    else
                    {
                        StartCountdown();
                    }
                    return;
                }
                if (!_counting && !_request.IsPreAlert && SecondaryRect.Contains(p))
                {
                    Finish(ReminderOutcome.Snoozed);
                    return;
                }
                if (ShowVideoButton && VideoRect.Contains(p))
                {
                    OpenVideoAfterClose = true;
                    Finish(ReminderOutcome.Completed);
                    return;
                }
            }
            base.OnMouseUp(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            NoteUserActivity();
            if (keyData == Keys.Escape)
            {
                Finish(DefaultDismissOutcome());
                return true;
            }
            if (keyData == Keys.Enter && !_counting)
            {
                if (_request.IsPreAlert)
                {
                    Finish(ReminderOutcome.DismissedSilently);
                    return true;
                }
                if (_request.Kind == ReminderKind.Eye || _request.Kind == ReminderKind.Move) StartCountdown();
                else Finish(ReminderOutcome.Completed);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
