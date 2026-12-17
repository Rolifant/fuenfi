using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Fuenfi
{
    /// <summary>
    /// „Fels in der Brandung“: Punkt fixieren, Bauch-Beine-Po anspannen, loslassen.
    /// Lautlos (auch im Meeting nutzbar), Esc beendet.
    /// </summary>
    class AnchorForm : Form
    {
        class Phase
        {
            public string Head, Sub;
            public float Sec;
            public int Kind;   // 0 fixieren, 1 anspannen, 2 lösen, 3 fertig
            public Phase(string h, string s, float sec, int kind) { Head = h; Sub = s; Sec = sec; Kind = kind; }
        }

        readonly Phase[] phases;
        int idx;
        float phaseT, time;
        readonly Timer timer;
        readonly int W, H;
        readonly Font fHead, fSub, fCount, fHint;
        readonly PillButton bStop;
        DateTime last = DateTime.Now;
        readonly Color teal = Color.FromArgb(70, 200, 185);
        readonly Color warm = Color.FromArgb(255, 170, 90);

        public AnchorForm(int rounds)
        {
            System.Collections.Generic.List<Phase> list = new System.Collections.Generic.List<Phase>();
            list.Add(new Phase("Such dir einen Punkt.", "Hier den Punkt anschauen – oder einen im Raum.", 3.5f, 0));
            for (int i = 0; i < rounds; i++)
            {
                list.Add(new Phase("Anspannen: Bauch, Beine, Po.", i == 0 ? "Fest! Sitzend oder stehend – sieht keiner." : "Noch einmal. Spür den Druck.", 7f, 1));
                list.Add(new Phase("Loslassen.", "Langsam ausatmen. Schultern sinken lassen.", 5f, 2));
            }
            list.Add(new Phase("Fels bleibt Fels.", "Weiter geht's – in deinem Tempo.", 2.8f, 3));
            phases = list.ToArray();

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            BackColor = Ui.Navy;
            DoubleBuffered = true;
            KeyPreview = true;
            Text = "Fünfi – Fels in der Brandung";
            W = Ui.Px(460);
            H = Ui.Px(300);
            ClientSize = new Size(W, H);
            fHead = Ui.F(16f, FontStyle.Bold);
            fSub = Ui.F(9.5f, FontStyle.Regular);
            fCount = Ui.F(11f, FontStyle.Bold);
            fHint = Ui.F(8f, FontStyle.Regular);

            bStop = new PillButton("Beenden");
            bStop.Quiet = true;
            bStop.Accent = teal;
            bStop.Back = Ui.Navy;
            bStop.FitWidth();
            bStop.Location = new Point(W - bStop.Width - Ui.Px(14), H - bStop.Height - Ui.Px(12));
            bStop.Click += delegate { Close(); };
            Controls.Add(bStop);

            timer = new Timer();
            timer.Interval = 33;
            timer.Tick += OnTick;
            MouseDown += delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Native.DragWindow(Handle); };
        }

        public void ShowAnchor()
        {
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.Left + (wa.Width - W) / 2, wa.Top + (wa.Height - H) / 2);
            Show();
            Activate();
            last = DateTime.Now;
            timer.Start();
        }

        public void Simulate(int phaseIndex, float t)
        {
            idx = Math.Min(phaseIndex, phases.Length - 1);
            phaseT = t;
            time = t;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, W, H), Ui.Pf(18))) Region = new Region(p);
        }

        void OnTick(object s, EventArgs e)
        {
            DateTime now = DateTime.Now;
            float dt = (float)(now - last).TotalSeconds;
            last = now;
            if (dt < 0 || dt > 1) dt = 0.033f;
            time += dt;
            phaseT += dt;
            if (phaseT >= phases[idx].Sec)
            {
                if (idx >= phases.Length - 1)
                {
                    Close();
                    return;
                }
                idx++;
                phaseT = 0;
            }
            Invalidate();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Navy);
            Phase p = phases[idx];
            float frac = Math.Min(1f, phaseT / p.Sec);

            // weicher Hintergrundkreis
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(-W * 0.2f, -H * 0.6f, W * 1.4f, H * 1.5f);
                using (PathGradientBrush pb = new PathGradientBrush(gp))
                {
                    pb.CenterColor = Color.FromArgb(40, 58, 86);
                    pb.SurroundColors = new Color[] { Ui.Navy };
                    g.FillPath(pb, gp);
                }
            }

            // Fixierpunkt
            float cx = W / 2f, cy = Ui.Pf(92);
            Color col = p.Kind == 1 ? warm : teal;
            float r = Ui.Pf(10);
            if (p.Kind == 0) r = Ui.Pf(9) + (float)Math.Sin(time * 3) * Ui.Pf(1.5f);
            else if (p.Kind == 1) r = Ui.Pf(10) + Ui.Pf(7) * Math.Min(1f, frac * 3f);
            else if (p.Kind == 2) r = Ui.Pf(17) - Ui.Pf(8) * frac;
            else r = Ui.Pf(9);
            for (int i = 3; i >= 1; i--)
            {
                using (SolidBrush halo = new SolidBrush(Ui.Alpha(col, 18 * i)))
                {
                    float hr = r + Ui.Pf(8) * (4 - i);
                    g.FillEllipse(halo, cx - hr, cy - hr, hr * 2, hr * 2);
                }
            }
            using (SolidBrush b = new SolidBrush(col)) g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2);

            // Fortschrittsring der Phase
            if (p.Kind == 1 || p.Kind == 2)
            {
                float rr = Ui.Pf(42);
                using (Pen track = new Pen(Ui.Alpha(Color.White, 25), Ui.Pf(4))) g.DrawEllipse(track, cx - rr, cy - rr, rr * 2, rr * 2);
                using (Pen pen = new Pen(col, Ui.Pf(4)))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, cx - rr, cy - rr, rr * 2, rr * 2, -90, 360f * (1f - frac));
                }
                int left = (int)Math.Ceiling(p.Sec - phaseT);
                Ui.Text(g, left.ToString(), fCount, Ui.Alpha(Color.White, 200), new RectangleF(cx + rr + Ui.Pf(8), cy - Ui.Pf(12), Ui.Pf(40), Ui.Pf(24)), StringAlignment.Near, StringAlignment.Center, false);
            }

            Ui.Text(g, p.Head, fHead, Color.White, new RectangleF(Ui.Pf(20), Ui.Pf(152), W - Ui.Pf(40), Ui.Pf(36)), StringAlignment.Center, StringAlignment.Center, false);
            Ui.Text(g, p.Sub, fSub, Color.FromArgb(178, 190, 212), new RectangleF(Ui.Pf(30), Ui.Pf(190), W - Ui.Pf(60), Ui.Pf(40)), StringAlignment.Center, StringAlignment.Near, true);

            // Runden-Punkte
            int rounds = (phases.Length - 2) / 2;
            int done = 0;
            for (int j = 0; j < idx; j++) if (phases[j].Kind == 2) done++;
            float dotsW = rounds * Ui.Pf(14);
            for (int i = 0; i < rounds; i++)
            {
                float dx = cx - dotsW / 2f + i * Ui.Pf(14) + Ui.Pf(3);
                using (SolidBrush b = new SolidBrush(i < done ? teal : Ui.Alpha(Color.White, 45)))
                    g.FillEllipse(b, dx, Ui.Pf(240), Ui.Pf(8), Ui.Pf(8));
            }
            Ui.Text(g, "Fels in der Brandung · Esc beendet", fHint, Color.FromArgb(120, 135, 160), new RectangleF(Ui.Pf(16), H - Ui.Pf(38), W * 0.6f, Ui.Pf(28)), StringAlignment.Near, StringAlignment.Center, false);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            base.OnFormClosed(e);
        }
    }
}
