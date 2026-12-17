using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace Fuenfi
{
    enum Mood { Happy, Excited, Proud, Hopeful, Sleepy, Calm, Wink, Working }

    /// <summary>Fünfi: ein rundes Kerlchen mit Spross auf dem Kopf (eigener Entwurf, rein vektoriell).</summary>
    static class Mascot
    {
        static readonly Color LeafFill = Color.FromArgb(120, 196, 96);
        static readonly Color LeafLine = Color.FromArgb(64, 140, 70);
        static readonly Color Mouth = Color.FromArgb(120, 34, 44);
        static readonly Color Tongue = Color.FromArgb(240, 120, 130);

        /// <param name="time">Sekunden seit Anzeige (für Wippen, Winken, Funkeln)</param>
        /// <param name="blink">0 = offen, 1 = zu</param>
        /// <param name="bob">senkrechter Versatz in Pixeln (Hüpfen)</param>
        public static void Draw(Graphics g, RectangleF box, Color body, Mood mood, float time, float blink, float bob, float lookX, float lookY)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float d = Math.Min(box.Width, box.Height);
            float R = d * 0.30f;
            float cx = box.X + box.Width / 2f;
            float cyGround = box.Y + box.Height * 0.58f;
            float cy = cyGround + bob;
            Color dark = Ui.Darken(body, 0.28f);
            Color light = Ui.Lighten(body, 0.38f);

            // Schatten am Boden (wird beim Hüpfen kleiner)
            float sh = 1f - Math.Min(0.5f, Math.Abs(bob) / (R * 1.5f));
            using (SolidBrush b = new SolidBrush(Color.FromArgb(30, 0, 0, 0)))
                g.FillEllipse(b, cx - R * 0.85f * sh, cyGround + R * 1.03f, R * 1.7f * sh, R * 0.22f);

            // Füße
            using (SolidBrush b = new SolidBrush(dark))
            {
                g.FillEllipse(b, cx - R * 0.64f, cy + R * 0.78f, R * 0.48f, R * 0.30f);
                g.FillEllipse(b, cx + R * 0.16f, cy + R * 0.78f, R * 0.48f, R * 0.30f);
            }

            DrawArms(g, cx, cy, R, body, dark, mood, time);
            DrawSprout(g, cx, cy - R * 0.93f, R, time, mood);

            // Körper
            RectangleF br = new RectangleF(cx - R * 1.03f, cy - R * 0.97f, R * 2.06f, R * 1.94f);
            using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(br.X, br.Y - 1, br.Width, br.Height + 2), light, body, 90f))
                g.FillEllipse(lg, br);
            using (Pen p = new Pen(dark, Math.Max(1f, R * 0.06f)))
                g.DrawEllipse(p, br);
            // Glanz
            using (SolidBrush b = new SolidBrush(Color.FromArgb(70, 255, 255, 255)))
                g.FillEllipse(b, cx - R * 0.72f, cy - R * 0.82f, R * 0.55f, R * 0.32f);

            // Bäckchen
            using (SolidBrush b = new SolidBrush(Color.FromArgb(105, 255, 120, 135)))
            {
                g.FillEllipse(b, cx - R * 0.80f, cy + R * 0.10f, R * 0.32f, R * 0.18f);
                g.FillEllipse(b, cx + R * 0.48f, cy + R * 0.10f, R * 0.32f, R * 0.18f);
            }

            DrawEyes(g, cx, cy, R, mood, blink, lookX, lookY, time);
            DrawMouth(g, cx, cy, R, mood, time);

            if (mood == Mood.Excited || mood == Mood.Proud) DrawSparkles(g, cx, cy, R, time);
            if (mood == Mood.Sleepy) DrawZzz(g, cx, cy, R, time);
        }

        static void DrawArms(Graphics g, float cx, float cy, float R, Color body, Color dark, Mood mood, float time)
        {
            PointF sl = new PointF(cx - R * 0.86f, cy + R * 0.10f);
            PointF sr = new PointF(cx + R * 0.86f, cy + R * 0.10f);
            PointF hl, hr;
            float wig = (float)Math.Sin(time * 9) * R * 0.10f;
            switch (mood)
            {
                case Mood.Excited:
                case Mood.Proud:
                    hl = new PointF(cx - R * 1.22f, cy - R * 0.80f + wig * 0.5f);
                    hr = new PointF(cx + R * 1.22f, cy - R * 0.80f - wig * 0.5f);
                    break;
                case Mood.Wink:
                case Mood.Happy:
                    hl = new PointF(cx - R * 1.18f, cy + R * 0.60f);
                    hr = new PointF(cx + R * 1.28f + wig, cy - R * 0.62f);
                    break;
                case Mood.Working:
                    float a = (float)Math.Sin(time * 5);
                    hl = new PointF(cx - R * 1.25f, cy + R * (0.05f + 0.35f * a));
                    hr = new PointF(cx + R * 1.25f, cy + R * (0.05f - 0.35f * a));
                    break;
                case Mood.Hopeful:
                    hl = new PointF(cx - R * 1.12f, cy + R * 0.55f);
                    hr = new PointF(cx + R * 1.25f, cy - R * 0.25f + wig * 0.6f);
                    break;
                default:
                    hl = new PointF(cx - R * 1.15f, cy + R * 0.62f);
                    hr = new PointF(cx + R * 1.15f, cy + R * 0.62f);
                    break;
            }
            using (Pen p = new Pen(dark, R * 0.17f))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawLine(p, sl, hl);
                g.DrawLine(p, sr, hr);
            }
            float hrd = R * 0.14f;
            using (SolidBrush b = new SolidBrush(body))
            using (Pen p = new Pen(dark, Math.Max(1f, R * 0.05f)))
            {
                g.FillEllipse(b, hl.X - hrd, hl.Y - hrd, hrd * 2, hrd * 2);
                g.DrawEllipse(p, hl.X - hrd, hl.Y - hrd, hrd * 2, hrd * 2);
                g.FillEllipse(b, hr.X - hrd, hr.Y - hrd, hrd * 2, hrd * 2);
                g.DrawEllipse(p, hr.X - hrd, hr.Y - hrd, hrd * 2, hrd * 2);
            }
        }

        static void DrawSprout(Graphics g, float x, float y, float R, float time, Mood mood)
        {
            float sway = (float)Math.Sin(time * 2.2) * (mood == Mood.Sleepy || mood == Mood.Calm ? 4f : 9f);
            if (mood == Mood.Sleepy) sway += 25f;
            GraphicsState st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(sway);
            using (Pen p = new Pen(LeafLine, Math.Max(1f, R * 0.08f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                g.DrawBezier(p, 0, 0, R * 0.02f, -R * 0.18f, R * 0.10f, -R * 0.28f, R * 0.06f, -R * 0.42f);
            }
            float tx = R * 0.06f, ty = -R * 0.42f;
            DrawLeaf(g, tx, ty, R, -38f);
            DrawLeaf(g, tx, ty, R, 38f);
            g.Restore(st);
        }

        static void DrawLeaf(Graphics g, float x, float y, float R, float angle)
        {
            GraphicsState st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angle);
            RectangleF lr = new RectangleF(-R * 0.13f, -R * 0.42f, R * 0.26f, R * 0.42f);
            using (SolidBrush b = new SolidBrush(LeafFill)) g.FillEllipse(b, lr);
            using (Pen p = new Pen(LeafLine, Math.Max(1f, R * 0.04f))) g.DrawEllipse(p, lr);
            g.Restore(st);
        }

        static void DrawEyes(Graphics g, float cx, float cy, float R, Mood mood, float blink, float lookX, float lookY, float time)
        {
            float ex = R * 0.36f, ey = cy - R * 0.12f;
            float w = R * 0.40f, h = R * 0.50f;
            using (Pen line = new Pen(Ui.Ink, Math.Max(1.2f, R * 0.08f)))
            {
                line.StartCap = LineCap.Round;
                line.EndCap = LineCap.Round;
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = cx + side * ex;
                    bool closedHappy = mood == Mood.Proud || (mood == Mood.Wink && side == 1);
                    bool closedCalm = mood == Mood.Sleepy || mood == Mood.Calm;
                    if (closedHappy)
                    {
                        g.DrawArc(line, x - w * 0.5f, ey - h * 0.05f, w, h * 0.55f, 200, 140);
                        continue;
                    }
                    if (closedCalm)
                    {
                        g.DrawArc(line, x - w * 0.5f, ey - h * 0.25f, w, h * 0.45f, 20, 140);
                        continue;
                    }
                    float hh = h * (mood == Mood.Working ? 0.78f : mood == Mood.Excited ? 1.08f : 1f);
                    float open = 1f - Math.Max(0f, Math.Min(1f, blink));
                    if (open < 0.18f)
                    {
                        g.DrawLine(line, x - w * 0.42f, ey + hh * 0.05f, x + w * 0.42f, ey + hh * 0.05f);
                        continue;
                    }
                    float eh = hh * open;
                    RectangleF er = new RectangleF(x - w / 2f, ey - eh / 2f, w, eh);
                    using (SolidBrush wb = new SolidBrush(Color.White)) g.FillEllipse(wb, er);
                    using (Pen ol = new Pen(Ui.Darken(Ui.Ink, 0f), Math.Max(1f, R * 0.035f))) g.DrawEllipse(ol, er);
                    float pr = R * 0.135f * Math.Min(1f, open + 0.25f);
                    float px = x + lookX * R * 0.07f;
                    float py = ey + lookY * R * 0.08f + R * 0.03f;
                    GraphicsState st = g.Save();
                    using (GraphicsPath clip = new GraphicsPath())
                    {
                        clip.AddEllipse(er);
                        g.SetClip(clip, CombineMode.Intersect);
                        using (SolidBrush pb = new SolidBrush(Ui.Ink)) g.FillEllipse(pb, px - pr, py - pr, pr * 2, pr * 2);
                        using (SolidBrush hb = new SolidBrush(Color.White))
                            g.FillEllipse(hb, px - pr * 0.55f, py - pr * 0.75f, pr * 0.55f, pr * 0.55f);
                    }
                    g.Restore(st);
                }

                // Augenbrauen
                if (mood == Mood.Hopeful)
                {
                    g.DrawArc(line, cx - ex - w * 0.45f, ey - h * 0.95f, w * 0.9f, h * 0.5f, 200, 120);
                    g.DrawArc(line, cx + ex - w * 0.45f, ey - h * 0.95f, w * 0.9f, h * 0.5f, 220, 120);
                }
                else if (mood == Mood.Working)
                {
                    g.DrawLine(line, cx - ex - w * 0.4f, ey - h * 0.62f, cx - ex + w * 0.35f, ey - h * 0.48f);
                    g.DrawLine(line, cx + ex + w * 0.4f, ey - h * 0.62f, cx + ex - w * 0.35f, ey - h * 0.48f);
                }
            }
        }

        static void DrawMouth(Graphics g, float cx, float cy, float R, Mood mood, float time)
        {
            float my = cy + R * 0.20f;
            using (Pen p = new Pen(Ui.Ink, Math.Max(1.2f, R * 0.075f)))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                switch (mood)
                {
                    case Mood.Excited:
                    case Mood.Proud:
                        {
                            RectangleF mr = new RectangleF(cx - R * 0.30f, my - R * 0.18f, R * 0.60f, R * 0.50f);
                            using (GraphicsPath gp = new GraphicsPath())
                            {
                                gp.AddPie(mr.X, mr.Y, mr.Width, mr.Height, 0, 180);
                                using (SolidBrush b = new SolidBrush(Mouth)) g.FillPath(b, gp);
                                GraphicsState st = g.Save();
                                g.SetClip(gp, CombineMode.Intersect);
                                using (SolidBrush b = new SolidBrush(Tongue))
                                    g.FillEllipse(b, cx - R * 0.16f, my + R * 0.12f, R * 0.32f, R * 0.22f);
                                g.Restore(st);
                            }
                            break;
                        }
                    case Mood.Hopeful:
                        using (SolidBrush b = new SolidBrush(Mouth))
                            g.FillEllipse(b, cx - R * 0.08f, my + R * 0.02f, R * 0.16f, R * 0.19f);
                        break;
                    case Mood.Sleepy:
                        g.DrawArc(p, cx - R * 0.10f, my, R * 0.20f, R * 0.12f, 20, 140);
                        break;
                    case Mood.Calm:
                        g.DrawArc(p, cx - R * 0.17f, my - R * 0.06f, R * 0.34f, R * 0.22f, 25, 130);
                        break;
                    case Mood.Working:
                        g.DrawArc(p, cx - R * 0.20f, my - R * 0.08f, R * 0.40f, R * 0.24f, 30, 115);
                        break;
                    default:
                        g.DrawArc(p, cx - R * 0.25f, my - R * 0.14f, R * 0.50f, R * 0.36f, 20, 140);
                        break;
                }
            }
        }

        static void DrawSparkles(Graphics g, float cx, float cy, float R, float time)
        {
            float[,] pos = { { -1.45f, -1.05f }, { 1.40f, -1.20f }, { 1.55f, 0.15f }, { -1.55f, 0.05f } };
            using (SolidBrush b = new SolidBrush(Color.FromArgb(245, 190, 30)))
            {
                for (int i = 0; i < 4; i++)
                {
                    float tw = 0.55f + 0.45f * (float)Math.Sin(time * 4 + i * 1.7);
                    float s = R * 0.16f * tw;
                    float x = cx + pos[i, 0] * R, y = cy + pos[i, 1] * R;
                    g.FillPolygon(b, new PointF[] {
                        new PointF(x, y - s * 1.6f), new PointF(x + s * 0.4f, y - s * 0.4f), new PointF(x + s * 1.6f, y),
                        new PointF(x + s * 0.4f, y + s * 0.4f), new PointF(x, y + s * 1.6f), new PointF(x - s * 0.4f, y + s * 0.4f),
                        new PointF(x - s * 1.6f, y), new PointF(x - s * 0.4f, y - s * 0.4f) });
                }
            }
        }

        static void DrawZzz(Graphics g, float cx, float cy, float R, float time)
        {
            float f = (time * 0.6f) % 1f;
            using (Font fnt = new Font("Segoe UI", Math.Max(5f, R * 0.30f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(200 * (1 - f * 0.6f)), Ui.Muted)))
            {
                g.DrawString("z", fnt, b, cx + R * 0.85f, cy - R * 1.05f - f * R * 0.3f);
                using (Font big = new Font("Segoe UI", Math.Max(6f, R * 0.42f), FontStyle.Bold, GraphicsUnit.Pixel))
                    g.DrawString("Z", big, b, cx + R * 1.10f, cy - R * 1.45f - f * R * 0.3f);
            }
        }

        /// <summary>Vereinfachtes Gesicht für das Infobereich-Symbol (16–32 px).</summary>
        public static void Face(Graphics g, RectangleF r, Color body, Mood mood)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float W = r.Width;
            float R = W * 0.44f;
            float cx = r.X + W / 2f, cy = r.Y + r.Height / 2f + W * 0.04f;
            Color dark = Ui.Darken(body, 0.35f);
            if (W >= 24)
            {
                using (Pen p = new Pen(Color.FromArgb(64, 140, 70), Math.Max(1f, W * 0.06f)))
                    g.DrawLine(p, cx, cy - R * 0.9f, cx + W * 0.03f, cy - R * 1.08f);
            }
            using (LinearGradientBrush lg = new LinearGradientBrush(new RectangleF(cx - R, cy - R - 1, R * 2, R * 2 + 2), Ui.Lighten(body, 0.3f), body, 90f))
                g.FillEllipse(lg, cx - R, cy - R * 0.95f, R * 2, R * 1.9f);
            using (Pen p = new Pen(dark, Math.Max(1f, W * 0.05f)))
                g.DrawEllipse(p, cx - R, cy - R * 0.95f, R * 2, R * 1.9f);
            float ex = R * 0.40f, ey = cy - R * 0.12f;
            using (Pen p = new Pen(Ui.Ink, Math.Max(1.1f, W * 0.075f)))
            using (SolidBrush ib = new SolidBrush(Ui.Ink))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = cx + s * ex;
                    if (mood == Mood.Sleepy || mood == Mood.Calm)
                        g.DrawArc(p, x - R * 0.20f, ey - R * 0.18f, R * 0.40f, R * 0.28f, 20, 140);
                    else if (mood == Mood.Proud)
                        g.DrawArc(p, x - R * 0.20f, ey - R * 0.05f, R * 0.40f, R * 0.32f, 200, 140);
                    else
                    {
                        float er = Math.Max(1.2f, R * 0.16f);
                        if (W >= 32)
                        {
                            using (SolidBrush wb = new SolidBrush(Color.White))
                                g.FillEllipse(wb, x - R * 0.2f, ey - R * 0.25f, R * 0.4f, R * 0.5f);
                        }
                        g.FillEllipse(ib, x - er, ey - er + R * 0.04f, er * 2, er * 2);
                    }
                }
                g.DrawArc(p, cx - R * 0.30f, cy + R * 0.05f, R * 0.60f, R * 0.42f, 20, 140);
            }
        }

        public static Bitmap FaceBitmap(int size, Color body, Mood mood)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Face(g, new RectangleF(0.5f, 0.5f, size - 1f, size - 1f), body, mood);
            }
            return bmp;
        }

        public static Bitmap FullBitmap(int size, Color body, Mood mood)
        {
            Bitmap bmp = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                Draw(g, new RectangleF(0, size * 0.02f, size, size * 1.02f), body, mood, 0.4f, 0f, 0f, 0f, 0f);
            }
            return bmp;
        }
    }
}
