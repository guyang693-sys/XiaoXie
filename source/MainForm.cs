// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace XiaoXie
{
    internal static class IdleReader
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        public static TimeSpan GetIdleTime()
        {
            try
            {
                LASTINPUTINFO info = new LASTINPUTINFO();
                info.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
                if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
                uint tick = unchecked((uint)Environment.TickCount);
                uint idle = unchecked(tick - info.dwTime);
                return TimeSpan.FromMilliseconds(idle);
            }
            catch
            {
                return TimeSpan.Zero;
            }
        }
    }

    internal sealed class MainForm : Form
    {
        private const int HeaderHeight = 88;
        private readonly HealthEngine _engine;
        private readonly AlertManager _alerts;
        private readonly ScreenController _screenController;
        private readonly DashboardView _dashboard;
        private readonly VideosView _videosView;
        private readonly ScreenView _screenView;
        private readonly SettingsView _settingsView;
        private readonly Panel _contentPanel;
        private readonly System.Windows.Forms.Timer _uiTimer;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly ContextMenuStrip _statusMenu;
        private readonly ToolStripMenuItem _trayResume;
        private readonly ToolStripMenuItem _trayStartup;
        private readonly ToolStripMenuItem _trayNight;
        private readonly Icon _appIcon;
        private DashboardState _lastDashboard;
        private DateTime _lastSaveAt;
        private EventWaitHandle _showEvent;
        private EventWaitHandle _exitEvent;
        private Thread _listener;
        private bool _listenerStarted;
        private bool _allowExit;
        private bool _trayHintShown;
        private int _page;
        private int _hover;
        private Rectangle _dashTabRect;
        private Rectangle _settingsTabRect;
        private Rectangle _videoTabRect;
        private Rectangle _screenTabRect;
        private Rectangle _statusRect;

        public MainForm()
        {
            AppSettings settings = AppSettings.CreateDefault();
            RuntimeState state = RuntimeState.CreateEmpty();
            StateStore.Load(settings, state);
            _engine = new HealthEngine(settings, state, DateTime.Now);
            _screenController = new ScreenController();
            _alerts = new AlertManager(_engine, delegate { return _engine.Settings.SoundEnabled; }, StateChangedByAlert, OpenVideosFromAlert);

            Text = "小歇 · 健康提醒";
            ClientSize = new Size(1040, 870);
            MinimumSize = new Size(1016, 909);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            ForeColor = Theme.Ink;
            Font = Theme.F(10f);
            DoubleBuffered = true;
            KeyPreview = true;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = true;
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                _appIcon = extracted != null ? (Icon)extracted.Clone() : (Icon)SystemIcons.Application.Clone();
                if (extracted != null) extracted.Dispose();
            }
            catch
            {
                _appIcon = (Icon)SystemIcons.Application.Clone();
            }
            Icon = _appIcon;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            _contentPanel = new Panel();
            _contentPanel.BackColor = Theme.Background;
            _contentPanel.Location = new Point(0, HeaderHeight);
            _contentPanel.Size = new Size(ClientSize.Width, ClientSize.Height - HeaderHeight);
            _contentPanel.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(_contentPanel);

            _dashboard = new DashboardView();
            _videosView = new VideosView();
            _videosView.Visible = false;
            _screenView = new ScreenView(_screenController);
            _screenView.Visible = false;
            _settingsView = new SettingsView();
            _settingsView.Visible = false;
            _contentPanel.Controls.Add(_videosView);
            _contentPanel.Controls.Add(_screenView);
            _contentPanel.Controls.Add(_settingsView);
            _contentPanel.Controls.Add(_dashboard);
            _settingsView.LoadSettings(_engine.Settings);

            _dashboard.StartReminder += TriggerManual;
            _dashboard.PauseRequested += delegate { PauseFor(30); };
            _dashboard.ResumeRequested += ResumeAll;
            _dashboard.OpenSettingsRequested += delegate { ShowPage(1); };
            _dashboard.WindDownRequested += delegate { TriggerManual(ReminderKind.WindDown); };
            _settingsView.SaveRequested += SaveSettings;

            _statusMenu = BuildStatusMenu();
            _trayMenu = new ContextMenuStrip();
            _trayMenu.Font = Theme.F(9.5f);
            _trayMenu.ShowImageMargin = false;
            ToolStripMenuItem openItem = new ToolStripMenuItem("打开小歇");
            openItem.Font = Theme.F(9.5f, FontStyle.Bold);
            openItem.Click += delegate { ShowMain(); };
            ToolStripMenuItem eyeItem = new ToolStripMenuItem("现在远眺 20 秒");
            eyeItem.Click += delegate { TriggerManual(ReminderKind.Eye); };
            ToolStripMenuItem moveItem = new ToolStripMenuItem("现在起身活动");
            moveItem.Click += delegate { TriggerManual(ReminderKind.Move); };
            ToolStripMenuItem waterItem = new ToolStripMenuItem("喝口水");
            waterItem.Click += delegate { TriggerManual(ReminderKind.Water); };
            ToolStripMenuItem videoItem = new ToolStripMenuItem("跟做视频");
            videoItem.Click += delegate { ShowMain(); ShowPage(2); };
            ToolStripMenuItem screenItem = new ToolStripMenuItem("屏幕调节");
            screenItem.Click += delegate { ShowMain(); ShowPage(3); };
            _trayNight = new ToolStripMenuItem("夜间模式");
            _trayNight.Click += delegate { _screenView.SetNightModeFromTray(!_screenView.NightEnabled); };
            ToolStripMenuItem pause30 = new ToolStripMenuItem("暂停 30 分钟");
            pause30.Click += delegate { PauseFor(30); };
            ToolStripMenuItem pause60 = new ToolStripMenuItem("暂停 1 小时");
            pause60.Click += delegate { PauseFor(60); };
            ToolStripMenuItem pauseWake = new ToolStripMenuItem("暂停到明早起床");
            pauseWake.Click += delegate { PauseUntilWake(); };
            _trayResume = new ToolStripMenuItem("恢复提醒");
            _trayResume.Click += delegate { ResumeAll(); };
            _trayStartup = new ToolStripMenuItem("开机自动启动");
            _trayStartup.Click += delegate { ToggleStartupFromTray(); };
            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出小歇");
            exitItem.Click += delegate { ExitAll(); };
            _trayMenu.Items.Add(openItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(eyeItem);
            _trayMenu.Items.Add(moveItem);
            _trayMenu.Items.Add(waterItem);
            _trayMenu.Items.Add(videoItem);
            _trayMenu.Items.Add(screenItem);
            _trayMenu.Items.Add(_trayNight);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(pause30);
            _trayMenu.Items.Add(pause60);
            _trayMenu.Items.Add(pauseWake);
            _trayMenu.Items.Add(_trayResume);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(_trayStartup);
            _trayMenu.Items.Add(exitItem);
            _trayMenu.Opening += TrayMenuOpening;

            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = _appIcon;
            _trayIcon.Text = "小歇 · 健康提醒";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.Visible = true;
            _trayIcon.DoubleClick += delegate { ShowMain(); };

            StartupManager.SetEnabled(_engine.Settings.StartWithWindows);
            _lastSaveAt = DateTime.Now;
            UpdateUi(true);

            _uiTimer = new System.Windows.Forms.Timer();
            _uiTimer.Interval = 1000;
            _uiTimer.Tick += TimerTick;
            _uiTimer.Start();
        }

        public void AttachShowEvents(EventWaitHandle showEvent, EventWaitHandle exitEvent)
        {
            _showEvent = showEvent;
            _exitEvent = exitEvent;
            IntPtr forcedHandle = Handle;
            StartListener();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            StartListener();
        }

        private void StartListener()
        {
            if (_listenerStarted || _showEvent == null || _exitEvent == null) return;
            _listenerStarted = true;
            _listener = new Thread(delegate()
            {
                try
                {
                    WaitHandle[] handles = new WaitHandle[] { _showEvent, _exitEvent };
                    while (true)
                    {
                        int index = WaitHandle.WaitAny(handles);
                        if (index == 1) break;
                        if (!IsDisposed && IsHandleCreated)
                        {
                            try
                            {
                                BeginInvoke(new Action(ShowMain));
                            }
                            catch
                            {
                            }
                        }
                    }
                }
                catch
                {
                }
            });
            _listener.IsBackground = true;
            _listener.Name = "XiaoXieMessageListener";
            _listener.Start();
        }

        public void ShowMain()
        {
            if (IsDisposed) return;
            if (!Visible) Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            ShowInTaskbar = true;
            BringToFront();
            Activate();
        }

        private ContextMenuStrip BuildStatusMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Font = Theme.F(9.5f);
            menu.ShowImageMargin = false;
            ToolStripMenuItem pause30 = new ToolStripMenuItem("暂停 30 分钟");
            pause30.Click += delegate { PauseFor(30); };
            ToolStripMenuItem pause60 = new ToolStripMenuItem("暂停 1 小时");
            pause60.Click += delegate { PauseFor(60); };
            ToolStripMenuItem pauseWake = new ToolStripMenuItem("暂停到明早起床");
            pauseWake.Click += delegate { PauseUntilWake(); };
            ToolStripMenuItem resume = new ToolStripMenuItem("恢复提醒");
            resume.Click += delegate { ResumeAll(); };
            menu.Items.Add(pause30);
            menu.Items.Add(pause60);
            menu.Items.Add(pauseWake);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(resume);
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                DateTime now = DateTime.Now;
                bool canResume = now < _engine.State.PausedUntil || now < _engine.State.QuietUntil;
                menu.Items[4].Enabled = canResume;
                menu.Items[4].Text = now < _engine.State.PausedUntil ? "恢复提醒" : "取消今晚静音";
            };
            return menu;
        }

        private void TimerTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            _screenController.OnTimer();
            bool yieldWork = _engine.Settings.AutoYieldEnabled && NotificationStateProbe.ShouldYield();
            List<ReminderRequest> due = _engine.Tick(now, IdleReader.GetIdleTime(), yieldWork);
            if (due.Count > 0)
            {
                foreach (ReminderRequest request in due) _alerts.Enqueue(request);
                SaveStateNow();
            }
            UpdateUi(false);
            if ((now - _lastSaveAt).TotalSeconds >= 30)
            {
                SaveStateNow();
            }
        }

        private void StateChangedByAlert()
        {
            SaveStateNow();
            UpdateUi(false);
        }

        private void UpdateUi(bool force)
        {
            DateTime now = DateTime.Now;
            _lastDashboard = _engine.GetDashboard(now);
            _dashboard.SetState(_lastDashboard);
            Invalidate(new Rectangle(0, 0, ClientSize.Width, HeaderHeight));
            if (force) _contentPanel.Invalidate(true);
        }

        private void SaveStateNow()
        {
            StateStore.Save(_engine.Settings, _engine.State);
            _lastSaveAt = DateTime.Now;
        }

        private void SaveSettings(AppSettings candidate)
        {
            DateTime now = DateTime.Now;
            _alerts.CloseAllSilently();
            _engine.ApplySettings(candidate, now);
            StartupManager.SetEnabled(_engine.Settings.StartWithWindows);
            _settingsView.LoadSettings(_engine.Settings);
            SaveStateNow();
            UpdateUi(true);
        }

        private void SavePendingSettings()
        {
            if (_settingsView != null && _settingsView.IsDirty)
            {
                SaveSettings(_settingsView.Collect());
            }
        }

        private void ShowPage(int page)
        {
            if (page == _page) return;
            if (_page == 1 && _settingsView.IsDirty) SaveSettings(_settingsView.Collect());
            _page = page;
            _dashboard.Visible = page == 0;
            _settingsView.Visible = page == 1;
            _videosView.Visible = page == 2;
            _screenView.Visible = page == 3;
            if (page == 0) UpdateUi(true);
            if (page == 2) _videosView.RefreshLocalVideos();
            if (page == 3) _screenView.Invalidate(true);
            Invalidate(new Rectangle(0, 0, ClientSize.Width, HeaderHeight));
        }

        private void OpenVideosFromAlert(ReminderKind kind)
        {
            ShowMain();
            ShowPage(2);
        }

        private void TriggerManual(ReminderKind kind)
        {
            ReminderRequest request = _engine.TriggerManual(kind, DateTime.Now);
            _alerts.Enqueue(request);
            SaveStateNow();
            UpdateUi(false);
        }

        private void PauseFor(int minutes)
        {
            _alerts.CloseAllSilently();
            _engine.PauseFor(DateTime.Now, minutes);
            SaveStateNow();
            UpdateUi(true);
        }

        private void PauseUntilWake()
        {
            _alerts.CloseAllSilently();
            _engine.PauseUntilWake(DateTime.Now);
            SaveStateNow();
            UpdateUi(true);
        }

        private void ResumeAll()
        {
            _alerts.CloseAllSilently();
            _engine.Resume(DateTime.Now);
            SaveStateNow();
            UpdateUi(true);
        }

        private void ToggleStartupFromTray()
        {
            AppSettings next = _engine.Settings.Clone();
            next.StartWithWindows = !next.StartWithWindows;
            SaveSettings(next);
        }

        private void TrayMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            DateTime now = DateTime.Now;
            bool canResume = now < _engine.State.PausedUntil || now < _engine.State.QuietUntil;
            _trayResume.Enabled = canResume;
            _trayResume.Text = now < _engine.State.PausedUntil ? "恢复提醒" : "取消今晚静音";
            _trayStartup.Checked = _engine.Settings.StartWithWindows;
            _trayNight.Checked = _screenView.NightEnabled;
            _trayIcon.Text = _lastDashboard != null && _lastDashboard.Status == ReminderStatus.Paused
                ? "小歇 · 已暂停"
                : "小歇 · 健康提醒";
        }

        private void ExitAll()
        {
            if (_allowExit) return;
            SavePendingSettings();
            SaveStateNow();
            _allowExit = true;
            if (_exitEvent != null) _exitEvent.Set();
            _uiTimer.Stop();
            _alerts.CloseAllSilently();
            _trayIcon.Visible = false;
            Close();
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                SavePendingSettings();
                SaveStateNow();
                Hide();
                if (!_trayHintShown)
                {
                    _trayHintShown = true;
                    try
                    {
                        _trayIcon.ShowBalloonTip(2200, "小歇仍在后台", "提醒会继续运行，双击托盘图标可重新打开。", ToolTipIcon.Info);
                    }
                    catch
                    {
                    }
                }
                return;
            }
            SavePendingSettings();
            SaveStateNow();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            _uiTimer.Stop();
            _uiTimer.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayMenu.Dispose();
            _statusMenu.Dispose();
            _screenController.Dispose();
            if (_exitEvent != null) _exitEvent.Set();
            base.OnFormClosed(e);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (_contentPanel != null)
            {
                _contentPanel.Location = new Point(0, HeaderHeight);
                _contentPanel.Size = new Size(ClientSize.Width, Math.Max(0, ClientSize.Height - HeaderHeight));
            }
            Invalidate(new Rectangle(0, 0, ClientSize.Width, HeaderHeight));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.D1))
            {
                ShowPage(0);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D2) || keyData == (Keys.Control | Keys.Oemcomma))
            {
                ShowPage(1);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D3))
            {
                ShowPage(2);
                return true;
            }
            if (keyData == (Keys.Control | Keys.D4))
            {
                ShowPage(3);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Background);

            DrawBrand(g);
            _dashTabRect = new Rectangle(304, 23, 106, 40);
            _settingsTabRect = new Rectangle(416, 23, 106, 40);
            _videoTabRect = new Rectangle(528, 23, 106, 40);
            _screenTabRect = new Rectangle(640, 23, 106, 40);
            DrawTab(g, _dashTabRect, "今日节奏", _page == 0, _hover == 1);
            DrawTab(g, _settingsTabRect, "提醒设置", _page == 1, _hover == 2);
            DrawTab(g, _videoTabRect, "跟做视频", _page == 2, _hover == 3);
            DrawTab(g, _screenTabRect, "屏幕调节", _page == 3, _hover == 4);
            DrawStatusButton(g);
            using (Pen line = new Pen(Theme.Line, 1f))
            {
                g.DrawLine(line, 32, HeaderHeight - 1, ClientSize.Width - 32, HeaderHeight - 1);
            }
        }

        private void DrawBrand(Graphics g)
        {
            RectangleF mark = new RectangleF(32, 21, 42, 42);
            Theme.FillRound(g, Theme.Teal, mark, 11f);
            Theme.FillRound(g, Theme.Cream, new RectangleF(44, 33, 7, 20), 3.5f);
            Theme.FillRound(g, Theme.Cream, new RectangleF(56, 33, 7, 20), 3.5f);
            using (SolidBrush sun = new SolidBrush(Theme.Apricot))
            {
                g.FillEllipse(sun, 61, 26, 8, 8);
            }
            Theme.DrawText(g, "小歇", Theme.F(19f, FontStyle.Bold), Theme.Ink, new Rectangle(88, 14, 150, 38), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "把休息放回节奏里", Theme.F(9.5f), Theme.Muted, new Rectangle(89, 46, 180, 22), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private void DrawTab(Graphics g, Rectangle rect, string text, bool selected, bool hover)
        {
            RectangleF r = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1, rect.Height - 1);
            if (selected)
            {
                Theme.FillRound(g, Theme.Teal, r, 20f);
            }
            else if (hover)
            {
                Theme.FillRound(g, Theme.TealSoft, r, 20f);
            }
            Theme.Centered(g, text, Theme.F(10.5f, FontStyle.Bold), selected ? Color.White : Theme.Muted, rect);
        }

        private void DrawStatusButton(Graphics g)
        {
            ReminderStatus status = _lastDashboard == null ? ReminderStatus.Active : _lastDashboard.Status;
            Color soft = Theme.TealSoft;
            Color accent = Theme.Teal;
            string label = "提醒中";
            if (status == ReminderStatus.Paused)
            {
                soft = Theme.OrangeSoft;
                accent = Theme.Orange;
                DateTime until = _engine.State.PausedUntil;
                DateTime now = DateTime.Now;
                if (until.Date == now.Date) label = "已暂停 · " + until.ToString("HH:mm", CultureInfo.InvariantCulture);
                else if (until.Date == now.Date.AddDays(1) && now.Hour >= 12) label = "已暂停至明早 " + until.ToString("HH:mm", CultureInfo.InvariantCulture);
                else label = "已暂停至 " + until.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            }
            else if (status == ReminderStatus.Quiet)
            {
                soft = Theme.OrangeSoft;
                accent = Theme.Danger;
                label = "今晚已静音";
            }
            else if (status == ReminderStatus.Away)
            {
                soft = Theme.BlueSoft;
                accent = Theme.Blue;
                label = "正在休息";
            }

            _statusRect = new Rectangle(ClientSize.Width - 32 - 190, 23, 190, 40);
            RectangleF r = new RectangleF(_statusRect.X + 0.5f, _statusRect.Y + 0.5f, _statusRect.Width - 1, _statusRect.Height - 1);
            Theme.FillRound(g, _hover == 5 ? Theme.Blend(soft, accent, 0.08) : soft, r, 20f);
            Theme.DrawRound(g, Theme.Blend(accent, Color.White, 0.72), r, 20f, 1f);
            using (SolidBrush dot = new SolidBrush(accent))
            {
                g.FillEllipse(dot, _statusRect.X + 16, _statusRect.Y + 16, 8, 8);
            }
            Theme.DrawText(g, label, Theme.F(10f, FontStyle.Bold), accent, new Rectangle(_statusRect.X + 31, _statusRect.Y, _statusRect.Width - 43, _statusRect.Height), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int next = 0;
            if (_dashTabRect.Contains(e.Location)) next = 1;
            else if (_settingsTabRect.Contains(e.Location)) next = 2;
            else if (_videoTabRect.Contains(e.Location)) next = 3;
            else if (_screenTabRect.Contains(e.Location)) next = 4;
            else if (_statusRect.Contains(e.Location)) next = 5;
            if (next != _hover)
            {
                _hover = next;
                Cursor = next == 0 ? Cursors.Default : Cursors.Hand;
                Invalidate(new Rectangle(0, 0, ClientSize.Width, HeaderHeight));
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            if (_hover != 0)
            {
                _hover = 0;
                Cursor = Cursors.Default;
                Invalidate(new Rectangle(0, 0, ClientSize.Width, HeaderHeight));
            }
            base.OnMouseLeave(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_dashTabRect.Contains(e.Location))
                {
                    ShowPage(0);
                    return;
                }
                if (_settingsTabRect.Contains(e.Location))
                {
                    ShowPage(1);
                    return;
                }
                if (_videoTabRect.Contains(e.Location))
                {
                    ShowPage(2);
                    return;
                }
                if (_screenTabRect.Contains(e.Location))
                {
                    ShowPage(3);
                    return;
                }
                if (_statusRect.Contains(e.Location))
                {
                    _statusMenu.Show(PointToScreen(new Point(_statusRect.Right - _statusMenu.Width, _statusRect.Bottom + 4)));
                    return;
                }
            }
            base.OnMouseUp(e);
        }
    }

    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly MainForm _form;

        public TrayApplicationContext(MainForm form)
        {
            _form = form;
        }
    }
}
