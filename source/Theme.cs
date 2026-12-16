// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace XiaoXie
{
    internal enum Glyph
    {
        Eye,
        Move,
        Water,
        Moon
    }

    internal static class Theme
    {
        public static readonly Color Background = Color.FromArgb(244, 246, 241);
        public static readonly Color Surface = Color.FromArgb(255, 255, 255);
        public static readonly Color SurfaceSoft = Color.FromArgb(248, 250, 247);
        public static readonly Color Ink = Color.FromArgb(31, 43, 42);
        public static readonly Color Muted = Color.FromArgb(103, 119, 115);
        public static readonly Color Line = Color.FromArgb(221, 229, 223);
        public static readonly Color Teal = Color.FromArgb(22, 94, 82);
        public static readonly Color TealHover = Color.FromArgb(17, 78, 68);
        public static readonly Color TealSoft = Color.FromArgb(228, 241, 235);
        public static readonly Color Orange = Color.FromArgb(224, 117, 65);
        public static readonly Color OrangeHover = Color.FromArgb(198, 97, 49);
        public static readonly Color OrangeSoft = Color.FromArgb(255, 240, 229);
        public static readonly Color Blue = Color.FromArgb(55, 122, 158);
        public static readonly Color BlueSoft = Color.FromArgb(231, 242, 248);
        public static readonly Color Apricot = Color.FromArgb(244, 180, 106);
        public static readonly Color Cream = Color.FromArgb(255, 248, 232);
        public static readonly Color Danger = Color.FromArgb(185, 70, 51);
        public static readonly Color DangerSoft = Color.FromArgb(255, 235, 229);

        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        public static Font F(float size)
        {
            return F(size, FontStyle.Regular);
        }

        public static Font F(float size, FontStyle style)
        {
            string key = size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "|" + ((int)style).ToString();
            Font font;
            if (!Fonts.TryGetValue(key, out font))
            {
                try
                {
                    font = new Font("Microsoft YaHei UI", size, style, GraphicsUnit.Point);
                }
                catch
                {
                    font = new Font(SystemFonts.MessageBoxFont.FontFamily, size, style, GraphicsUnit.Point);
                }
                Fonts[key] = font;
            }
            return font;
        }

        public static Color Blend(Color a, Color b, double amount)
        {
            double t = Math.Max(0, Math.Min(1, amount));
            return Color.FromArgb(
                (int)Math.Round(a.R + (b.R - a.R) * t),
                (int)Math.Round(a.G + (b.G - a.G) * t),
                (int)Math.Round(a.B + (b.B - a.B) * t));
        }

        public static GraphicsPath RoundRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = radius * 2f;
            if (radius <= 0 || rect.Width <= 0 || rect.Height <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            diameter = Math.Min(diameter, Math.Min(rect.Width, rect.Height));
            path.AddArc(rect.X, rect.Y, diameter, diameter, 180, 90);
            path.AddArc(rect.Right - diameter, rect.Y, diameter, diameter, 270, 90);
            path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(rect.X, rect.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Color color, RectangleF rect, float radius)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (SolidBrush brush = new SolidBrush(color))
            {
                g.FillPath(brush, path);
            }
        }

        public static void DrawRound(Graphics g, Color color, RectangleF rect, float radius, float width)
        {
            using (GraphicsPath path = RoundRect(rect, radius))
            using (Pen pen = new Pen(color, width))
            {
                g.DrawPath(pen, path);
            }
        }

        public static void Card(Graphics g, RectangleF rect)
        {
            FillRound(g, Surface, rect, 8f);
            DrawRound(g, Line, new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 1f), 8f, 1f);
        }

        public static void DrawText(Graphics g, string text, Font font, Color color, Rectangle rect, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text, font, rect, color, flags | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }

        public static void Centered(Graphics g, string text, Font font, Color color, Rectangle rect)
        {
            DrawText(g, text, font, color, rect, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }

        public static void DrawGlyph(Graphics g, Glyph glyph, RectangleF bounds, Color color, float stroke)
        {
            SmoothingMode oldMode = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(color, stroke))
            using (SolidBrush brush = new SolidBrush(color))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                float x = bounds.X;
                float y = bounds.Y;
                float w = bounds.Width;
                float h = bounds.Height;
                float cx = x + w / 2f;
                float cy = y + h / 2f;

                if (glyph == Glyph.Eye)
                {
                    using (GraphicsPath path = new GraphicsPath())
                    {
                        path.AddBezier(x, cy, x + w * 0.22f, y + h * 0.10f, x + w * 0.78f, y + h * 0.10f, x + w, cy);
                        path.AddBezier(x + w, cy, x + w * 0.78f, y + h * 0.90f, x + w * 0.22f, y + h * 0.90f, x, cy);
                        g.DrawPath(pen, path);
                    }
                    g.FillEllipse(brush, cx - w * 0.10f, cy - w * 0.10f, w * 0.20f, w * 0.20f);
                }
                else if (glyph == Glyph.Move)
                {
                    g.DrawEllipse(pen, cx - w * 0.12f, y + h * 0.04f, w * 0.24f, w * 0.24f);
                    g.DrawLine(pen, cx, y + h * 0.31f, cx, y + h * 0.62f);
                    g.DrawLine(pen, cx, y + h * 0.40f, x + w * 0.12f, y + h * 0.52f);
                    g.DrawLine(pen, cx, y + h * 0.40f, x + w * 0.88f, y + h * 0.32f);
                    g.DrawLine(pen, cx, y + h * 0.62f, x + w * 0.20f, y + h * 0.94f);
                    g.DrawLine(pen, cx, y + h * 0.62f, x + w * 0.82f, y + h * 0.92f);
                }
                else if (glyph == Glyph.Water)
                {
                    using (GraphicsPath path = new GraphicsPath())
                    {
                        path.AddBezier(cx, y + h * 0.04f, x + w * 0.70f, y + h * 0.38f, x + w * 0.90f, y + h * 0.58f, x + w * 0.86f, y + h * 0.72f);
                        path.AddBezier(x + w * 0.86f, y + h * 0.72f, x + w * 0.82f, y + h * 0.98f, x + w * 0.18f, y + h * 0.98f, x + w * 0.14f, y + h * 0.72f);
                        path.AddBezier(x + w * 0.14f, y + h * 0.72f, x + w * 0.10f, y + h * 0.58f, x + w * 0.30f, y + h * 0.38f, cx, y + h * 0.04f);
                        g.DrawPath(pen, path);
                    }
                    g.DrawArc(pen, cx - w * 0.19f, cy + h * 0.04f, w * 0.34f, h * 0.28f, 15, 100);
                }
                else
                {
                    g.DrawArc(pen, x + w * 0.10f, y + h * 0.08f, w * 0.80f, h * 0.84f, 58, 246);
                    g.FillEllipse(brush, x + w * 0.65f, y + h * 0.24f, w * 0.10f, h * 0.10f);
                    g.FillEllipse(brush, x + w * 0.83f, y + h * 0.46f, w * 0.06f, h * 0.06f);
                }
            }
            g.SmoothingMode = oldMode;
        }

        public static Color SoftColor(Glyph glyph)
        {
            if (glyph == Glyph.Eye) return TealSoft;
            if (glyph == Glyph.Move) return OrangeSoft;
            if (glyph == Glyph.Water) return BlueSoft;
            return OrangeSoft;
        }

        public static Color AccentColor(Glyph glyph)
        {
            if (glyph == Glyph.Eye) return Teal;
            if (glyph == Glyph.Move) return Orange;
            if (glyph == Glyph.Water) return Blue;
            return Danger;
        }
    }

    internal sealed class RoundButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public Color NormalColor { get; set; }
        public Color HoverColor { get; set; }
        public Color BorderColor { get; set; }
        public Color TextColor { get; set; }
        public int Radius { get; set; }

        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Theme.Surface;
            NormalColor = Theme.Teal;
            HoverColor = Theme.TealHover;
            BorderColor = Color.Transparent;
            TextColor = Color.White;
            Radius = 8;
            Font = Theme.F(10f, FontStyle.Bold);
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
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
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _pressed = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color fill = NormalColor;
            if (!Enabled)
            {
                fill = Theme.Blend(NormalColor, Theme.Background, 0.58);
            }
            else if (_pressed)
            {
                fill = Theme.Blend(NormalColor, Color.Black, 0.12);
            }
            else if (_hover)
            {
                fill = HoverColor;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Theme.FillRound(g, fill, rect, Radius);
            if (BorderColor.A > 0)
            {
                Theme.DrawRound(g, BorderColor, rect, Radius, 1f);
            }
            if (Focused && ShowFocusCues)
            {
                RectangleF inner = new RectangleF(2.5f, 2.5f, Width - 5f, Height - 5f);
                Theme.DrawRound(g, Theme.Blend(fill, Color.White, 0.45), inner, Math.Max(2, Radius - 2), 1f);
            }
            Theme.Centered(g, Text, Font, Enabled ? TextColor : Theme.Blend(TextColor, fill, 0.35), new Rectangle(8, 0, Width - 16, Height));
        }
    }

    internal sealed class ToggleSwitch : Control
    {
        private bool _checked;
        private bool _hover;

        public event EventHandler CheckedChanged;
        public Color AccentColor { get; set; }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                }
            }
        }

        public ToggleSwitch()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Size = new Size(46, 26);
            BackColor = Theme.Surface;
            AccentColor = Theme.Teal;
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
            if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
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
            Invalidate();
            base.OnMouseLeave(e);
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Color track = _checked ? AccentColor : Color.FromArgb(193, 205, 200);
            if (_hover) track = Theme.Blend(track, Color.Black, 0.07);
            Theme.FillRound(g, track, new RectangleF(1, 2, Width - 2, Height - 4), (Height - 4) / 2f);
            float knob = Height - 8f;
            float knobX = _checked ? Width - knob - 4f : 4f;
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(35, 30, 50, 45)))
            {
                g.FillEllipse(shadow, knobX, 5f, knob, knob);
            }
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                g.FillEllipse(white, knobX, 4f, knob, knob);
            }
            if (Focused && ShowFocusCues)
            {
                Theme.DrawRound(g, Theme.Blend(AccentColor, Color.White, 0.25), new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), (Height - 1f) / 2f, 1f);
            }
        }
    }
}
