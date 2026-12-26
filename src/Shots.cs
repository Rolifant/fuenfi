using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Fuenfi
{
    /// <summary>
    /// Hilfsmodi: --shot &lt;Ordner&gt; erzeugt Vorschaubilder und das Programmsymbol,
    /// --diagnose schreibt Daten\diagnose.txt (was Fünfi auf diesem PC erkennt).
    /// </summary>
    static class Shots
    {
        public static int Run(string[] args)
        {
            string dir = args.Length > 1 ? args[1] : Path.Combine(Paths.AppDir, "vorschau");
            Directory.CreateDirectory(dir);

            MoodSheet(Path.Combine(dir, "fuenfi_stimmungen.png"));
            TraySheet(Path.Combine(dir, "symbole.png"));
            WriteIco(Path.Combine(dir, "app.ico"));

            Settings cfg = new Settings();
            Voice.Enabled = false;   // Vorschaubilder: stumm (auf Build-Servern gibt es keine Tonausgabe)
            Sound.Enabled = false;
            TaskMenu menu = new TaskMenu();
            menu.Items = TaskMenu.Defaults();
            Random r = new Random(7);

            NudgeRequest q = new NudgeRequest();
            q.Reason = Reason.Interval; q.ActiveMin = 53; q.Breakpoint = "App-Wechsel";
            Card(dir, "karte_intervall.png", q, menu.Items[3], Ui.Accents[0], Mood.Happy, "Du bist seit 53 Minuten am Bildschirm. Kleiner Ausflug?", "Danach darfst du sofort aufhören. Ehrenwort.", Texts.Footer(q, r), cfg);

            q = new NudgeRequest(); q.Reason = Reason.Meeting; q.MeetingMin = 42;
            Card(dir, "karte_meeting.png", q, menu.Items[18], Ui.Accents[3], Mood.Excited, "Meeting überstanden! Kurz die Beine lockern?", "Es zählt der Anlauf, nicht das Ergebnis.", Texts.Footer(q, r), cfg);

            q = new NudgeRequest(); q.Reason = Reason.Distraction; q.App = "YouTube"; q.AppMin = 14;
            Card(dir, "karte_ablenkung.png", q, menu.Items[0], Ui.Accents[1], Mood.Wink, "YouTube läuft dir nicht weg. 5 Minuten echte Welt?", "Schlecht anfangen ist ausdrücklich erlaubt.", Texts.Footer(q, r), cfg);

            q = new NudgeRequest(); q.Reason = Reason.Restless; q.Switches = 23;
            Card(dir, "karte_unruhe.png", q, menu.Items[menu.Items.Count - 5], Ui.Accents[6], Mood.Hopeful, "Viele Fenster, viel im Kopf? Kurz den Fels machen?", "Nur der erste Schritt. Der Rest ist Bonus.", Texts.Footer(q, r), cfg);

            q = new NudgeRequest(); q.Reason = Reason.Welcome;
            NudgeCard w = new NudgeCard(q, null, Ui.Accents[0], Mood.Excited, "Hallo, ich bin Fünfi!", "Dein Anstupser für die 5-Minuten-Regel.",
                "Strg+Alt+5 holt mich jederzeit",
                "Ich wohne unten rechts im Infobereich und stupse dich ab und zu an: 5 Minuten was anderes. Danach darfst du immer aufhören. Ich starte mit Windows und bin still bei Vollbild, Calls und nachts.",
                cfg);
            Snap(w, Path.Combine(dir, "karte_willkommen.png"), delegate { w.PrepareStill(2.2f); });

            Session(dir, "session_laeuft.png", menu.Items[3], Ui.Accents[0], 95, false, false, "Angebot Müller, Abschnitt 3", cfg);
            Session(dir, "session_runde.png", menu.Items[0], Ui.Accents[4], 150, false, false, "", cfg);
            Session(dir, "session_dehnen.png", menu.Items[21], Ui.Accents[4], 80, false, false, "Dran gesessen", cfg);
            Session(dir, "session_ende.png", menu.Items[12], Ui.Accents[5], 300, true, false, "", cfg);
            Session(dir, "session_zurueck.png", menu.Items[3], Ui.Accents[3], 300, true, true, "Angebot Müller, Abschnitt 3", cfg);

            // Takt: Kniebeugen (mehrere Schritte) und Zappeln (ein Schritt)
            MenuItem knie = menu.Items.Find(delegate(MenuItem x) { return x.Text.StartsWith("Kniebeugen und Wadenheben"); });
            if (knie != null)
            {
                SessionForm sk = new SessionForm(knie, Ui.CategoryColor("Bewegung"), knie.DurationSec(cfg), cfg, 4);
                Snap(sk, Path.Combine(dir, "session_takt.png"), delegate { sk.SimulateBeat(31.5); });
            }
            MenuItem zz = menu.Items.Find(delegate(MenuItem x) { return x.Text.StartsWith("Zehen in den Schuhen"); });
            if (zz != null)
            {
                SessionForm sz = new SessionForm(zz, Ui.Accents[2], zz.DurationSec(cfg), cfg, 4);
                Snap(sz, Path.Combine(dir, "session_takt_zappeln.png"), delegate { sz.SimulateBeat(12.3); });
            }

            // Training: Karte, Halte-Satz, Bewertung, Rückmeldung, Regeln
            MenuItem wand = menu.Items.Find(delegate(MenuItem x) { return x.Text == "Wandsitz"; });
            if (wand != null)
            {
                wand.CurrentHold = 25;
                wand.TrainingNote = "heute dran";
                q = new NudgeRequest(); q.Reason = Reason.Interval; q.ActiveMin = 48; q.Breakpoint = "Denkpause";
                Card(dir, "karte_training.png", q, wand, Ui.Accents[0], Mood.Excited, "Heute ist Trainingstag.", "Danach darfst du sofort aufhören. Ehrenwort.", Texts.Footer(q, r), cfg);
                Color tc = Ui.CategoryColor("Training");
                Session(dir, "session_training.png", wand, tc, 40 + 25 + 60 + 9, false, false, "", cfg);
                SessionForm sr = new SessionForm(wand, tc, wand.DurationSec(cfg), cfg, 12);
                Snap(sr, Path.Combine(dir, "training_bewertung.png"), delegate { sr.Simulate(wand.DurationSec(cfg), true, false, ""); });
                SessionForm sf2 = new SessionForm(wand, tc, wand.DurationSec(cfg), cfg, 12);
                sf2.TrainingDone = delegate(int sets, int planned, string rating) { return "Nächstes Mal 30 s je Satz. Wieder dran ab übermorgen."; };
                Snap(sf2, Path.Combine(dir, "training_rueckmeldung.png"), delegate { sf2.Simulate(wand.DurationSec(cfg), true, false, ""); sf2.SimulateRate("passt"); });
                Form d = ItemDialog.ForPreview(wand);
                Snap(d, Path.Combine(dir, "training_regeln.png"), delegate { });
            }

            AnchorForm a = new AnchorForm(2);
            Snap(a, Path.Combine(dir, "fels.png"), delegate { a.Simulate(1, 2.6f); });

            History h = new History();
            SettingsForm sf = new SettingsForm(cfg, menu, h, 0, "");
            sf.StartPosition = FormStartPosition.Manual;
            sf.Location = new Point(0, 0);
            sf.Show();
            for (int i = 0; i < 4; i++)
            {
                ((TabControl)sf.Controls[0]).SelectedIndex = i;
                Capture(sf, Path.Combine(dir, "einstellungen_" + (i + 1) + ".png"));
            }
            sf.Close();
            Console.WriteLine("Vorschau in " + dir);
            return 0;
        }

        delegate void Prep();

        static void Card(string dir, string name, NudgeRequest q, MenuItem it, Color c, Mood m, string head, string sub, string foot, Settings cfg)
        {
            NudgeCard card = new NudgeCard(q, it, c, m, head, sub, foot, null, cfg);
            Snap(card, Path.Combine(dir, name), delegate { card.PrepareStill(2.6f); });
        }

        static void Session(string dir, string name, MenuItem it, Color c, double sec, bool end, bool away, string mark, Settings cfg)
        {
            SessionForm s = new SessionForm(it, c, it.DurationSec(cfg), cfg, end ? 25 : 3);
            Snap(s, Path.Combine(dir, name), delegate { s.Simulate(sec, end, away, mark); });
        }

        static void Snap(Form f, string path, Prep prep)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Location = new Point(10, 10);
            f.Show();
            prep();
            Capture(f, path);
            f.Close();
            f.Dispose();
        }

        /// <summary>Echtes Bildschirmfoto des Fensters (zeigt auch Unterelemente).</summary>
        static void Capture(Form f, string path)
        {
            for (int i = 0; i < 6; i++)
            {
                Application.DoEvents();
                f.Refresh();
                System.Threading.Thread.Sleep(60);
            }
            using (Bitmap bmp = new Bitmap(f.Width, f.Height))
            {
                try
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                        g.CopyFromScreen(f.Location, Point.Empty, f.Size);
                }
                catch
                {
                    f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        static void MoodSheet(string path)
        {
            Mood[] moods = (Mood[])Enum.GetValues(typeof(Mood));
            int cell = 150;
            using (Bitmap bmp = new Bitmap(cell * moods.Length, cell * 2 + 20))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Ui.Cream);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < moods.Length; i++)
                    {
                        Color c = row == 0 ? Ui.Accents[0] : Ui.Accents[(i + 1) % Ui.Accents.Length];
                        Mascot.Draw(g, new RectangleF(i * cell + 10, row * cell + 6, cell - 20, cell - 26), c, moods[i], 0.7f + i, 0f, 0f, 0.3f, -0.2f);
                        if (row == 1) Ui.Text(g, moods[i].ToString(), Ui.F(9f, FontStyle.Regular), Ui.Muted, new RectangleF(i * cell, cell * 2 - 4, cell, 22), StringAlignment.Center, StringAlignment.Center, false);
                    }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        static void TraySheet(string path)
        {
            int[] sizes = { 16, 20, 24, 32 };
            Color[] cols = { Ui.Accents[0], Ui.Accents[0], Ui.Accents[5], Color.FromArgb(140, 150, 170) };
            Mood[] moods = { Mood.Happy, Mood.Hopeful, Mood.Working, Mood.Sleepy };
            using (Bitmap bmp = new Bitmap(4 * 4 * 40 + 40, 4 * 140))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(32, 32, 36));
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                for (int s = 0; s < sizes.Length; s++)
                    for (int k = 0; k < 4; k++)
                    {
                        using (Bitmap ic = Mascot.FaceBitmap(sizes[s], cols[k], moods[k]))
                        {
                            g.DrawImage(ic, 10 + k * 165, 10 + s * 135, sizes[s] * 4, sizes[s] * 4);
                            g.DrawImage(ic, 10 + k * 165 + sizes[s] * 4 + 6, 10 + s * 135);
                        }
                    }
                bmp.Save(path, ImageFormat.Png);
            }
        }

        public static void WriteIco(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            List<byte[]> pngs = new List<byte[]>();
            foreach (int s in sizes)
            {
                using (Bitmap b = s <= 32 ? Mascot.FaceBitmap(s, Ui.Accents[0], Mood.Happy) : Mascot.FullBitmap(s, Ui.Accents[0], Mood.Happy))
                using (MemoryStream ms = new MemoryStream())
                {
                    b.Save(ms, ImageFormat.Png);
                    pngs.Add(ms.ToArray());
                }
            }
            using (FileStream fs = new FileStream(path, FileMode.Create))
            using (BinaryWriter w = new BinaryWriter(fs))
            {
                w.Write((short)0);
                w.Write((short)1);
                w.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)(sizes[i] >= 256 ? 0 : sizes[i]));
                    w.Write((byte)0);
                    w.Write((byte)0);
                    w.Write((short)1);
                    w.Write((short)32);
                    w.Write(pngs[i].Length);
                    w.Write(offset);
                    offset += pngs[i].Length;
                }
                foreach (byte[] p in pngs) w.Write(p);
            }
        }

        public static int Diagnose()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("Fünfi " + AppInfo.Version + " – Diagnose " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            b.AppendLine("Windows: " + Environment.OSVersion + ", 64 Bit: " + Environment.Is64BitOperatingSystem + ", .NET: " + Environment.Version);
            b.AppendLine("Skalierung: " + Ui.S.ToString("0.00") + ", Symbolgröße: " + SystemInformation.SmallIconSize);
            b.AppendLine("Datenordner: " + Paths.DataDir);
            WinContext ctx = new WinContext();
            for (int i = 0; i < 3; i++)
            {
                Snapshot s = ctx.Read(DateTime.Now.AddSeconds(i * 11));
                b.AppendLine("Messung " + (i + 1) + ": untätig " + s.IdleSec.ToString("0.0") + " s, vorne: " + s.App + " – " + TextUtil.Clip(s.Title, 60)
                    + ", still: " + (s.Busy ? s.BusyWhy : "nein") + ", Mikrofon: " + (s.MicActive ? string.Join(", ", s.MicApps.ToArray()) : "frei"));
                System.Threading.Thread.Sleep(700);
            }
            b.AppendLine("Benachrichtigungsstatus: " + Native.NotificationState());
            b.AppendLine("Stimme: " + (Voice.Available ? Voice.Active.Name : "keine") + (Voice.PiperInstalled ? " (Piper vorhanden)" : ""));
            foreach (VoiceInfo v in Voice.List()) b.AppendLine("  verfügbar: " + v.Name + "  [" + v.Id + "]");
            b.AppendLine("Autostart: " + (Autostart.IsOn() ? "an" : "aus"));
            string p = Paths.Data("diagnose.txt");
            File.WriteAllText(p, b.ToString(), new UTF8Encoding(true));
            Console.WriteLine(b.ToString());
            return 0;
        }
    }
}
