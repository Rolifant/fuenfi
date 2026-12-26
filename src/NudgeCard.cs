using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Fuenfi
{
    /// <summary>
    /// Der Anstupser: kleine Karte unten rechts. Nimmt keinen Fokus, schiebt sich sanft herein,
    /// verschwindet nach ein paar Minuten von selbst – ohne Vorwurf.
    /// Aktionen: start, dice, micro, pick, later15, later60, today, close, ignored, try, settings, ok
    /// </summary>
    class NudgeCard : Form
    {
        public event Action<string> Act;
        public readonly NudgeRequest Request;
        MenuItem item;
        readonly Color accent;
        Mood mood;
        readonly string headline, subline, footer, welcomeText;
        readonly bool welcome;
        readonly Settings cfg;

        readonly PillButton bStart, bDice, bMicro, bLater;   // bLater sitzt klein in der Fußzeile
        readonly Timer timer;
        readonly Random rnd = new Random();
        float time, blinkT = -1f, nextBlink = 2.5f, wobbleT = -1f, bounceStart;
        Point target;
        int startY;
        float slide;
        bool fading, wobbled, raisedEnd;
        float shuffleUntil = -1f;
        List<MenuItem> shuffleDecoys;
        int shuffleIdx;
        DateTime shownAt;
        bool hovered;
        DateTime lastHover = DateTime.MinValue;

        public int AutoHideSec = 240;
        public int WobbleSec = 90;

        readonly int W, H, leftW, x0, cw;
        Rectangle closeRect, suggestRect, mascotRect;
        readonly Font fHead, fSub, fChip, fTask, fStep, fFoot, fWelcome;

        const int WS_EX_TOPMOST = 0x8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;

        public NudgeCard(NudgeRequest req, MenuItem it, Color acc, Mood m, string head, string sub, string foot, string welcomeBody, Settings settings)
        {
            Request = req;
            item = it;
            accent = acc;
            mood = m;
            headline = head;
            subline = sub;
            footer = foot;
            welcomeText = welcomeBody;
            welcome = welcomeBody != null;
            cfg = settings;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Ui.Cream;
            DoubleBuffered = true;
            Text = "Fünfi";

            W = Ui.Px(460);
            H = Ui.Px(welcome ? 276 : 256);
            leftW = Ui.Px(116);
            x0 = leftW + Ui.Px(16);
            cw = W - x0 - Ui.Px(16);
            ClientSize = new Size(W, H);

            fHead = Ui.F(12.5f, FontStyle.Bold);
            fSub = Ui.F(9f, FontStyle.Regular);
            fChip = Ui.F(7.5f, FontStyle.Bold);
            fTask = Ui.Semi(10.5f);
            fStep = Ui.F(8.5f, FontStyle.Regular);
            fFoot = Ui.F(7.75f, FontStyle.Regular);
            fWelcome = Ui.F(9.25f, FontStyle.Regular);

            closeRect = new Rectangle(W - Ui.Px(30), Ui.Px(8), Ui.Px(22), Ui.Px(22));
            suggestRect = new Rectangle(x0, Ui.Px(86), cw, Ui.Px(welcome ? 114 : 94));
            mascotRect = new Rectangle(0, 0, leftW, H);

            if (welcome)
            {
                bStart = MakeButton("Ausprobieren", true, false, Glyph.Play, "try");
                bDice = MakeButton("Einstellungen", false, false, Glyph.None, "settings");
                bLater = MakeButton("Alles klar", false, true, Glyph.Check, "ok");
            }
            else
            {
                bool restless = req.Reason == Reason.Restless;
                bStart = MakeButton(StartLabel(), true, false, Glyph.Play, "start");
                bDice = MakeButton("Würfeln", false, false, Glyph.Dice, "dice");
                bMicro = MakeButton(restless ? "Fels" : "Nur " + cfg.MicroSec + " Sek.", false, false, restless ? Glyph.Rock : Glyph.None, "micro");
                bLater = MakeButton("Später", false, true, Glyph.Chevron, "later");
            }
            LayoutButtons();

            timer = new Timer();
            timer.Interval = 40;
            timer.Tick += OnAnim;
        }

        PillButton MakeButton(string text, bool filled, bool quiet, Glyph g, string action)
        {
            PillButton b = new PillButton(text);
            b.Accent = accent;
            b.Filled = filled;
            b.Quiet = quiet;
            b.Icon = g;
            b.Back = Ui.Cream;
            b.FitWidth();
            b.Click += delegate
            {
                if (action == "later") ShowLaterMenu(b);
                else Raise(action);
            };
            Controls.Add(b);
            return b;
        }

        string StartLabel()
        {
            if (item == null) return "Los";
            int s = item.DurationSec(cfg);
            if (s % 60 == 0) return "Los: " + (s / 60) + " Min.";
            if (s < 120) return "Los: " + s + " Sek.";
            return "Los: " + (s / 60) + ":" + (s % 60).ToString("00") + " Min.";
        }

        PillButton[] RowButtons()
        {
            return bMicro == null ? new PillButton[] { bStart, bDice } : new PillButton[] { bStart, bDice, bMicro };
        }

        void LayoutButtons()
        {
            // Fußzeilen-Knopf (Später / Alles klar) klein rechts unten
            bLater.Font = Ui.Semi(8.5f);
            bLater.Height = Ui.Px(24);
            bLater.FitWidth();
            bLater.Location = new Point(W - Ui.Px(12) - bLater.Width, H - Ui.Px(30));

            int y = suggestRect.Bottom + Ui.Px(12);
            int gap = Ui.Px(6);
            int total = 0;
            foreach (PillButton b in RowButtons()) { b.Font = Ui.Semi(9.5f); b.FitWidth(); total += b.Width; }
            int count = RowButtons().Length;
            if (total + gap * (count - 1) > cw)
            {
                // Zu breit (große Schrift, lange Texte): kleinere Schrift, dann engere Abstände
                total = 0;
                foreach (PillButton b in RowButtons()) { b.Font = Ui.Semi(8.5f); b.FitWidth(); total += b.Width; }
                gap = Math.Max(Ui.Px(2), Math.Min(Ui.Px(6), (cw - total) / Math.Max(1, count - 1)));
            }
            int x = x0;
            foreach (PillButton b in RowButtons())
            {
                b.Location = new Point(x, y);
                x += b.Width + gap;
            }
        }

        void ShowLaterMenu(Control anchor)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            m.Items.Add("In 15 Minuten", null, delegate { Raise("later15"); });
            m.Items.Add("In einer Stunde", null, delegate { Raise("later60"); });
            m.Items.Add("Heute nicht mehr", null, delegate { Raise("today"); });
            m.Show(anchor, new Point(0, anchor.Height));
        }

        void Raise(string a)
        {
            if (a == "ignored")
            {
                if (raisedEnd) return;
                raisedEnd = true;
            }
            if (Act != null) Act(a);
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, W, H), Ui.Pf(16)))
                Region = new Region(p);
        }

        public void ShowCard()
        {
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            target = new Point(wa.Right - W - Ui.Px(16), wa.Bottom - H - Ui.Px(16));
            startY = wa.Bottom + Ui.Px(8);
            Location = new Point(target.X, startY);
            shownAt = DateTime.Now;
            Show();
            timer.Start();
        }

        /// <summary>Für Bildschirmfotos/Test: Endzustand ohne Animation.</summary>
        public void PrepareStill(float t)
        {
            time = t;
            slide = 1f;
            bounceStart = -10f;
        }

        public MenuItem Item
        {
            get { return item; }
        }

        public void SetItem(MenuItem it)
        {
            item = it;
            if (bStart != null && !welcome)
            {
                bStart.Text = StartLabel();
                bStart.FitWidth();
                LayoutButtons();
            }
            bounceStart = time;
            Invalidate();
        }

        /// <summary>Würfel-Effekt: kurz durch zufällige Ideen blättern, dann die neue zeigen.</summary>
        public void ShuffleTo(MenuItem final, List<MenuItem> decoys)
        {
            shuffleDecoys = decoys;
            shuffleIdx = 0;
            shuffleUntil = time + 0.55f;
            item = final;
            mood = Mood.Excited;
            if (bStart != null)
            {
                bStart.Text = StartLabel();
                bStart.FitWidth();
                LayoutButtons();
            }
        }

        void OnAnim(object sender, EventArgs e)
        {
            float dt = timer.Interval / 1000f;
            time += dt;

            if (slide < 1f)
            {
                slide = Math.Min(1f, slide + dt / 0.35f);
                float ease = 1f - (float)Math.Pow(1f - slide, 3);
                Location = new Point(target.X, (int)(startY + (target.Y - startY) * ease));
            }

            if (time >= nextBlink && blinkT < 0)
            {
                blinkT = 0f;
                nextBlink = time + 2.2f + (float)rnd.NextDouble() * 4f;
            }
            if (blinkT >= 0)
            {
                blinkT += dt;
                if (blinkT > 0.2f) blinkT = -1f;
            }

            bool nowHover = Bounds.Contains(Cursor.Position);
            if (nowHover) lastHover = DateTime.Now;
            if (nowHover != hovered)
            {
                hovered = nowHover;
                if (hovered && fading)
                {
                    fading = false;
                    Opacity = 1.0;
                }
            }

            double age = (DateTime.Now - shownAt).TotalSeconds;
            double sinceHover = (DateTime.Now - lastHover).TotalSeconds;
            if (!wobbled && age > WobbleSec && sinceHover > 20)
            {
                wobbled = true;
                wobbleT = 0f;
                mood = Mood.Hopeful;
                Invalidate();
            }
            if (wobbleT >= 0)
            {
                wobbleT += dt;
                if (wobbleT > 1.1f) wobbleT = -1f;
            }
            if (!fading && age > AutoHideSec && sinceHover > 20) fading = true;
            if (fading)
            {
                Opacity = Math.Max(0, Opacity - 0.04);
                if (Opacity <= 0.01)
                {
                    timer.Stop();
                    Raise("ignored");
                    return;
                }
            }

            if (shuffleUntil > 0)
            {
                if (time < shuffleUntil)
                {
                    shuffleIdx++;
                    Invalidate(suggestRect);
                }
                else
                {
                    shuffleUntil = -1f;
                    bounceStart = time;
                    Invalidate();
                }
            }
            Invalidate(mascotRect);
        }

        float Bob()
        {
            float since = time - bounceStart;
            float hop = since < 1.6f ? -Math.Abs((float)Math.Sin(since * 6.5f)) * Ui.Pf(9) * (1f - since / 1.6f) : 0f;
            return hop + (float)Math.Sin(time * 2.1f) * Ui.Pf(1.2f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Cream);

            // Linke Fläche mit Fünfi
            using (SolidBrush b = new SolidBrush(Ui.Lighten(accent, 0.80f))) g.FillRectangle(b, 0, 0, leftW, H);
            using (SolidBrush b = new SolidBrush(Ui.Alpha(Color.White, 90)))
            {
                g.FillEllipse(b, -Ui.Pf(30), H - Ui.Pf(70), Ui.Pf(110), Ui.Pf(110));
                g.FillEllipse(b, leftW - Ui.Pf(40), -Ui.Pf(30), Ui.Pf(70), Ui.Pf(70));
            }
            float blink = blinkT < 0 ? 0f : (float)Math.Sin(blinkT / 0.2f * Math.PI);
            Point c = PointToClient(Cursor.Position);
            float lx = Math.Max(-1f, Math.Min(1f, (c.X - leftW / 2f) / Ui.Pf(200)));
            float ly = Math.Max(-1f, Math.Min(1f, (c.Y - H / 2f) / Ui.Pf(200)));
            GraphicsState st = g.Save();
            if (wobbleT >= 0)
            {
                float wob = (float)Math.Sin(wobbleT * 28) * Ui.Pf(5) * (1f - wobbleT / 1.1f);
                g.TranslateTransform(wob, 0);
            }
            Mascot.Draw(g, new RectangleF(Ui.Pf(8), Ui.Pf(30), leftW - Ui.Pf(16), H - Ui.Pf(64)), accent, mood, time, blink, Bob(), lx, ly);
            g.Restore(st);
            Ui.Text(g, "Fünfi", Ui.F(8f, FontStyle.Bold), Ui.Darken(accent, 0.3f),
                new RectangleF(0, H - Ui.Pf(30), leftW, Ui.Pf(20)), StringAlignment.Center, StringAlignment.Center, false);

            // Texte rechts
            Ui.Text(g, headline, fHead, Ui.Ink, new RectangleF(x0, Ui.Pf(14), cw - Ui.Pf(20), Ui.Pf(48)), StringAlignment.Near, StringAlignment.Center, true);
            Ui.Text(g, subline, fSub, Ui.Muted, new RectangleF(x0, Ui.Pf(62), cw, Ui.Pf(20)), StringAlignment.Near, StringAlignment.Near, false);

            // Vorschlag
            RectangleF sr = suggestRect;
            using (GraphicsPath p = Ui.Round(new RectangleF(sr.X, sr.Y, sr.Width - 1, sr.Height - 1), Ui.Pf(12)))
            {
                using (SolidBrush b = new SolidBrush(Color.White)) g.FillPath(b, p);
                using (Pen pen = new Pen(Ui.Line, Math.Max(1f, Ui.Pf(1f)))) g.DrawPath(pen, p);
            }
            if (welcome)
            {
                Ui.Text(g, welcomeText, fWelcome, Ui.Ink, new RectangleF(sr.X + Ui.Pf(12), sr.Y + Ui.Pf(8), sr.Width - Ui.Pf(24), sr.Height - Ui.Pf(14)),
                    StringAlignment.Near, StringAlignment.Near, true);
            }
            else if (item != null)
            {
                MenuItem shown = item;
                if (shuffleUntil > 0 && shuffleDecoys != null && shuffleDecoys.Count > 0)
                    shown = shuffleDecoys[shuffleIdx % shuffleDecoys.Count];
                Color cc = Ui.CategoryColor(shown.Category);
                string chip = shown.Category.ToUpperInvariant();
                SizeF cs = g.MeasureString(chip, fChip);
                RectangleF chipR = new RectangleF(sr.X + Ui.Pf(10), sr.Y + Ui.Pf(9), cs.Width + Ui.Pf(12), Ui.Pf(17));
                using (GraphicsPath p = Ui.Round(chipR, chipR.Height / 2f))
                using (SolidBrush b = new SolidBrush(Ui.Lighten(cc, 0.84f)))
                    g.FillPath(b, p);
                Ui.Text(g, chip, fChip, Ui.Darken(cc, 0.2f), chipR, StringAlignment.Center, StringAlignment.Center, false);

                Ui.Text(g, "andere", fStep, Ui.Muted, new RectangleF(sr.Right - Ui.Pf(74), sr.Y + Ui.Pf(8), Ui.Pf(48), Ui.Pf(18)), StringAlignment.Far, StringAlignment.Center, false);
                Ui.DrawGlyph(g, Glyph.Chevron, new RectangleF(sr.Right - Ui.Pf(24), sr.Y + Ui.Pf(11), Ui.Pf(12), Ui.Pf(12)), Ui.Muted);

                Ui.Text(g, shown.Text, fTask, Ui.Ink, new RectangleF(sr.X + Ui.Pf(10), sr.Y + Ui.Pf(29), sr.Width - Ui.Pf(20), Ui.Pf(42)),
                    StringAlignment.Near, StringAlignment.Near, true);
                int nSteps = shown.Steps.Length;
                string step = nSteps > 1 ? shown.StepTitles(" · ") : shown.StepDisplay;
                string tl = shown.TrainingLine;
                if (tl.Length > 0)
                {
                    Ui.Text(g, tl, fStep, Ui.Darken(cc, 0.15f), new RectangleF(sr.X + Ui.Pf(10), sr.Bottom - Ui.Pf(22), sr.Width - Ui.Pf(20), Ui.Pf(18)),
                        StringAlignment.Near, StringAlignment.Center, false);
                }
                else if (!string.IsNullOrEmpty(step))
                {
                    string prefix = nSteps > 1 ? nSteps + " Schritte: " : "Erster Mini-Schritt: ";
                    Ui.Text(g, prefix + step, fStep, Ui.Muted, new RectangleF(sr.X + Ui.Pf(10), sr.Bottom - Ui.Pf(22), sr.Width - Ui.Pf(20), Ui.Pf(18)),
                        StringAlignment.Near, StringAlignment.Center, false);
                }
            }

            // Fußzeile
            Ui.Text(g, footer, fFoot, Ui.Muted, new RectangleF(x0, H - Ui.Pf(27), Math.Max(10, bLater.Left - x0 - Ui.Pf(6)), Ui.Pf(18)), StringAlignment.Near, StringAlignment.Center, false);

            // Schließen
            Ui.DrawGlyph(g, Glyph.Close, new RectangleF(closeRect.X + Ui.Pf(5), closeRect.Y + Ui.Pf(5), Ui.Pf(12), Ui.Pf(12)), Ui.Muted);

            // Rand
            using (GraphicsPath p = Ui.Round(new RectangleF(0.5f, 0.5f, W - 1.5f, H - 1.5f), Ui.Pf(16)))
            using (Pen pen = new Pen(Ui.Lighten(accent, 0.35f), Math.Max(1f, Ui.Pf(1.2f))))
                g.DrawPath(pen, p);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool clickable = closeRect.Contains(e.Location) || (!welcome && suggestRect.Contains(e.Location));
            Cursor = clickable ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;
            if (closeRect.Contains(e.Location)) Raise(welcome ? "ok" : "close");
            else if (!welcome && suggestRect.Contains(e.Location)) Raise("pick");
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            base.OnFormClosed(e);
        }
    }
}
