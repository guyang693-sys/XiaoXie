// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XiaoXie
{
    internal sealed class SliderControl : Control
    {
        private int _minimum;
        private int _maximum;
        private int _value;
        private int _step;
        private bool _dragging;
        private bool _hover;

        public event EventHandler ValueChanged;
        public event EventHandler ValueCommitted;

        public Color AccentColor { get; set; }
        public Color TrackColor { get; set; }
        public int Minimum { get { return _minimum; } }
        public int Maximum { get { return _maximum; } }
        public int Step { get { return _step; } }

        public int Value
        {
            get { return _value; }
            set
            {
                int next = MathUtil.Clamp(value, _minimum, _maximum);
                if (next != _value)
                {
                    _value = next;
                    Invalidate();
                }
            }
        }

        public SliderControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            _minimum = 0;
            _maximum = 100;
            _value = 50;
            _step = 1;
            AccentColor = Theme.Teal;
            TrackColor = Color.FromArgb(226, 234, 230);
            BackColor = Theme.Surface;
            Height = 42;
            TabStop = true;
            Cursor = Cursors.Hand;
        }

        public void Configure(int minimum, int maximum, int value, int step)
        {
            if (maximum <= minimum) maximum = minimum + 1;
            _minimum = minimum;
            _maximum = maximum;
            _step = Math.Max(1, step);
            _value = MathUtil.Clamp(value, _minimum, _maximum);
            Invalidate();
        }

        private RectangleF TrackRect
        {
            get
            {
                float pad = 14f;
                return new RectangleF(pad, Height / 2f - 4f, Math.Max(1f, Width - pad * 2f), 8f);
            }
        }

        private float ThumbX
        {
            get
            {
                double ratio = _maximum == _minimum ? 0 : (double)(_value - _minimum) / (_maximum - _minimum);
                return TrackRect.X + (float)(TrackRect.Width * Math.Max(0, Math.Min(1, ratio)));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            RectangleF track = TrackRect;
            Color trackColor = Enabled ? TrackColor : Color.FromArgb(237, 242, 239);
            Theme.FillRound(g, trackColor, track, 4f);

            float ratio = _maximum == _minimum ? 0 : (float)(_value - _minimum) / (_maximum - _minimum);
            ratio = Math.Max(0, Math.Min(1, ratio));
            float activeWidth = Math.Max(0, track.Width * ratio);
            if (activeWidth > 0.5f)
            {
                RectangleF active = new RectangleF(track.X, track.Y, Math.Max(4f, activeWidth), track.Height);
                Color activeColor = Enabled ? AccentColor : Color.FromArgb(190, 202, 197);
                Theme.FillRound(g, activeColor, active, 4f);
            }

            float cx = ThumbX;
            float cy = Height / 2f;
            float radius = _hover || _dragging ? 11f : 10f;
            if (Focused && ShowFocusCues)
            {
                using (SolidBrush focus = new SolidBrush(Theme.Blend(AccentColor, Color.White, 0.76)))
                {
                    g.FillEllipse(focus, cx - 15f, cy - 15f, 30f, 30f);
                }
            }
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(32, 24, 42, 37)))
            {
                g.FillEllipse(shadow, cx - radius, cy - radius + 1.5f, radius * 2f, radius * 2f);
            }
            using (SolidBrush knob = new SolidBrush(Enabled ? Color.White : Color.FromArgb(244, 247, 245)))
            using (Pen border = new Pen(Enabled ? AccentColor : Color.FromArgb(176, 191, 185), 2.2f))
            {
                g.FillEllipse(knob, cx - radius, cy - radius, radius * 2f, radius * 2f);
                g.DrawEllipse(border, cx - radius, cy - radius, radius * 2f, radius * 2f);
            }
        }

        private void SetFromMouse(int mouseX)
        {
            RectangleF track = TrackRect;
            double ratio = (mouseX - track.X) / Math.Max(1f, track.Width);
            ratio = Math.Max(0, Math.Min(1, ratio));
            int raw = _minimum + (int)Math.Round(ratio * (_maximum - _minimum));
            if (_step > 1)
            {
                raw = _minimum + (int)Math.Round((raw - _minimum) / (double)_step) * _step;
            }
            SetFromUser(MathUtil.Clamp(raw, _minimum, _maximum));
        }

        private void SetFromUser(int next)
        {
            next = MathUtil.Clamp(next, _minimum, _maximum);
            if (next == _value) return;
            _value = next;
            Invalidate();
            if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        private void Commit()
        {
            if (ValueCommitted != null) ValueCommitted(this, EventArgs.Empty);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            if (!_dragging) Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Focus();
                _dragging = true;
                Capture = true;
                SetFromMouse(e.X);
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging && Enabled) SetFromMouse(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging && e.Button == MouseButtons.Left)
            {
                _dragging = false;
                Capture = false;
                SetFromMouse(e.X);
                Invalidate();
                Commit();
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (Enabled)
            {
                SetFromUser(_value + (e.Delta > 0 ? _step * 5 : -_step * 5));
                Commit();
            }
            base.OnMouseWheel(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down ||
                keyData == Keys.Home || keyData == Keys.End || keyData == Keys.PageUp || keyData == Keys.PageDown)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!Enabled)
            {
                base.OnKeyDown(e);
                return;
            }
            int next = _value;
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) next -= (e.Modifiers & Keys.Shift) == Keys.Shift ? _step * 5 : _step;
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) next += (e.Modifiers & Keys.Shift) == Keys.Shift ? _step * 5 : _step;
            else if (e.KeyCode == Keys.PageDown) next -= _step * 10;
            else if (e.KeyCode == Keys.PageUp) next += _step * 10;
            else if (e.KeyCode == Keys.Home) next = _minimum;
            else if (e.KeyCode == Keys.End) next = _maximum;
            if (next != _value)
            {
                SetFromUser(next);
                Commit();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }
}
