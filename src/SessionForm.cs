using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Fuenfi
{
    /// <summary>
    /// Die 5 Minuten: Ring-Countdown, Gong am Ende (hörbar auch aus der Küche),
    /// optional angesagte Teilschritte und ein Lesezeichen für die Rückkehr an den PC.
    /// Outcome: geschafft, verlängert, ohne Uhr, abgebrochen
    /// </summary>
    class SessionForm : Form
    {
        public event Action<string, int> Outcome;

        /// <summary>Training: (geschaffte Sätze, geplante Sätze, Bewertung) → Rückmeldung für die Anzeige (oder null).</summary>
        public Func<int, int, string, string> TrainingDone;

        readonly MenuItem item;
        readonly Color accent;
        readonly Settings cfg;
        List<StepInfo> plan;
        readonly int anlaufNr;
        readonly Random rnd = new Random();

        int total;
        double elapsed;          // Sekunden in der aktuellen Phase
        double reportedUpTo;     // bereits gemeldete Sekunden
        bool paused, countUp, ended, away, welcomedBack, earlyDone;
        int stepIdx = -1;
        readonly bool isTraining;   // Idee mit Regeln: am Ende kein „Nochmal“
        readonly int holdPlanned;   // Halte-Sätze in der Runde
        bool askRating, trainingReported;
        string trainingFeedback;
        int lastCue = -1;

        // Takt
        readonly Beat singleBeat;
        int beatStep = -2;          // Schritt, zu dem der laufende Takt gehört (-1 = ganze Session)
        double beatStart = -1;      // Sessionzeit, ab der der Takt zählt
        int beatRep = -1, beatPhase = -1;
        string beatWord = "";
        bool beatDone;
        DateTime last = DateTime.Now, endedAt;
        float time, blinkT = -1f, nextBlink = 2f;
        Mood mood = Mood.Working;
        string endHead = "", endSub = "", backLine = "";

        readonly TextBox tbMark;
        readonly PillButton bPause, bDone, bCancel, bBack, bPlus, bFree, bEasy, bOk, bHard;
        readonly Timer timer;
        readonly int W, H;
        readonly Font fCat, fTitle, fTime, fSmall, fStep, fStepB, fEndHead, fEnd, fStepTitle, fInstr, fBeat;
        RectangleF ringBox;
        Rectangle closeRect;

        public double ExternalIdleSec = 0;

        public SessionForm(MenuItem it, Color acc, int seconds, Settings s, int anlaufNummer)
        {
            item = it;
            accent = acc;
            cfg = s;
            total = Math.Max(10, seconds);
            plan = it.StepPlan(s);
            anlaufNr = anlaufNummer;
            isTraining = it.HasRhythm || it.HasHold;
            singleBeat = plan.Count > 1 ? null : it.SingleBeat;
            foreach (StepInfo st in plan) if (st.IsHold) holdPlanned++;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            TopMost = it.IsMicro;      // 30 Sekunden: immer sichtbar; 5 Minuten: normales Fenster, kommt am Ende nach vorn
            BackColor = Ui.Cream;
            DoubleBuffered = true;
            KeyPreview = true;
            Text = "Fünfi – " + TextUtil.Clip(it.Text, 40);
            W = Ui.Px(460);
            H = Ui.Px(376);
            ClientSize = new Size(W, H);

            fCat = Ui.F(7.75f, FontStyle.Bold);
            fTitle = Ui.F(11.5f, FontStyle.Bold);
            fTime = Ui.F(24f, FontStyle.Bold);
            fSmall = Ui.F(8.25f, FontStyle.Regular);
            fStep = Ui.F(8.75f, FontStyle.Regular);
            fStepB = Ui.F(8.75f, FontStyle.Bold);
            fEndHead = Ui.F(15f, FontStyle.Bold);
            fEnd = Ui.F(9f, FontStyle.Regular);
            fStepTitle = Ui.F(10.5f, FontStyle.Bold);
            fInstr = Ui.F(9f, FontStyle.Regular);
            fBeat = Ui.F(14f, FontStyle.Bold);

            ringBox = new RectangleF(Ui.Pf(24), Ui.Pf(92), Ui.Pf(150), Ui.Pf(150));
            closeRect = new Rectangle(W - Ui.Px(32), Ui.Px(10), Ui.Px(22), Ui.Px(22));

            tbMark = new TextBox();
            tbMark.Font = Ui.F(9f, FontStyle.Regular);
            tbMark.BorderStyle = BorderStyle.FixedSingle;
            tbMark.Location = new Point(Ui.Px(20), Ui.Px(282));
            tbMark.Width = W - Ui.Px(40);
            Controls.Add(tbMark);

            bPause = Btn("Pause", false, false, Glyph.Pause);
            bDone = Btn("Fertig", true, false, Glyph.Check);
            bCancel = Btn("Abbrechen", false, true, Glyph.None);
            bBack = Btn("Zurück an den PC", true, false, Glyph.Back);
            bPlus = Btn(plan.Count > 1 ? "Nochmal" : "+" + cfg.SessionMin + " Min.", false, false, Glyph.Plus);
            bFree = Btn("Ohne Uhr weiter", false, true, Glyph.None);
            bEasy = Btn("Leicht", false, false, Glyph.None);
            bOk = Btn("Passt", true, false, Glyph.Check);
            bHard = Btn("Hart", false, false, Glyph.None);
            bEasy.Click += delegate { Rate("leicht"); };
            bOk.Click += delegate { Rate("passt"); };
            bHard.Click += delegate { Rate("hart"); };

            bPause.Click += delegate { TogglePause(); };
            bDone.Click += delegate { FinishNow(); };
            bCancel.Click += delegate { Cancel(); };
            bBack.Click += delegate { Close(); };
            bPlus.Click += delegate { Extend(); };
            bFree.Click += delegate { FreeRun(); };

            ShowButtons(false);

            timer = new Timer();
            timer.Interval = 80;
            timer.Tick += OnTick;
            MouseDown += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && !closeRect.Contains(e.Location)) Native.DragWindow(Handle);
            };
        }

        PillButton Btn(string text, bool filled, bool quiet, Glyph g)
        {
            PillButton b = new PillButton(text);
            b.Accent = accent;
            b.Filled = filled;
            b.Quiet = quiet;
            b.Icon = g;
            b.FitWidth();
            Controls.Add(b);
            return b;
        }

        void ShowButtons(bool end)
        {
            PillButton[] all = { bDone, bPause, bCancel, bBack, bPlus, bFree, bEasy, bOk, bHard };
            PillButton[] row;
            if (!end) row = new PillButton[] { bDone, bPause, bCancel };
            else if (askRating) row = new PillButton[] { bEasy, bOk, bHard };
            else if (isTraining) row = new PillButton[] { bBack };
            else row = new PillButton[] { bBack, bPlus, bFree };
            foreach (PillButton b in all) b.Visible = Array.IndexOf(row, b) >= 0;
            int y = H - Ui.Px(50);
            int x = Ui.Px(20);
            foreach (PillButton b in row)
            {
                b.Location = new Point(x, y);
                x += b.Width + Ui.Px(8);
            }
            tbMark.Visible = !end;
        }

        public void ShowSession()
        {
            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(wa.Right - W - Ui.Px(16), wa.Bottom - H - Ui.Px(16));
            Show();
            last = DateTime.Now;
            timer.Start();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetCue(tbMark.Handle, "Wo warst du am PC gerade? (optional)");
            using (GraphicsPath p = Ui.Round(new RectangleF(0, 0, W, H), Ui.Pf(16))) Region = new Region(p);
        }

        /// <summary>Für Bildschirmfotos/Test.</summary>
        public void Simulate(double seconds, bool end, bool wasAway, string bookmark)
        {
            tbMark.Text = bookmark ?? "";
            elapsed = seconds;
            time = 1.3f;
            UpdateStep(false);
            if (end) EnterEnd(false);
            if (wasAway)
            {
                away = true;
                ExternalIdleSec = 0;
                CheckReturn();
            }
        }

        /// <summary>Für Bildschirmfotos/Test: Takt zum Zeitpunkt „seconds“ (Ansage des Schritts als beendet angenommen).</summary>
        public void SimulateBeat(double seconds)
        {
            time = 1.3f;
            elapsed = seconds;
            UpdateStep(false);
            double s0 = plan.Count > 1 && stepIdx >= 0 ? plan[stepIdx].Start : 0;
            elapsed = s0 + 1.05;
            Beats();
            elapsed = seconds;
            beatRep = beatPhase = -1;
            Beats();
        }

        /// <summary>Für Bildschirmfotos/Test: Bewertung am Ende.</summary>
        public void SimulateRate(string rating)
        {
            Rate(rating);
        }

        void OnTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            double dt = (now - last).TotalSeconds;
            last = now;
            if (dt < 0 || dt > 5) dt = 0.05;
            time += (float)dt;

            if (!paused && !ended) elapsed += dt;

            if (time >= nextBlink && blinkT < 0)
            {
                blinkT = 0;
                nextBlink = time + 2.5f + (float)rnd.NextDouble() * 4f;
            }
            if (blinkT >= 0)
            {
                blinkT += (float)dt;
                if (blinkT > 0.2f) blinkT = -1f;
            }

            if (!ended && !countUp)
            {
                UpdateStep(true);
                Cues();
                Beats();
                if (elapsed >= total) EnterEnd(true);
            }

            if (ended)
            {
                if (!away && !welcomedBack && (now - endedAt).TotalSeconds < 3 && ExternalIdleSec > 45) away = true;
                CheckReturn();
                double idleLimit = away ? 600 : askRating ? 300 : 90;
                if ((now - endedAt).TotalSeconds > idleLimit && ExternalIdleSec < 5 && !away) Close();
            }
            Invalidate();
        }

        void UpdateStep(bool announce)
        {
            if (plan.Count < 2) return;
            int idx = 0;
            for (int i = 0; i < plan.Count; i++)
                if (elapsed >= plan[i].Start) idx = i;
            if (idx != stepIdx)
            {
                bool first = stepIdx < 0;
                stepIdx = idx;
                if (announce && !first)
                {
                    if (cfg.SoundOn) Sound.Tick();
                    if (cfg.SpeechOn) Voice.Say(TextUtil.Speakable(plan[idx].SpokenFull));
                }
            }
        }

        /// <summary>Halte-Sätze: „Halbzeit“, „Noch zehn Sekunden“, die letzten drei Sekunden ticken; Pause davor: „Gleich geht's weiter“.</summary>
        void Cues()
        {
            if (paused || stepIdx < 0 || stepIdx >= plan.Count) return;
            StepInfo cur = plan[stepIdx];
            int left = (int)Math.Ceiling(cur.Start + cur.Seconds - elapsed - 0.001);
            if (left == lastCue) return;
            lastCue = left;
            if (cur.IsHold)
            {
                if (left == 10 && cur.Seconds >= 20) { if (cfg.SpeechOn) Voice.Say("Noch zehn Sekunden."); }
                else if (cur.Seconds >= 40 && left == cur.Seconds / 2) { if (cfg.SpeechOn) Voice.Say("Halbzeit."); }
                else if (left >= 1 && left <= 3 && cfg.SoundOn) Sound.Tick();
            }
            else if (cur.Beat == null && stepIdx + 1 < plan.Count && plan[stepIdx + 1].IsHold && cur.Seconds >= 20 && left == 5)
            {
                if (cfg.SpeechOn) Voice.Say("Gleich geht's weiter.");
            }
        }

        /// <summary>Ansagen im Takt: wartet, bis die Ansage des Schritts zu Ende ist, dann Phase für Phase.</summary>
        void Beats()
        {
            if (paused) return;
            Beat b;
            double s0, s1;
            int key;
            if (plan.Count > 1)
            {
                if (stepIdx < 0 || stepIdx >= plan.Count) return;
                b = plan[stepIdx].Beat;
                s0 = plan[stepIdx].Start;
                s1 = s0 + plan[stepIdx].Seconds;
                key = stepIdx;
            }
            else
            {
                b = singleBeat;
                s0 = 0;
                s1 = total;
                key = -1;
            }
            if (key != beatStep)
            {
                beatStep = key;
                beatStart = -1;
                beatRep = beatPhase = -1;
                beatWord = "";
                beatDone = false;
            }
            if (b == null || beatDone) return;
            if (beatStart < 0)
            {
                double since = elapsed - s0;
                bool talking = cfg.SpeechOn && Voice.Busy;
                if (since < 1.0 || (talking && since < 25)) return;
                beatStart = elapsed + (cfg.SpeechOn ? 0.4 : 0.8);
            }
            double t = elapsed - beatStart;
            if (t < 0 || elapsed >= s1 - 0.15) return;
            double cyc = b.Cycle;
            int rep = (int)Math.Floor(t / cyc);
            if (b.Reps > 0 && rep >= b.Reps)
            {
                beatDone = true;
                beatWord = "";
                Invalidate();
                return;
            }
            double within = t - rep * cyc, acc = 0;
            int ph = 0;
            for (; ph < b.Phases.Count - 1; ph++)
            {
                acc += b.Phases[ph].Seconds;
                if (within < acc) break;
            }
            if (rep == beatRep && ph == beatPhase) return;
            beatRep = rep;
            beatPhase = ph;
            string word = b.Phases[ph].Word(rep + 1);
            if (word.Length > 0)
            {
                beatWord = word;
                bool spoken = cfg.SpeechOn && cfg.BeatVoiceOn && Voice.Cue(word);
                if (!spoken && cfg.SoundOn) Sound.Tick();
            }
            Invalidate();
        }

        /// <summary>Takt des gerade laufenden Abschnitts (oder null).</summary>
        Beat CurrentBeat
        {
            get
            {
                if (plan.Count > 1) return stepIdx >= 0 && stepIdx < plan.Count ? plan[stepIdx].Beat : null;
                return singleBeat;
            }
        }

        int SetsDone()
        {
            int n = 0;
            foreach (StepInfo st in plan)
                if (st.IsHold && elapsed + 0.5 >= st.Start + st.Seconds) n++;
            return n;
        }

        void ReportTraining(string rating)
        {
            if (trainingReported || TrainingDone == null) return;
            trainingReported = true;
            try
            {
                trainingFeedback = TrainingDone(SetsDone(), holdPlanned, rating);
            }
            catch (Exception ex)
            {
                Log.Error("Training eintragen", ex);
            }
        }

        void Rate(string rating)
        {
            askRating = false;
            ReportTraining(rating);
            if (trainingFeedback != null) endSub = trainingFeedback;
            mood = rating == "hart" ? Mood.Hopeful : Mood.Proud;
            endedAt = DateTime.Now;
            ShowButtons(true);
            Invalidate();
        }

        void EnterEnd(bool sound)
        {
            EnterEnd(sound, null);
        }

        void EnterEnd(bool sound, string outcome)
        {
            ended = true;
            endedAt = DateTime.Now;
            mood = Mood.Proud;
            endHead = earlyDone ? "Stark!" : Texts.EndHeadline(rnd);
            endSub = Texts.IsMilestone(anlaufNr) ? Texts.Milestone(anlaufNr) + " " + Texts.EndSubline(rnd) : Texts.EndSubline(rnd);
            int secs = (int)Math.Round(elapsed);
            Report(outcome ?? (reportedUpTo > 0 ? "verlängert" : "geschafft"), secs);
            if (IsHandleCreated) Native.TopmostNoActivate(Handle);
            if (isTraining && !trainingReported && outcome == null)
            {
                int sets = SetsDone();
                if (holdPlanned > 0 && sets >= holdPlanned && item.HasHold)
                {
                    askRating = true;
                    endSub = "Wie war's? Danach richte ich die Haltezeit fürs nächste Mal.";
                }
                else if (holdPlanned > 0 && item.HasHold)
                {
                    if (sets > 0) ReportTraining("abgebrochen");
                    endHead = sets > 0 ? "Gut gemacht!" : endHead;
                    if (trainingFeedback != null) endSub = sets + " von " + holdPlanned + " Sätzen. " + trainingFeedback;
                }
                else
                {
                    ReportTraining("erledigt");
                    if (trainingFeedback != null) endSub = trainingFeedback;
                }
            }
            if (sound)
            {
                if (cfg.SoundOn) Sound.Chime();
                if (cfg.SpeechOn) Voice.Say(askRating ? "Geschafft. Wie war's?" : "Geschafft. Du darfst jetzt aufhören.");
            }
            ShowButtons(true);
        }

        void Report(string outcome, int secs)
        {
            reportedUpTo += secs;
            if (Outcome != null) Outcome(outcome, secs);
        }

        void CheckReturn()
        {
            if (!away || welcomedBack) return;
            if (ExternalIdleSec < 3)
            {
                welcomedBack = true;
                away = false;
                endedAt = DateTime.Now;
                mood = Mood.Wink;
                backLine = tbMark.Text.Trim().Length > 0
                    ? "Willkommen zurück! Du warst bei: " + tbMark.Text.Trim()
                    : "Willkommen zurück! " + (isTraining ? "Training geschafft." : item.IsMicro ? "Kurz bewegt." : cfg.SessionMin + " Minuten im echten Leben.");
                Invalidate();
            }
        }

        void TogglePause()
        {
            paused = !paused;
            bPause.Text = paused ? "Weiter" : "Pause";
            bPause.Icon = paused ? Glyph.Play : Glyph.Pause;
            bPause.FitWidth();
            mood = paused ? Mood.Sleepy : Mood.Working;
            ShowButtons(false);
        }

        void FinishNow()
        {
            if (countUp)
            {
                countUp = false;
                EnterEnd(false, "ohne Uhr");
                return;
            }
            earlyDone = elapsed < total;
            EnterEnd(false);
        }

        void Cancel()
        {
            ReportOpen();
            Close();
        }

        /// <summary>Meldet die laufende Phase beim vorzeitigen Schließen.</summary>
        void ReportOpen()
        {
            if (askRating && !trainingReported) ReportTraining("unbewertet");
            if (ended) return;
            ended = true;
            if (isTraining && !countUp)
            {
                if (item.HasHold && holdPlanned > 0) { if (SetsDone() > 0) ReportTraining("abgebrochen"); }
                else if (elapsed >= total / 2.0) ReportTraining("abgebrochen");
            }
            if (Outcome == null) return;
            if (countUp) Outcome("ohne Uhr", (int)Math.Round(elapsed));
            else Outcome("abgebrochen", (int)Math.Round(elapsed));
        }

        void Extend()
        {
            // Runde mit Schritten: noch einmal von vorn; sonst die normale Session-Dauer
            if (plan.Count > 1)
            {
                plan = item.StepPlan(cfg);
                total = item.DurationSec(cfg);
                if (cfg.SpeechOn) Voice.Say("Noch eine Runde. " + TextUtil.Speakable(plan[0].Spoken));
            }
            else
            {
                total = cfg.SessionMin * 60;
            }
            elapsed = 0;
            ended = false;
            earlyDone = false;
            welcomedBack = false;
            away = false;
            stepIdx = -1;
            beatStep = -2;
            mood = Mood.Working;
            ShowButtons(false);
            if (cfg.SoundOn) Sound.Start();
        }

        void FreeRun()
        {
            countUp = true;
            elapsed = 0;
            ended = false;
            welcomedBack = false;
            away = false;
            mood = Mood.Working;
            ShowButtons(false);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (ended) Close(); else Cancel();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && closeRect.Contains(e.Location))
            {
                if (ended) Close(); else Cancel();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Ui.Cream);

            // Kopfband
            float headH = Ui.Pf(74);
            using (SolidBrush b = new SolidBrush(accent)) g.FillRectangle(b, 0, 0, W, headH);
            using (SolidBrush b = new SolidBrush(Ui.Alpha(Color.White, 40)))
                g.FillEllipse(b, W - Ui.Pf(120), -Ui.Pf(60), Ui.Pf(170), Ui.Pf(130));
            string cat = (item.IsMicro ? "Mikrobewegung" : item.Category).ToUpperInvariant();
            Ui.Text(g, cat + (countUp ? " · OHNE UHR" : ""), fCat, Ui.Alpha(Color.White, 220), new RectangleF(Ui.Pf(20), Ui.Pf(11), W - Ui.Pf(70), Ui.Pf(16)), StringAlignment.Near, StringAlignment.Center, false);
            Ui.Text(g, item.Text, fTitle, Color.White, new RectangleF(Ui.Pf(20), Ui.Pf(27), W - Ui.Pf(62), Ui.Pf(44)), StringAlignment.Near, StringAlignment.Near, true);
            Ui.DrawGlyph(g, Glyph.Close, new RectangleF(closeRect.X + Ui.Pf(5), closeRect.Y + Ui.Pf(5), Ui.Pf(12), Ui.Pf(12)), Color.White);

            // Ring
            float thick = Ui.Pf(14);
            RectangleF rr = new RectangleF(ringBox.X + thick / 2, ringBox.Y + thick / 2, ringBox.Width - thick, ringBox.Height - thick);
            using (Pen track = new Pen(Ui.Lighten(accent, 0.82f), thick)) g.DrawEllipse(track, rr);
            float frac;
            if (ended) frac = 1f;
            else if (countUp) frac = (float)((elapsed % 60.0) / 60.0);
            else frac = (float)Math.Min(1.0, elapsed / total);
            if (frac > 0.002f)
            {
                using (Pen p = new Pen(accent, thick))
                {
                    p.StartCap = LineCap.Round;
                    p.EndCap = LineCap.Round;
                    g.DrawArc(p, rr, -90, 360f * frac);
                }
            }
            // Schritt-Markierungen
            if (plan.Count > 1 && !countUp)
            {
                using (SolidBrush b = new SolidBrush(Ui.Cream))
                {
                    for (int i = 1; i < plan.Count; i++)
                    {
                        double a = (-90 + 360.0 * plan[i].Start / Math.Max(1, total)) * Math.PI / 180.0;
                        float rad = rr.Width / 2f;
                        float px = rr.X + rr.Width / 2f + (float)Math.Cos(a) * rad;
                        float py = rr.Y + rr.Height / 2f + (float)Math.Sin(a) * rad;
                        float dr = Ui.Pf(3);
                        g.FillEllipse(b, px - dr, py - dr, dr * 2, dr * 2);
                    }
                }
            }
            RectangleF inner = new RectangleF(ringBox.X, ringBox.Y, ringBox.Width, ringBox.Height);
            if (ended)
            {
                Ui.DrawGlyph(g, Glyph.Check, new RectangleF(inner.X + inner.Width / 2 - Ui.Pf(26), inner.Y + inner.Height / 2 - Ui.Pf(26), Ui.Pf(52), Ui.Pf(52)), accent);
            }
            else
            {
                double shown = countUp ? elapsed : Math.Max(0, total - elapsed);
                int sec = countUp ? (int)Math.Floor(shown) : (int)Math.Ceiling(shown - 0.001);
                string ts = (countUp ? "+" : "") + (sec / 60) + ":" + (sec % 60).ToString("00");
                Ui.Text(g, ts, fTime, Ui.Ink, new RectangleF(inner.X, inner.Y + Ui.Pf(46), inner.Width, Ui.Pf(44)), StringAlignment.Center, StringAlignment.Center, false);
                string under = paused ? "Pause" : countUp ? "läuft frei" : plan.Count > 1 ? "Schritt " + (stepIdx + 1) + " von " + plan.Count : "noch";
                Ui.Text(g, under, fSmall, Ui.Muted, new RectangleF(inner.X, inner.Y + Ui.Pf(88), inner.Width, Ui.Pf(18)), StringAlignment.Center, StringAlignment.Center, false);
            }

            // Rechte Seite: Fünfi + Schritt/Ende
            float rx = Ui.Pf(192), rw = W - rx - Ui.Pf(18);
            float blink = blinkT < 0 ? 0f : (float)Math.Sin(blinkT / 0.2f * Math.PI);
            bool compact = plan.Count > 1 && !ended && !countUp;
            float mh = compact ? Ui.Pf(56) : Ui.Pf(92);
            float bob = ended ? -Math.Abs((float)Math.Sin(time * 4f)) * Ui.Pf(5) : (float)Math.Sin(time * 3f) * Ui.Pf(1.5f);
            Mascot.Draw(g, new RectangleF(rx, Ui.Pf(80), rw, mh), accent, mood, time, blink, bob, 0f, 0f);

            float ty = Ui.Pf(80) + mh + Ui.Pf(4);
            if (ended)
            {
                Ui.Text(g, endHead, fEndHead, Ui.Ink, new RectangleF(rx, ty, rw, Ui.Pf(28)), StringAlignment.Center, StringAlignment.Center, false);
                bool showBack = welcomedBack && !askRating && trainingFeedback == null;
                string sub = showBack ? backLine : endSub;
                Ui.Text(g, sub, fEnd, showBack || trainingFeedback != null ? Ui.Darken(accent, 0.25f) : Ui.Muted, new RectangleF(rx - Ui.Pf(6), ty + Ui.Pf(28), rw + Ui.Pf(12), Ui.Pf(78)), StringAlignment.Center, StringAlignment.Near, true);
            }
            else if (compact)
            {
                // Aktueller Schritt: Titel, Restzeit des Schritts, Anleitung, nächster Schritt
                StepInfo cur = plan[Math.Max(0, Math.Min(plan.Count - 1, stepIdx))];
                double left = Math.Max(0, cur.Start + cur.Seconds - elapsed);
                float y0 = ty;
                Ui.Text(g, cur.Title, fStepTitle, Ui.Ink, new RectangleF(rx, y0, rw - Ui.Pf(46), Ui.Pf(22)), StringAlignment.Near, StringAlignment.Center, false);
                Ui.Text(g, (int)Math.Ceiling(left - 0.001) + " s", fStepB, Ui.Darken(accent, 0.2f), new RectangleF(rx + rw - Ui.Pf(46), y0, Ui.Pf(46), Ui.Pf(22)), StringAlignment.Far, StringAlignment.Center, false);
                float prog = cur.Seconds > 0 ? (float)Math.Min(1.0, Math.Max(0.0, 1.0 - left / cur.Seconds)) : 0f;
                RectangleF bar = new RectangleF(rx, y0 + Ui.Pf(24), rw, Ui.Pf(4));
                using (GraphicsPath bp = Ui.Round(bar, Ui.Pf(2)))
                using (SolidBrush bb = new SolidBrush(Ui.Lighten(accent, 0.82f)))
                    g.FillPath(bb, bp);
                if (prog > 0.01f)
                {
                    using (GraphicsPath bp = Ui.Round(new RectangleF(bar.X, bar.Y, Math.Max(bar.Height, bar.Width * prog), bar.Height), Ui.Pf(2)))
                    using (SolidBrush bb = new SolidBrush(accent))
                        g.FillPath(bb, bp);
                }
                string instr = paused ? "Pause – weiter, wenn du so weit bist." : cur.Text;
                if (cur.Beat != null && beatWord.Length > 0 && !paused)
                {
                    DrawBeat(g, cur.Beat, new RectangleF(rx, y0 + Ui.Pf(31), rw, Ui.Pf(24)));
                    Ui.Text(g, instr, fInstr, Color.FromArgb(60, 60, 70), new RectangleF(rx, y0 + Ui.Pf(56), rw, Ui.Pf(42)), StringAlignment.Near, StringAlignment.Near, true);
                }
                else
                {
                    Ui.Text(g, instr, fInstr, Color.FromArgb(60, 60, 70), new RectangleF(rx, y0 + Ui.Pf(32), rw, Ui.Pf(66)), StringAlignment.Near, StringAlignment.Near, true);
                }
                string next = stepIdx + 1 < plan.Count ? "Danach: " + plan[stepIdx + 1].Title : "Letzter Schritt";
                Ui.Text(g, next, fSmall, Ui.Muted, new RectangleF(rx, y0 + Ui.Pf(99), rw, Ui.Pf(18)), StringAlignment.Near, StringAlignment.Center, false);
            }
            else
            {
                string shownStep = item.StepDisplay;
                if (singleBeat != null && !countUp && !paused && beatWord.Length > 0)
                {
                    DrawBeat(g, singleBeat, new RectangleF(rx - Ui.Pf(4), ty, rw + Ui.Pf(8), Ui.Pf(26)));
                    Ui.Text(g, shownStep, fStep, Ui.Muted, new RectangleF(rx - Ui.Pf(4), ty + Ui.Pf(28), rw + Ui.Pf(8), Ui.Pf(36)), StringAlignment.Center, StringAlignment.Near, true);
                }
                else
                {
                    string tip = countUp ? "Läuft gerade? Dann weiter so. Fertig klicken, wenn du aufhörst."
                              : paused ? "Kurz verschnaufen ist erlaubt."
                              : (shownStep.Length > 0 ? "Erster Mini-Schritt:\n" + shownStep : "Einfach anfangen. Schlecht anfangen zählt.");
                    Ui.Text(g, tip, fStep, Ui.Muted, new RectangleF(rx - Ui.Pf(4), ty, rw + Ui.Pf(8), Ui.Pf(62)), StringAlignment.Center, StringAlignment.Near, true);
                }
            }

            // Lesezeichen-Beschriftung
            if (tbMark.Visible)
            {
                Ui.Text(g, "Lesezeichen für nachher: Wo warst du am PC gerade?", fSmall, Ui.Muted,
                    new RectangleF(Ui.Pf(20), Ui.Pf(262), W - Ui.Pf(40), Ui.Pf(18)), StringAlignment.Near, StringAlignment.Center, false);
            }
            else if (ended && tbMark.Text.Trim().Length > 0 && !welcomedBack)
            {
                Ui.Text(g, "Lesezeichen: " + tbMark.Text.Trim(), fSmall, Ui.Darken(accent, 0.2f),
                    new RectangleF(Ui.Pf(20), Ui.Pf(270), W - Ui.Pf(40), Ui.Pf(36)), StringAlignment.Near, StringAlignment.Center, true);
            }

            using (GraphicsPath p = Ui.Round(new RectangleF(0.5f, 0.5f, W - 1.5f, H - 1.5f), Ui.Pf(16)))
            using (Pen pen = new Pen(Ui.Lighten(accent, 0.3f), Math.Max(1f, Ui.Pf(1.2f))))
                g.DrawPath(pen, p);
        }

        /// <summary>Taktanzeige: aktuelles Wort groß, daneben Wiederholung „3 / 10“ und Punkte für die Phasen.</summary>
        void DrawBeat(Graphics g, Beat b, RectangleF r)
        {
            Color ink = Ui.Darken(accent, 0.25f);
            string count = b.Reps > 0 ? (beatRep + 1) + " / " + b.Reps : "";
            float cw = count.Length > 0 ? Ui.Pf(54) : 0f;
            Ui.Text(g, beatWord, fBeat, ink, new RectangleF(r.X, r.Y, r.Width - cw, r.Height), StringAlignment.Near, StringAlignment.Center, false);
            if (count.Length > 0)
                Ui.Text(g, count, fStepB, Ui.Muted, new RectangleF(r.Right - cw, r.Y, cw, r.Height), StringAlignment.Far, StringAlignment.Center, false);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            ReportOpen();
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            timer.Stop();
            timer.Dispose();
            base.OnFormClosed(e);
        }
    }
}
