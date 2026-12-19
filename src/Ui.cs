using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Fuenfi
{
    enum Glyph { None, Play, Dice, Check, Pause, Chevron, Plus, Back, Close, Rock }

    static class Ui
    {
        public static float S = 1f;

        public static readonly Color Cream = Color.FromArgb(255, 251, 245);
        public static readonly Color Ink = Color.FromArgb(43, 43, 51);
        public static readonly Color Muted = Color.FromArgb(112, 112, 124);
        public static readonly Color Line = Color.FromArgb(232, 225, 214);
        public static readonly Color Navy = Color.FromArgb(26, 34, 52);

        /// <summary>Wechselnde Akzentfarben (gegen Gewöhnung).</summary>
        public static readonly Color[] Accents =
        {
            Color.FromArgb(255, 122, 89),   // Koralle
            Color.FromArgb(22, 160, 148),   // Petrol
            Color.FromArgb(232, 160, 0),    // Sonne
            Color.FromArgb(123, 97, 255),   // Violett
            Color.FromArgb(52, 132, 245),   // Himmel
            Color.FromArgb(70, 170, 80),    // Blatt
            Color.FromArgb(232, 72, 140)    // Pink
        };

        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

        public static void InitScale()
        {
            string env = Environment.GetEnvironmentVariable("FUENFI_SCALE");
            float f;
            if (!string.IsNullOrEmpty(env) && float.TryParse(env, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f) && f > 0.5f)
            {
                S = f;
                return;
            }
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) S = g.DpiX / 96f;
            }
            catch
            {
                S = 1f;
            }
            if (S < 1f) S = 1f;
        }

        public static int Px(float v)
        {
            return (int)Math.Round(v * S);
        }

        public static float Pf(float v)
        {
            return v * S;
        }

        /// <summary>Schrift in Punkt; Windows skaliert Punktgrößen selbst mit der DPI.</summary>
        public static Font F(float pt, FontStyle st)
        {
            return F("Segoe UI", pt, st);
        }

        public static Font Semi(float pt)
        {
            return F("Segoe UI Semibold", pt, FontStyle.Regular);
        }

        public static Font F(string name, float pt, FontStyle st)
        {
            string key = name + "|" + pt + "|" + st;
            Font f;
            if (!fonts.TryGetValue(key, out f))
            {
                f = new Font(name, pt, st);
                fonts[key] = f;
            }
            return f;
        }

        public static Color Mix(Color a, Color b, float t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Lighten(Color c, float t)
        {
            return Mix(c, Color.White, t);
        }

        public static Color Darken(Color c, float t)
        {
            return Mix(c, Color.Black, t);
        }

        public static Color Alpha(Color c, int a)
        {
            return Color.FromArgb(a, c.R, c.G, c.B);
        }

        public static Color CategoryColor(string cat)
        {
            switch (cat)
            {
                case "Aufräumen": return Accents[0];
                case "Putzen": return Accents[4];
                case "Bewegung": return Accents[5];
                case "Training": return Color.FromArgb(205, 70, 60);
                case "Papierkram": return Accents[3];
                case "Kopf sortieren": return Color.FromArgb(200, 135, 0);
                case "Gönn dir": return Accents[6];
                case "Zappeln": return Accents[1];
            }
            return Muted;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
            {
                p.AddRectangle(r);
                return p;
            }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Smooth(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        public static void Text(Graphics g, string s, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v, bool wrap)
        {
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = h;
                sf.LineAlignment = v;
                sf.Trimming = StringTrimming.EllipsisWord;
                if (!wrap) sf.FormatFlags |= StringFormatFlags.NoWrap;
                sf.FormatFlags |= StringFormatFlags.LineLimit;
                using (SolidBrush b = new SolidBrush(c)) g.DrawString(s ?? "", f, b, r, sf);
            }
        }

        public static SizeF Measure(Graphics g, string s, Font f, float width)
        {
            using (StringFormat sf = new StringFormat())
            {
                return g.MeasureString(s ?? "", f, (int)Math.Max(1, width), sf);
            }
        }

        /// <summary>Kleine Vektor-Symbole (unabhängig von Schrift-Glyphen).</summary>
        public static void DrawGlyph(Graphics g, Glyph gl, RectangleF r, Color c)
        {
            float w = r.Width, h = r.Height, x = r.X, y = r.Y;
            float st = Math.Max(1.2f, w * 0.14f);
            using (SolidBrush b = new SolidBrush(c))
            using (Pen p = new Pen(c, st))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                switch (gl)
                {
                    case Glyph.Play:
                        g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.22f, y + h * 0.12f), new PointF(x + w * 0.88f, y + h * 0.5f), new PointF(x + w * 0.22f, y + h * 0.88f) });
                        break;
                    case Glyph.Dice:
                        using (GraphicsPath gp = Round(new RectangleF(x + w * 0.08f, y + h * 0.08f, w * 0.84f, h * 0.84f), w * 0.2f))
                        using (Pen p2 = new Pen(c, Math.Max(1.1f, w * 0.1f)))
                            g.DrawPath(p2, gp);
                        float dr = w * 0.09f;
                        g.FillEllipse(b, x + w * 0.32f - dr, y + h * 0.32f - dr, dr * 2, dr * 2);
                        g.FillEllipse(b, x + w * 0.5f - dr, y + h * 0.5f - dr, dr * 2, dr * 2);
                        g.FillEllipse(b, x + w * 0.68f - dr, y + h * 0.68f - dr, dr * 2, dr * 2);
                        break;
                    case Glyph.Check:
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.15f, y + h * 0.52f), new PointF(x + w * 0.42f, y + h * 0.78f), new PointF(x + w * 0.88f, y + h * 0.22f) });
                        break;
                    case Glyph.Pause:
                        g.FillRectangle(b, x + w * 0.2f, y + h * 0.15f, w * 0.2f, h * 0.7f);
                        g.FillRectangle(b, x + w * 0.6f, y + h * 0.15f, w * 0.2f, h * 0.7f);
                        break;
                    case Glyph.Chevron:
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.2f, y + h * 0.35f), new PointF(x + w * 0.5f, y + h * 0.68f), new PointF(x + w * 0.8f, y + h * 0.35f) });
                        break;
                    case Glyph.Plus:
                        g.DrawLine(p, x + w * 0.5f, y + h * 0.15f, x + w * 0.5f, y + h * 0.85f);
                        g.DrawLine(p, x + w * 0.15f, y + h * 0.5f, x + w * 0.85f, y + h * 0.5f);
                        break;
                    case Glyph.Back:
                        g.DrawLines(p, new PointF[] { new PointF(x + w * 0.6f, y + h * 0.15f), new PointF(x + w * 0.25f, y + h * 0.5f), new PointF(x + w * 0.6f, y + h * 0.85f) });
                        break;
                    case Glyph.Close:
                        g.DrawLine(p, x + w * 0.22f, y + h * 0.22f, x + w * 0.78f, y + h * 0.78f);
                        g.DrawLine(p, x + w * 0.78f, y + h * 0.22f, x + w * 0.22f, y + h * 0.78f);
                        break;
                    case Glyph.Rock:
                        g.FillPolygon(b, new PointF[] {
                            new PointF(x + w * 0.1f, y + h * 0.85f), new PointF(x + w * 0.25f, y + h * 0.4f), new PointF(x + w * 0.45f, y + h * 0.2f),
                            new PointF(x + w * 0.7f, y + h * 0.3f), new PointF(x + w * 0.9f, y + h * 0.85f) });
                        break;
                }
            }
        }
    }

    /// <summary>Runde, selbst gezeichnete Schaltfläche. Nimmt keinen Fokus (stiehlt also keine Aktivierung).</summary>
    class PillButton : Control
    {
        public Color Accent = Ui.Accents[0];
        public bool Filled;
        public bool Quiet;
        public Glyph Icon = Glyph.None;
        public Color Back = Ui.Cream;
        bool hover, press;

        public PillButton(string text)
        {
            Text = text;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.Hand;
            Font = Ui.Semi(9.5f);
            Height = Ui.Px(32);
        }

        public int PreferredWidth()
        {
            using (Bitmap bmp = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                float tw = g.MeasureString(Text, Font).Width;
                float icon = Icon == Glyph.None ? 0 : Ui.Pf(18);
                return (int)Math.Ceiling(tw + icon + Ui.Pf(Quiet ? 10 : 26));
            }
        }

        public void FitWidth()
        {
            Width = PreferredWidth();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Back);
            RectangleF r = new RectangleF(1, 1, Width - 2.5f, Height - 2.5f);
            Color text;
            using (GraphicsPath p = Ui.Round(r, r.Height / 2f))
            {
                if (Filled)
                {
                    Color fill = press ? Ui.Darken(Accent, 0.18f) : hover ? Ui.Darken(Accent, 0.08f) : Accent;
                    using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                    text = Color.White;
                }
                else if (Quiet)
                {
                    if (hover) using (SolidBrush b = new SolidBrush(Ui.Alpha(Accent, 28))) g.FillPath(b, p);
                    text = hover ? Ui.Darken(Accent, 0.2f) : Ui.Muted;
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(press ? Ui.Lighten(Accent, 0.72f) : hover ? Ui.Lighten(Accent, 0.86f) : Color.White)) g.FillPath(b, p);
                    using (Pen pen = new Pen(Ui.Lighten(Accent, 0.25f), Math.Max(1f, Ui.Pf(1.4f)))) g.DrawPath(pen, p);
                    text = Ui.Darken(Accent, 0.22f);
                }
            }
            float iconW = Icon == Glyph.None ? 0 : Ui.Pf(18);
            SizeF ts = g.MeasureString(Text, Font);
            float total = ts.Width + iconW;
            float x0 = (Width - total) / 2f;
            if (Icon != Glyph.None)
            {
                float isz = Ui.Pf(12);
                Ui.DrawGlyph(g, Icon, new RectangleF(x0 + Ui.Pf(1), (Height - isz) / 2f, isz, isz), text);
            }
            using (SolidBrush tb = new SolidBrush(text))
                g.DrawString(Text, Font, tb, x0 + iconW, (Height - ts.Height) / 2f + Ui.Pf(0.5f));
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; press = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { press = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { press = false; Invalidate(); base.OnMouseUp(e); }
    }
}
