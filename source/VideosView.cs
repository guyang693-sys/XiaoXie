// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace XiaoXie
{
    [Flags]
    internal enum VideoTopic
    {
        None = 0,
        Baduanjin = 1,
        Shoulder = 2,
        Quick = 4
    }

    internal sealed class CuratedVideo
    {
        public string Title;
        public string Creator;
        public string Duration;
        public string Tags;
        public string Url;
        public VideoTopic Topics;
        public string TopicLabel;
        public Color Accent;
        public Color Soft;
    }

    internal sealed class VideosView : UserControl
    {
        private readonly List<CuratedVideo> _catalog;
        private readonly List<string> _localFiles;
        private readonly List<HitTarget> _hits;
        private int _filterMask;
        private int _localPage;
        private string _hoverKey;
        private const int LocalPageSize = 3;

        public VideosView()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Dock = DockStyle.Fill;
            Margin = Padding.Empty;
            _filterMask = 0;
            _localFiles = new List<string>();
            _hits = new List<HitTarget>();
            _hoverKey = "";
            _catalog = CreateCatalog();
            RefreshLocalVideos();
        }

        public void RefreshLocalVideos()
        {
            _localFiles.Clear();
            try
            {
                string dir = VideosDirectory;
                if (Directory.Exists(dir))
                {
                    List<string> found = new List<string>();
                    string[] files = Directory.GetFiles(dir);
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (IsSupportedVideo(files[i])) found.Add(files[i]);
                    }
                    found.Sort(delegate(string a, string b)
                    {
                        int compare = File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a));
                        if (compare == 0) compare = StringComparer.CurrentCultureIgnoreCase.Compare(a, b);
                        return compare;
                    });
                    _localFiles.AddRange(found);
                }
            }
            catch
            {
            }
            int pages = LocalPageCount;
            if (_localPage >= pages) _localPage = Math.Max(0, pages - 1);
            RebuildHits();
            Invalidate();
        }

        private static string VideosDirectory
        {
            get { return Path.Combine(StateStore.DataDirectory, "videos"); }
        }

        private static bool IsSupportedVideo(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            return ext == ".mp4" || ext == ".mkv" || ext == ".webm" || ext == ".avi" ||
                   ext == ".mov" || ext == ".wmv" || ext == ".m4v" || ext == ".ts";
        }

        private int LocalPageCount
        {
            get { return Math.Max(1, (int)Math.Ceiling(_localFiles.Count / (double)LocalPageSize)); }
        }

        internal static List<CuratedVideo> CreateCatalog()
        {
            List<CuratedVideo> list = new List<CuratedVideo>();
            list.Add(new CuratedVideo
            {
                Title = "八段锦完整跟练 · 口令版",
                Creator = "太极杨振宇",
                Duration = "11:59",
                Tags = "呼吸口令 · 全身 · 热门",
                Url = "https://www.bilibili.com/video/BV1VsDpYXEqD",
                Topics = VideoTopic.Baduanjin,
                TopicLabel = "八段锦",
                Accent = Theme.Teal,
                Soft = Theme.TealSoft
            });
            list.Add(new CuratedVideo
            {
                Title = "国家应急广播版八段锦",
                Creator = "国家应急广播",
                Duration = "12:02",
                Tags = "完整示范 · 口令 · 媒体版",
                Url = "https://www.bilibili.com/video/BV18NTk6sEDw",
                Topics = VideoTopic.Baduanjin,
                TopicLabel = "八段锦",
                Accent = Theme.Orange,
                Soft = Theme.OrangeSoft
            });
            list.Add(new CuratedVideo
            {
                Title = "坐式八段锦",
                Creator = "自由自在1127",
                Duration = "16:13",
                Tags = "坐姿友好 · 低冲击 · 工位",
                Url = "https://www.bilibili.com/video/BV1SUsGzYEZJ",
                Topics = VideoTopic.Baduanjin,
                TopicLabel = "八段锦",
                Accent = Theme.Blue,
                Soft = Theme.BlueSoft
            });
            list.Add(new CuratedVideo
            {
                Title = "10 分钟肩颈拉伸",
                Creator = "范李猿",
                Duration = "12:45",
                Tags = "坐姿 · 自我按摩 · 高收藏",
                Url = "https://www.bilibili.com/video/BV1vu411e7fC",
                Topics = VideoTopic.Shoulder,
                TopicLabel = "肩颈",
                Accent = Theme.Teal,
                Soft = Theme.TealSoft
            });
            list.Add(new CuratedVideo
            {
                Title = "4 分钟肩颈快练",
                Creator = "钳钳妈阿曼达呀",
                Duration = "04:14",
                Tags = "快捷 · 工位 · 午休",
                Url = "https://www.bilibili.com/video/BV1KU4y1Y7QP",
                Topics = VideoTopic.Shoulder | VideoTopic.Quick,
                TopicLabel = "快捷",
                Accent = Theme.Orange,
                Soft = Theme.OrangeSoft
            });
            list.Add(new CuratedVideo
            {
                Title = "8 分钟颈背舒展",
                Creator = "帕梅拉 Pamela Reif",
                Duration = "08:34",
                Tags = "颈背 · 舒展 · 热门",
                Url = "https://www.bilibili.com/video/BV1uf4y187x1",
                Topics = VideoTopic.Shoulder,
                TopicLabel = "肩颈",
                Accent = Theme.Blue,
                Soft = Theme.BlueSoft
            });
            return list;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Theme.Background);
            _hits.Clear();

            int margin = 32;
            int innerW = ClientSize.Width - margin * 2;
            RectangleF banner = new RectangleF(margin, 12, innerW, 82);
            DrawBanner(g, banner);
            DrawFilters(g, margin);
            DrawCurated(g, margin, innerW);
            DrawLocalSection(g, margin, innerW);
        }

        private void DrawBanner(Graphics g, RectangleF rect)
        {
            Color soft = Color.FromArgb(232, 242, 236);
            Color border = Color.FromArgb(205, 224, 214);
            Theme.FillRound(g, soft, rect, 8f);
            Theme.DrawRound(g, border, rect, 8f, 1f);

            RectangleF icon = new RectangleF(rect.X + 22, rect.Y + 18, 46, 46);
            Theme.FillRound(g, Theme.Teal, icon, 23f);
            DrawPlay(g, new RectangleF(icon.X + 14, icon.Y + 13, 18, 20), Color.White);
            Theme.DrawText(g, "跟做视频", Theme.F(18f, FontStyle.Bold), Theme.Ink, new Rectangle((int)rect.X + 84, (int)rect.Y + 12, 220, 36), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "在线视频由原作者发布，点击后用默认浏览器打开；离线视频可导入本地。", Theme.F(10f), Theme.Muted, new Rectangle((int)rect.X + 85, (int)rect.Y + 47, (int)rect.Width - 500, 24), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            RectangleF folder = new RectangleF(rect.Right - 22 - 154, rect.Y + 20, 154, 42);
            RectangleF import = new RectangleF(folder.X - 10 - 132, rect.Y + 20, 132, 42);
            Color folderFill = _hoverKey == "folder" ? Theme.TealSoft : Color.White;
            Theme.FillRound(g, folderFill, folder, 8f);
            Theme.DrawRound(g, border, folder, 8f, 1f);
            Theme.Centered(g, "打开视频文件夹", Theme.F(10f, FontStyle.Bold), Theme.Teal, Rectangle.Round(folder));

            Color importFill = _hoverKey == "import" ? Theme.TealHover : Theme.Teal;
            Theme.FillRound(g, importFill, import, 8f);
            Theme.Centered(g, "导入本地视频", Theme.F(10f, FontStyle.Bold), Color.White, Rectangle.Round(import));
            AddHit("folder", folder);
            AddHit("import", import);
        }

        private void DrawFilters(Graphics g, int margin)
        {
            string[] labels = { "全部", "八段锦", "肩颈放松", "5 分钟内" };
            int[] masks = { 0, (int)VideoTopic.Baduanjin, (int)VideoTopic.Shoulder, (int)VideoTopic.Quick };
            int x = margin;
            int y = 107;
            for (int i = 0; i < labels.Length; i++)
            {
                int width = TextRenderer.MeasureText(labels[i], Theme.F(10f, FontStyle.Bold)).Width + 38;
                RectangleF rect = new RectangleF(x, y, Math.Max(74, width), 34);
                bool selected = _filterMask == masks[i];
                string key = "filter:" + i.ToString(CultureInfo.InvariantCulture);
                Color fill;
                Color text;
                if (selected)
                {
                    fill = Theme.Teal;
                    text = Color.White;
                }
                else
                {
                    fill = _hoverKey == key ? Theme.TealSoft : Color.White;
                    text = Theme.Muted;
                    Theme.DrawRound(g, Theme.Line, rect, 17f, 1f);
                }
                Theme.FillRound(g, fill, rect, 17f);
                Theme.Centered(g, labels[i], Theme.F(10f, FontStyle.Bold), text, Rectangle.Round(rect));
                AddHit(key, rect);
                x += (int)rect.Width + 8;
            }
            Theme.DrawText(g, "在线视频仅打开原页面，不在小歇内下载或转存。", Theme.F(9.3f), Theme.Muted, new Rectangle(ClientSize.Width - margin - 360, y + 4, 360, 26), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
        }

        private void DrawCurated(Graphics g, int margin, int innerW)
        {
            List<CuratedVideo> visible = new List<CuratedVideo>();
            for (int i = 0; i < _catalog.Count; i++)
            {
                if (_filterMask == 0 || ((int)_catalog[i].Topics & _filterMask) != 0) visible.Add(_catalog[i]);
            }

            int gap = 14;
            int cardW = (innerW - gap * 2) / 3;
            int cardH = 168;
            int startY = 151;
            for (int i = 0; i < visible.Count && i < 6; i++)
            {
                int row = i / 3;
                int col = i % 3;
                int width = col == 2 ? innerW - (cardW + gap) * 2 : cardW;
                RectangleF rect = new RectangleF(margin + col * (cardW + gap), startY + row * (cardH + gap), width, cardH);
                DrawCuratedCard(g, rect, visible[i], i);
            }
        }

        private void DrawCuratedCard(Graphics g, RectangleF rect, CuratedVideo item, int displayIndex)
        {
            Theme.Card(g, rect);
            RectangleF tile = new RectangleF(rect.X + 18, rect.Y + 16, 68, 68);
            Theme.FillRound(g, item.Soft, tile, 8f);
            using (Pen ring = new Pen(Theme.Blend(item.Accent, Color.White, 0.68), 1.5f))
            {
                g.DrawEllipse(ring, tile.X + 10, tile.Y + 10, 48, 48);
                g.DrawArc(ring, tile.X + 29, tile.Y - 1, 28, 28, 195, 95);
            }
            RectangleF circle = new RectangleF(tile.X + 18, tile.Y + 18, 32, 32);
            using (SolidBrush white = new SolidBrush(Color.White))
            {
                g.FillEllipse(white, circle);
            }
            DrawPlay(g, new RectangleF(circle.X + 11, circle.Y + 9, 13, 14), item.Accent);

            int pillW = Math.Max(52, TextRenderer.MeasureText(item.TopicLabel, Theme.F(8.8f, FontStyle.Bold)).Width + 20);
            RectangleF pill = new RectangleF(rect.X + 100, rect.Y + 15, pillW, 23);
            Theme.FillRound(g, item.Soft, pill, 11.5f);
            Theme.Centered(g, item.TopicLabel, Theme.F(8.8f, FontStyle.Bold), item.Accent, Rectangle.Round(pill));

            RectangleF duration = new RectangleF(rect.Right - 70, rect.Y + 15, 52, 23);
            Theme.FillRound(g, Theme.SurfaceSoft, duration, 11.5f);
            Theme.Centered(g, item.Duration, Theme.F(8.8f, FontStyle.Bold), Theme.Muted, Rectangle.Round(duration));

            Theme.DrawText(g, item.Title, Theme.F(11.8f, FontStyle.Bold), Theme.Ink, new Rectangle((int)rect.X + 100, (int)rect.Y + 42, (int)rect.Width - 118, 42), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis);
            Theme.DrawText(g, "B站 · " + item.Creator, Theme.F(9.3f), Theme.Muted, new Rectangle((int)rect.X + 100, (int)rect.Y + 86, (int)rect.Width - 118, 21), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            using (Pen line = new Pen(Theme.Line, 1f))
            {
                g.DrawLine(line, rect.X + 18, rect.Y + 114, rect.Right - 18, rect.Y + 114);
            }
            Theme.DrawText(g, item.Tags, Theme.F(9.3f), Theme.Muted, new Rectangle((int)rect.X + 18, (int)rect.Y + 121, (int)rect.Width - 150, 30), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            RectangleF button = new RectangleF(rect.Right - 124, rect.Y + 120, 106, 32);
            string key = "curated:" + displayIndex.ToString(CultureInfo.InvariantCulture);
            Color fill = _hoverKey == key ? Theme.Blend(item.Accent, Color.Black, 0.10) : item.Accent;
            Theme.FillRound(g, fill, button, 8f);
            Theme.Centered(g, "打开视频", Theme.F(9.8f, FontStyle.Bold), Color.White, Rectangle.Round(button));
            AddHit(key, button);
        }

        private void DrawLocalSection(Graphics g, int margin, int innerW)
        {
            int titleY = 520;
            Theme.DrawText(g, "本地视频", Theme.F(13f, FontStyle.Bold), Theme.Ink, new Rectangle(margin, titleY, 180, 26), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            Theme.DrawText(g, "只保存在这台电脑，断网也能打开", Theme.F(9.3f), Theme.Muted, new Rectangle(margin + 92, titleY + 1, 300, 24), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);

            int pages = LocalPageCount;
            if (_localFiles.Count > LocalPageSize)
            {
                RectangleF next = new RectangleF(ClientSize.Width - margin - 28, titleY, 28, 26);
                RectangleF prev = new RectangleF(next.X - 6 - 28, titleY, 28, 26);
                string pageText = (_localPage + 1).ToString(CultureInfo.InvariantCulture) + " / " + pages.ToString(CultureInfo.InvariantCulture);
                Theme.DrawText(g, pageText, Theme.F(9.5f, FontStyle.Bold), Theme.Muted, new Rectangle((int)prev.X - 54, titleY, 48, 26), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
                DrawPageButton(g, prev, false, _localPage > 0, "prev");
                DrawPageButton(g, next, true, _localPage < pages - 1, "next");
            }
            else
            {
                string count = _localFiles.Count == 0 ? "" : "共 " + _localFiles.Count.ToString(CultureInfo.InvariantCulture) + " 个";
                Theme.DrawText(g, count, Theme.F(9.3f), Theme.Muted, new Rectangle(ClientSize.Width - margin - 140, titleY, 140, 26), TextFormatFlags.Right | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
            }

            int bodyY = 551;
            int bodyH = Math.Max(112, ClientSize.Height - bodyY - 18);
            if (_localFiles.Count == 0)
            {
                RectangleF empty = new RectangleF(margin, bodyY, innerW, bodyH);
                Theme.FillRound(g, Theme.SurfaceSoft, empty, 8f);
                using (Pen dashed = new Pen(Theme.Line, 1f))
                {
                    dashed.DashStyle = DashStyle.Dash;
                    using (GraphicsPath path = Theme.RoundRect(new RectangleF(empty.X + 0.5f, empty.Y + 0.5f, empty.Width - 1, empty.Height - 1), 8f))
                    {
                        g.DrawPath(dashed, path);
                    }
                }
                RectangleF circle = new RectangleF(empty.X + 26, empty.Y + (bodyH - 44) / 2f, 44, 44);
                Theme.FillRound(g, Theme.TealSoft, circle, 22f);
                DrawPlay(g, new RectangleF(circle.X + 16, circle.Y + 13, 15, 17), Theme.Teal);
                Theme.DrawText(g, "还没有本地视频", Theme.F(11.5f, FontStyle.Bold), Theme.Ink, new Rectangle((int)empty.X + 88, (int)empty.Y + 24, 300, 28), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
                string dir = VideosDirectory;
                Theme.DrawText(g, "点击右上角“导入本地视频”，文件会复制到 " + dir, Theme.F(9.5f), Theme.Muted, new Rectangle((int)empty.X + 88, (int)empty.Y + 54, (int)empty.Width - 116, 40), TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis);
                return;
            }

            int gap = 14;
            int cardW = (innerW - gap * 2) / 3;
            int start = _localPage * LocalPageSize;
            for (int i = start; i < _localFiles.Count && i < start + LocalPageSize; i++)
            {
                int displayIndex = i - start;
                int width = displayIndex == 2 ? innerW - (cardW + gap) * 2 : cardW;
                RectangleF rect = new RectangleF(margin + displayIndex * (cardW + gap), bodyY, width, bodyH);
                DrawLocalCard(g, rect, _localFiles[i], displayIndex);
            }
        }

        private void DrawPageButton(Graphics g, RectangleF rect, bool right, bool enabled, string key)
        {
            Color fill = enabled && _hoverKey == key ? Theme.TealSoft : Color.White;
            Theme.FillRound(g, fill, rect, 7f);
            Theme.DrawRound(g, Theme.Line, rect, 7f, 1f);
            Color color = enabled ? Theme.Teal : Color.FromArgb(186, 197, 192);
            using (Pen pen = new Pen(color, 1.8f))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                float cx = rect.X + rect.Width / 2f;
                float cy = rect.Y + rect.Height / 2f;
                float direction = right ? 1f : -1f;
                g.DrawLines(pen, new PointF[]
                {
                    new PointF(cx - 3f * direction, cy - 5f),
                    new PointF(cx + 3f * direction, cy),
                    new PointF(cx - 3f * direction, cy + 5f)
                });
            }
            if (enabled) AddHit(key, rect);
        }

        private void DrawLocalCard(Graphics g, RectangleF rect, string path, int displayIndex)
        {
            Theme.Card(g, rect);
            string name = Path.GetFileNameWithoutExtension(path);
            if (String.IsNullOrWhiteSpace(name)) name = "本地视频";
            name = name.Replace('_', ' ').Trim();
            FileInfo info = new FileInfo(path);
            RectangleF circle = new RectangleF(rect.X + 16, rect.Y + 15, 38, 38);
            Theme.FillRound(g, Theme.BlueSoft, circle, 19f);
            DrawPlay(g, new RectangleF(circle.X + 14, circle.Y + 11, 13, 15), Theme.Blue);
            Theme.DrawText(g, name, Theme.F(11.2f, FontStyle.Bold), Theme.Ink, new Rectangle((int)rect.X + 64, (int)rect.Y + 13, (int)rect.Width - 82, 26), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            string meta = Path.GetExtension(path).TrimStart('.').ToUpperInvariant() + " · " + FormatSize(info.Length) + " · 本地";
            Theme.DrawText(g, meta, Theme.F(9f), Theme.Muted, new Rectangle((int)rect.X + 64, (int)rect.Y + 38, (int)rect.Width - 82, 21), TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            using (Pen line = new Pen(Theme.Line, 1f))
            {
                g.DrawLine(line, rect.X + 16, rect.Y + 66, rect.Right - 16, rect.Y + 66);
            }

            RectangleF play = new RectangleF(rect.X + 16, rect.Y + 77, 86, 30);
            RectangleF remove = new RectangleF(rect.X + 110, rect.Y + 77, 66, 30);
            string playKey = "localPlay:" + displayIndex.ToString(CultureInfo.InvariantCulture);
            string removeKey = "localRemove:" + displayIndex.ToString(CultureInfo.InvariantCulture);
            Theme.FillRound(g, _hoverKey == playKey ? Theme.Blend(Theme.Blue, Color.Black, 0.10) : Theme.Blue, play, 8f);
            Theme.Centered(g, "播放", Theme.F(9.8f, FontStyle.Bold), Color.White, Rectangle.Round(play));
            Color removeFill = _hoverKey == removeKey ? Theme.DangerSoft : Theme.SurfaceSoft;
            Theme.FillRound(g, removeFill, remove, 8f);
            Theme.Centered(g, "移除", Theme.F(9.3f, FontStyle.Bold), _hoverKey == removeKey ? Theme.Danger : Theme.Muted, Rectangle.Round(remove));
            AddHit(playKey, play);
            AddHit(removeKey, remove);
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L) return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
            return Math.Max(0.1, bytes / (1024.0 * 1024.0)).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        private static void DrawPlay(Graphics g, RectangleF rect, Color color)
        {
            using (SolidBrush brush = new SolidBrush(color))
            {
                PointF[] points =
                {
                    new PointF(rect.X + rect.Width * 0.16f, rect.Y),
                    new PointF(rect.Right, rect.Y + rect.Height * 0.5f),
                    new PointF(rect.X + rect.Width * 0.16f, rect.Bottom)
                };
                g.FillPolygon(brush, points);
            }
        }

        private void AddHit(string key, RectangleF rect)
        {
            HitTarget target = new HitTarget();
            target.Key = key;
            target.Rect = rect;
            _hits.Add(target);
        }

        private void RebuildHits()
        {
            // Hits are rebuilt during paint; this keeps keyboard-independent mouse hit testing in sync.
            _hoverKey = "";
            _hits.Clear();
        }

        private string HitAt(Point point)
        {
            PointF p = new PointF(point.X, point.Y);
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (_hits[i].Rect.Contains(p)) return _hits[i].Key;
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
                if (key.StartsWith("filter:", StringComparison.Ordinal))
                {
                    int[] masks = { 0, (int)VideoTopic.Baduanjin, (int)VideoTopic.Shoulder, (int)VideoTopic.Quick };
                    int index;
                    if (Int32.TryParse(key.Substring(7), out index) && index >= 0 && index < masks.Length)
                    {
                        _filterMask = masks[index];
                        Invalidate();
                    }
                }
                else if (key == "import")
                {
                    ImportLocalVideos();
                }
                else if (key == "folder")
                {
                    OpenVideosFolder();
                }
                else if (key.StartsWith("curated:", StringComparison.Ordinal))
                {
                    int index;
                    if (Int32.TryParse(key.Substring(8), out index)) OpenCurated(index);
                }
                else if (key.StartsWith("localPlay:", StringComparison.Ordinal))
                {
                    int index;
                    if (Int32.TryParse(key.Substring(10), out index)) PlayLocal(index);
                }
                else if (key.StartsWith("localRemove:", StringComparison.Ordinal))
                {
                    int index;
                    if (Int32.TryParse(key.Substring(12), out index)) RemoveLocal(index);
                }
                else if (key == "prev" && _localPage > 0)
                {
                    _localPage--;
                    Invalidate();
                }
                else if (key == "next" && _localPage < LocalPageCount - 1)
                {
                    _localPage++;
                    Invalidate();
                }
            }
            base.OnMouseUp(e);
        }

        private void OpenCurated(int displayIndex)
        {
            List<CuratedVideo> visible = new List<CuratedVideo>();
            for (int i = 0; i < _catalog.Count; i++)
            {
                if (_filterMask == 0 || ((int)_catalog[i].Topics & _filterMask) != 0) visible.Add(_catalog[i]);
            }
            if (displayIndex < 0 || displayIndex >= visible.Count) return;
            OpenExternal(visible[displayIndex].Url);
        }

        private void OpenExternal(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("无法打开浏览器。\n\n" + url + "\n\n" + ex.Message);
            }
        }

        private void PlayLocal(int displayIndex)
        {
            int index = _localPage * LocalPageSize + displayIndex;
            if (index < 0 || index >= _localFiles.Count) return;
            string path = _localFiles[index];
            if (!File.Exists(path))
            {
                RefreshLocalVideos();
                ShowError("这个本地视频文件已经不在原位置。");
                return;
            }
            try
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("没有找到能播放这个视频的默认程序。\n请安装播放器，或点击“打开视频文件夹”手动打开。\n\n" + ex.Message);
            }
        }

        private void ImportLocalVideos()
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "选择要导入的跟练视频";
                dialog.Filter = "视频文件|*.mp4;*.mkv;*.webm;*.avi;*.mov;*.wmv;*.m4v;*.ts|所有文件|*.*";
                dialog.Multiselect = true;
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
                try
                {
                    Directory.CreateDirectory(VideosDirectory);
                    Cursor = Cursors.WaitCursor;
                    int copied = 0;
                    for (int i = 0; i < dialog.FileNames.Length; i++)
                    {
                        string source = dialog.FileNames[i];
                        if (!File.Exists(source)) continue;
                        string destination = UniqueDestination(Path.GetFileName(source));
                        if (String.Equals(Path.GetFullPath(source), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)) continue;
                        File.Copy(source, destination, false);
                        copied++;
                    }
                    _localPage = 0;
                    RefreshLocalVideos();
                    if (copied == 0) ShowError("没有导入新的视频文件。");
                }
                catch (Exception ex)
                {
                    ShowError("导入本地视频时出错。\n请检查磁盘空间，或确认文件没有被其他程序占用。\n\n" + ex.Message);
                }
                finally
                {
                    Cursor = Cursors.Default;
                }
            }
        }

        private static string UniqueDestination(string fileName)
        {
            string safeName = Path.GetFileName(fileName);
            string candidate = Path.Combine(VideosDirectory, safeName);
            if (!File.Exists(candidate)) return candidate;
            string stem = Path.GetFileNameWithoutExtension(safeName);
            string ext = Path.GetExtension(safeName);
            for (int n = 2; n < 10000; n++)
            {
                candidate = Path.Combine(VideosDirectory, stem + " (" + n.ToString(CultureInfo.InvariantCulture) + ")" + ext);
                if (!File.Exists(candidate)) return candidate;
            }
            return Path.Combine(VideosDirectory, stem + " (" + Guid.NewGuid().ToString("N").Substring(0, 8) + ")" + ext);
        }

        private void OpenVideosFolder()
        {
            try
            {
                Directory.CreateDirectory(VideosDirectory);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + VideosDirectory + "\"") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShowError("无法打开视频文件夹。\n\n" + ex.Message);
            }
        }

        private void RemoveLocal(int displayIndex)
        {
            int index = _localPage * LocalPageSize + displayIndex;
            if (index < 0 || index >= _localFiles.Count) return;
            string path = _localFiles[index];
            string full = Path.GetFullPath(path);
            string allowed = Path.GetFullPath(VideosDirectory) + Path.DirectorySeparatorChar;
            if (!full.StartsWith(allowed, StringComparison.OrdinalIgnoreCase)) return;
            string name = Path.GetFileName(path);
            DialogResult answer = MessageBox.Show(FindForm(), "从本地视频库移除“" + name + "”？\n\n这会删除小歇本地文件夹里的这个视频副本，不会影响你原来的下载文件。", "移除本地视频", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            try
            {
                File.Delete(path);
                RefreshLocalVideos();
            }
            catch (Exception ex)
            {
                ShowError("暂时无法移除这个视频，可能正在播放或被占用。\n\n" + ex.Message);
            }
        }

        private void ShowError(string message)
        {
            MessageBox.Show(FindForm(), message, "小歇", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private sealed class HitTarget
        {
            public string Key;
            public RectangleF Rect;
        }
    }
}
