using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Fuenfi
{
    class SettingsForm : Form
    {
        public event Action Applied;

        readonly Settings cfg;
        readonly TaskMenu menu;
        readonly History hist;
        readonly List<MenuItem> items = new List<MenuItem>();
        readonly TabControl tabs;
        readonly Color accent = Ui.Accents[1];

        NumericUpDown nInterval, nJitter, nGrace, nMax, nGap, nBreak, nSession, nMicro, nMeeting, nDistract, nRestless;
        CheckBox cBeat;
        CheckBox cQuiet, cSound, cSpeech, cHotkeys, cAutostart, cMeeting, cDistract, cRestless, cFull, cMic;
        ComboBox cbVoice;
        NumericUpDown nRate;
        Button bListen, bGetVoice;
        Label lVoiceHint;

        void FillVoices(string selectId)
        {
            cbVoice.Items.Clear();
            List<VoiceInfo> all = Voice.List();
            VoiceInfo act = Voice.Active;
            foreach (VoiceInfo v in all) cbVoice.Items.Add(v);
            int idx = -1;
            for (int i = 0; i < all.Count; i++)
                if ((selectId.Length > 0 && all[i].Id == selectId) || (idx < 0 && act != null && all[i].Id == act.Id)) idx = i;
            if (idx < 0 && all.Count > 0) idx = 0;
            if (idx >= 0) cbVoice.SelectedIndex = idx;
            cbVoice.Enabled = bListen.Enabled = all.Count > 0;
        }

        void DownloadVoice()
        {
            bGetVoice.Enabled = false;
            VoiceDownload.Start(
                delegate(string msg) { BeginInvoke((MethodInvoker)delegate { bGetVoice.Text = msg; }); },
                delegate(bool ok, string msg)
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        bGetVoice.Text = msg;
                        bGetVoice.Enabled = !ok;
                        if (ok)
                        {
                            FillVoices("");
                            for (int i = 0; i < cbVoice.Items.Count; i++)
                                if (((VoiceInfo)cbVoice.Items[i]).Neural) { cbVoice.SelectedIndex = i; break; }
                            bGetVoice.Visible = false;
                            Voice.Preview(cbVoice.SelectedItem as VoiceInfo, (int)nRate.Value, "Hallo, ich bin Fünfi. So klinge ich jetzt.");
                        }
                    });
                });
        }
        DateTimePicker tFrom, tTo;
        TextBox tbWords, tbExcl, tbMicIgnore;
        ListView lv;
        public string HotkeyProblem = "";

        public SettingsForm(Settings s, TaskMenu m, History h, int tab, string hotkeyProblem)
        {
            cfg = s;
            menu = m;
            hist = h;
            HotkeyProblem = hotkeyProblem ?? "";
            foreach (MenuItem it in m.Items) items.Add(it.Copy());

            Text = "Fünfi – Einstellungen";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = true;
            Font = Ui.F(9f, FontStyle.Regular);
            BackColor = Ui.Cream;
            ClientSize = new Size(Ui.Px(700), Ui.Px(590));
            MinimumSize = new Size(Ui.Px(560), Ui.Px(460));
            try
            {
                using (Bitmap bmp = Mascot.FaceBitmap(32, Ui.Accents[0], Mood.Happy)) Icon = Icon.FromHandle(bmp.GetHicon());
            }
            catch
            {
            }

            tabs = new TabControl();
            tabs.Dock = DockStyle.Fill;
            tabs.Padding = new Point(Ui.Px(12), Ui.Px(5));
            tabs.TabPages.Add(BuildReminders());
            tabs.TabPages.Add(BuildSituations());
            tabs.TabPages.Add(BuildMenu());
            tabs.TabPages.Add(BuildHistory());
            if (tab >= 0 && tab < tabs.TabPages.Count) tabs.SelectedIndex = tab;

            Panel bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = Ui.Px(52);
            bottom.BackColor = Ui.Cream;
            PillButton ok = new PillButton("Speichern");
            ok.Filled = true;
            ok.Accent = accent;
            ok.Icon = Glyph.Check;
            ok.FitWidth();
            PillButton cancel = new PillButton("Abbrechen");
            cancel.Quiet = true;
            cancel.Accent = accent;
            cancel.FitWidth();
            ok.Click += delegate { ApplyAll(); Close(); };
            cancel.Click += delegate { Close(); };
            LinkLabel data = new LinkLabel();
            data.Text = "Datenordner öffnen";
            data.AutoSize = true;
            data.LinkColor = Ui.Darken(accent, 0.2f);
            data.LinkClicked += delegate { Open(Paths.DataDir); };
            bottom.Controls.Add(ok);
            bottom.Controls.Add(cancel);
            bottom.Controls.Add(data);
            bottom.Resize += delegate
            {
                ok.Location = new Point(bottom.Width - ok.Width - Ui.Px(16), Ui.Px(10));
                cancel.Location = new Point(ok.Left - cancel.Width - Ui.Px(8), Ui.Px(10));
                data.Location = new Point(Ui.Px(16), Ui.Px(18));
            };
            Controls.Add(tabs);
            Controls.Add(bottom);
            AcceptButton = null;
        }

        // ---------- Bausteine ----------

        static FlowLayoutPanel Page()
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.Dock = DockStyle.Fill;
            f.FlowDirection = FlowDirection.TopDown;
            f.WrapContents = false;
            f.AutoScroll = true;
            f.Padding = new Padding(Ui.Px(14), Ui.Px(10), Ui.Px(14), Ui.Px(10));
            f.BackColor = Color.White;
            return f;
        }

        static FlowLayoutPanel Row(params Control[] cs)
        {
            FlowLayoutPanel r = new FlowLayoutPanel();
            r.FlowDirection = FlowDirection.LeftToRight;
            r.WrapContents = false;
            r.AutoSize = true;
            r.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            r.Margin = new Padding(0, Ui.Px(1), 0, Ui.Px(1));
            r.Controls.AddRange(cs);
            return r;
        }

        static Label L(string t)
        {
            Label l = new Label();
            l.Text = t;
            l.AutoSize = true;
            l.Margin = new Padding(0, Ui.Px(6), Ui.Px(4), 0);
            return l;
        }

        static Label Head(string t)
        {
            Label l = new Label();
            l.Text = t;
            l.AutoSize = true;
            l.Font = Ui.F(10f, FontStyle.Bold);
            l.ForeColor = Ui.Ink;
            l.Margin = new Padding(0, Ui.Px(12), 0, Ui.Px(2));
            return l;
        }

        static Label Hint(string t)
        {
            Label l = new Label();
            l.Text = t;
            l.AutoSize = true;
            l.ForeColor = Ui.Muted;
            l.Font = Ui.F(8.25f, FontStyle.Regular);
            l.MaximumSize = new Size(Ui.Px(620), 0);
            l.Margin = new Padding(Ui.Px(2), 0, 0, Ui.Px(4));
            return l;
        }

        static NumericUpDown N(int value, int min, int max)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Value = Math.Max(min, Math.Min(max, value));
            n.Width = Ui.Px(62);
            n.Margin = new Padding(0, Ui.Px(2), Ui.Px(4), 0);
            return n;
        }

        static CheckBox C(string text, bool value)
        {
            CheckBox c = new CheckBox();
            c.Text = text;
            c.Checked = value;
            c.AutoSize = true;
            c.Margin = new Padding(0, Ui.Px(4), Ui.Px(4), 0);
            return c;
        }

        static DateTimePicker T(int minutes)
        {
            DateTimePicker t = new DateTimePicker();
            t.Format = DateTimePickerFormat.Custom;
            t.CustomFormat = "HH:mm";
            t.ShowUpDown = true;
            t.Width = Ui.Px(70);
            t.Value = DateTime.Today.AddMinutes(minutes);
            t.Margin = new Padding(0, Ui.Px(2), Ui.Px(4), 0);
            return t;
        }

        // ---------- Seiten ----------

        TabPage BuildReminders()
        {
            TabPage tp = new TabPage("Erinnerungen");
            FlowLayoutPanel f = Page();
            tp.Controls.Add(f);

            f.Controls.Add(Head("Wann stupst Fünfi an?"));
            nInterval = N(cfg.IntervalMin, 5, 240);
            f.Controls.Add(Row(L("Etwa alle"), nInterval, L("Minuten aktiver PC-Zeit (Pausen zählen nicht mit)")));
            nJitter = N(cfg.JitterPct, 0, 60);
            f.Controls.Add(Row(L("Zufällige Streuung ±"), nJitter, L("% – damit es nicht vorhersehbar und zur Gewohnheit wird")));
            nGrace = N(cfg.GraceMin, 0, 60);
            f.Controls.Add(Row(L("Auf einen guten Moment warten, höchstens"), nGrace, L("Min.")));
            f.Controls.Add(Hint("Guter Moment = du wechselst das Programm oder machst eine kurze Denkpause. Hinweise an solchen Übergängen stören nachweislich weniger als mitten im Gedanken."));
            nMax = N(cfg.MaxPerDay, 1, 50);
            nGap = N(cfg.MinGapMin, 5, 240);
            f.Controls.Add(Row(L("Höchstens"), nMax, L("Anstupser pro Tag, mindestens"), nGap, L("Min. Abstand")));
            nBreak = N(cfg.NaturalBreakMin, 2, 60);
            f.Controls.Add(Row(L("Wer"), nBreak, L("Min. nicht am PC war, hatte schon Pause – der Zähler beginnt neu")));
            cQuiet = C("Ruhezeit von", cfg.QuietOn);
            tFrom = T(cfg.QuietFromMin);
            tTo = T(cfg.QuietToMin);
            f.Controls.Add(Row(cQuiet, tFrom, L("bis"), tTo, L("Uhr")));

            f.Controls.Add(Head("Die Session"));
            nSession = N(cfg.SessionMin, 1, 30);
            f.Controls.Add(Row(L("Eine Session dauert"), nSession, L("Minuten (die Regel heißt 5, aber du entscheidest)")));
            nMicro = N(cfg.MicroSec, 10, 120);
            f.Controls.Add(Row(L("Zappel-Pause:"), nMicro, L("Sekunden")));
            cSound = C("Gong am Ende (sanft, auch aus der Küche hörbar)", cfg.SoundOn);
            f.Controls.Add(cSound);
            cSpeech = C("Sprachansagen (Start, Teilschritte, Ende)", cfg.SpeechOn);
            f.Controls.Add(cSpeech);
            cBeat = C("Takt ansagen bei Wiederholungen (runter – eins – runter – zwei …)", cfg.BeatVoiceOn);
            f.Controls.Add(cBeat);
            cbVoice = new ComboBox();
            cbVoice.DropDownStyle = ComboBoxStyle.DropDownList;
            cbVoice.Width = Ui.Px(300);
            nRate = N(cfg.SpeechRate, -2, 2);
            bListen = new Button();
            bListen.Text = "Probehören";
            bListen.AutoSize = true;
            bListen.Click += delegate
            {
                VoiceInfo v = cbVoice.SelectedItem as VoiceInfo;
                Voice.Preview(v, (int)nRate.Value, "Hallo, ich bin Fünfi. Lust auf fünf Minuten? Erster Schritt: einmal tief durchatmen.");
            };
            f.Controls.Add(Row(L("Stimme"), cbVoice, L("Tempo"), nRate, bListen));
            FillVoices(cfg.VoiceId);
            bGetVoice = new Button();
            bGetVoice.AutoSize = true;
            bGetVoice.Text = "Natürliche Stimme laden (Thorsten, etwa 85 MB)";
            bGetVoice.Click += delegate { DownloadVoice(); };
            lVoiceHint = Hint("Neuronale Stimmen (Piper) laufen lokal auf dem PC. Einmaliger Download von GitHub und Hugging Face in den Ordner „Stimmen“ neben Fuenfi.exe; "
                + "weitere deutsche Piper-Stimmen (.onnx und .onnx.json) dort ablegen. Tempo: −2 langsamer bis +2 schneller.");
            f.Controls.Add(Row(bGetVoice));
            f.Controls.Add(lVoiceHint);
            bGetVoice.Visible = Native.IsWindows && !Voice.PiperInstalled;

            f.Controls.Add(Head("Allgemein"));
            cHotkeys = C("Tastenkürzel: Strg+Alt+5 = 5 Minuten jetzt, Strg+Alt+F = Fels in der Brandung", cfg.HotkeysOn);
            f.Controls.Add(cHotkeys);
            if (HotkeyProblem.Length > 0) f.Controls.Add(Hint(HotkeyProblem));
            cAutostart = C("Mit Windows starten", Autostart.IsOn());
            f.Controls.Add(cAutostart);
            return tp;
        }

        TabPage BuildSituations()
        {
            TabPage tp = new TabPage("Situationen");
            FlowLayoutPanel f = Page();
            tp.Controls.Add(f);

            f.Controls.Add(Head("Zusätzlich anstupsen …"));
            cMeeting = C("nach Meetings und Telefonaten – wenn das Mikrofon mindestens", cfg.MeetingOn);
            nMeeting = N(cfg.MeetingMinMin, 2, 120);
            f.Controls.Add(Row(cMeeting, nMeeting, L("Min. an war")));
            f.Controls.Add(Hint("Erkennt Teams, Zoom, Telefon-Apps usw. über die Windows-Datenschutzanzeige fürs Mikrofon. Nach dem Gespräch schlägt Fünfi eher Bewegung vor."));

            cDistract = C("bei Ablenkung – nach", cfg.DistractionOn);
            nDistract = N(cfg.DistractionMin, 3, 120);
            f.Controls.Add(Row(cDistract, nDistract, L("Min. am Stück in Fenstern mit diesen Wörtern im Titel:")));
            tbWords = new TextBox();
            tbWords.Text = cfg.DistractionWords;
            tbWords.Width = Ui.Px(600);
            tbWords.Margin = new Padding(Ui.Px(20), Ui.Px(2), 0, Ui.Px(2));
            f.Controls.Add(tbWords);
            f.Controls.Add(Hint("Kommagetrennt. Kurze Abstecher unter 30 Sekunden setzen den Zähler nicht zurück."));

            cRestless = C("bei Unruhe – ab", cfg.RestlessOn);
            nRestless = N(cfg.RestlessSwitches, 8, 100);
            f.Controls.Add(Row(cRestless, nRestless, L("Fensterwechseln in 2 Minuten Zappeln oder Fels anbieten")));

            f.Controls.Add(Head("Nicht stören …"));
            cFull = C("bei Vollbild, Präsentation und gesperrtem Bildschirm", cfg.PauseFullscreen);
            f.Controls.Add(cFull);
            cMic = C("solange das Mikrofon an ist (Call, Meeting, Sprachnachricht)", cfg.PauseMic);
            f.Controls.Add(cMic);
            f.Controls.Add(L("Diese Programme halten das Mikrofon dauerhaft offen und zählen nie als Call:"));
            tbMicIgnore = new TextBox();
            tbMicIgnore.Text = cfg.MicIgnore;
            tbMicIgnore.Width = Ui.Px(600);
            tbMicIgnore.Margin = new Padding(Ui.Px(20), Ui.Px(2), 0, Ui.Px(2));
            f.Controls.Add(tbMicIgnore);
            f.Controls.Add(Hint("Wer gerade das Mikrofon nutzt, steht in Daten\\protokoll.txt. Unabhängig davon gilt: mehr als 4 Stunden am Stück ist kein Call."));
            f.Controls.Add(L("… wenn eines dieser Programme vorne ist (Prozessnamen, kommagetrennt, etwa: powerpnt, obs64):"));
            tbExcl = new TextBox();
            tbExcl.Text = cfg.ExcludedApps;
            tbExcl.Width = Ui.Px(600);
            tbExcl.Margin = new Padding(Ui.Px(20), Ui.Px(2), 0, Ui.Px(2));
            f.Controls.Add(tbExcl);
            f.Controls.Add(Hint("Ohne Ausnahme: Ist der PC ein paar Sekunden unbenutzt, wartet Fünfi, bis du wieder da bist."));
            return tp;
        }

        TabPage BuildMenu()
        {
            TabPage tp = new TabPage("Mein 5-Minuten-Menü");
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 1;
            t.RowCount = 3;
            t.Padding = new Padding(Ui.Px(12), Ui.Px(10), Ui.Px(12), Ui.Px(8));
            t.BackColor = Color.White;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            tp.Controls.Add(t);

            Label intro = Hint("Aus diesen Ideen schlägt Fünfi vor – nie die ganze Liste, sondern eine (oder auf Klick ein paar aus verschiedenen Ecken). "
                + "Haken raus = Idee pausiert. Schrittfolgen: Schritte mit > trennen, je Schritt „Titel: Anleitung (25 s)“ – Fünfi sagt jeden Schritt mit Anleitung an. "
                + "Regeln (etwa fürs Training): Rhythmus in Tagen, Muskelgruppe mit gemeinsamer Erholung, steigende Haltezeit für Schritte mit (H).");
            intro.Margin = new Padding(0, 0, 0, Ui.Px(6));
            t.Controls.Add(intro, 0, 0);

            lv = new ListView();
            lv.Dock = DockStyle.Fill;
            lv.View = View.Details;
            lv.CheckBoxes = true;
            lv.FullRowSelect = true;
            lv.HideSelection = false;
            lv.Columns.Add("Kategorie", Ui.Px(110));
            lv.Columns.Add("Idee", Ui.Px(290));
            lv.Columns.Add("Erster Mini-Schritt / Schrittfolge", Ui.Px(200));
            lv.Columns.Add("Dauer", Ui.Px(60));
            lv.Columns.Add("Regeln", Ui.Px(220));
            lv.DoubleClick += delegate { EditSelected(); };
            t.Controls.Add(lv, 0, 1);
            FillList();

            PillButton bNew = SmallBtn("Neue Idee", Glyph.Plus);
            PillButton bEdit = SmallBtn("Bearbeiten", Glyph.None);
            PillButton bDel = SmallBtn("Löschen", Glyph.None);
            PillButton bReset = SmallBtn("Standard-Ideen", Glyph.None);
            PillButton bFile = SmallBtn("Als Textdatei bearbeiten", Glyph.None);
            bReset.Quiet = true;
            bFile.Quiet = true;
            bNew.Click += delegate
            {
                MenuItem it = new MenuItem("Aufräumen", "", "", 0);
                if (ItemDialog.Edit(this, it, true))
                {
                    items.Add(it);
                    FillList();
                }
            };
            bEdit.Click += delegate { EditSelected(); };
            bDel.Click += delegate
            {
                if (lv.SelectedIndices.Count == 0) return;
                SyncChecks();
                List<int> idx = new List<int>();
                foreach (int i in lv.SelectedIndices) idx.Add(i);
                idx.Sort();
                for (int k = idx.Count - 1; k >= 0; k--) items.RemoveAt(idx[k]);
                FillList();
            };
            bReset.Click += delegate
            {
                if (MessageBox.Show(this, "Fehlende Standard-Ideen wieder hinzufügen? Deine eigenen Ideen bleiben erhalten.", "Fünfi",
                    MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
                SyncChecks();
                foreach (MenuItem d in TaskMenu.Defaults())
                {
                    bool exists = false;
                    foreach (MenuItem x in items) if (x.Key == d.Key) exists = true;
                    if (!exists) items.Add(d);
                }
                FillList();
            };
            bFile.Click += delegate
            {
                ApplyAll();
                Open("notepad.exe", TaskMenu.FilePath);
                Close();
            };
            FlowLayoutPanel btns = Row(bNew, bEdit, bDel, bReset, bFile);
            btns.Margin = new Padding(0, Ui.Px(8), 0, 0);
            t.Controls.Add(btns, 0, 2);
            return tp;
        }

        PillButton SmallBtn(string text, Glyph g)
        {
            PillButton b = new PillButton(text);
            b.Accent = accent;
            b.Icon = g;
            b.Back = Color.White;
            b.Font = Ui.Semi(9f);
            b.Height = Ui.Px(30);
            b.FitWidth();
            b.Margin = new Padding(0, 0, Ui.Px(6), 0);
            return b;
        }

        void FillList()
        {
            lv.BeginUpdate();
            lv.Items.Clear();
            foreach (MenuItem it in items)
            {
                int sec = it.DurationSec(cfg);
                string dur = sec % 60 == 0 ? (sec / 60) + " Min." : sec + " Sek.";
                string stepCol = it.Steps.Length > 1 ? it.Steps.Length + " Schritte: " + it.StepTitles(", ") : it.StepDisplay;
                ListViewItem li = new ListViewItem(new string[] { it.Category, it.Text, stepCol, dur, it.RulesDescription });
                li.Checked = it.Enabled;
                li.ForeColor = it.Enabled ? Ui.Ink : Ui.Muted;
                lv.Items.Add(li);
            }
            lv.EndUpdate();
        }

        void SyncChecks()
        {
            for (int i = 0; i < lv.Items.Count && i < items.Count; i++) items[i].Enabled = lv.Items[i].Checked;
        }

        void EditSelected()
        {
            if (lv.SelectedIndices.Count == 0) return;
            SyncChecks();
            int i = lv.SelectedIndices[0];
            MenuItem copy = items[i].Copy();
            if (ItemDialog.Edit(this, copy, false))
            {
                items[i] = copy;
                FillList();
                lv.Items[i].Selected = true;
            }
        }

        TabPage BuildHistory()
        {
            TabPage tp = new TabPage("Verlauf");
            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 1;
            t.RowCount = 2;
            t.BackColor = Color.White;
            t.Padding = new Padding(Ui.Px(12), Ui.Px(10), Ui.Px(12), Ui.Px(8));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, Ui.Px(230)));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            tp.Controls.Add(t);

            StatsPanel sp = new StatsPanel(hist);
            sp.Dock = DockStyle.Fill;
            t.Controls.Add(sp, 0, 0);

            ListView recent = new ListView();
            recent.Dock = DockStyle.Fill;
            recent.View = View.Details;
            recent.FullRowSelect = true;
            recent.Columns.Add("Wann", Ui.Px(110));
            recent.Columns.Add("Anlass", Ui.Px(90));
            recent.Columns.Add("Idee", Ui.Px(290));
            recent.Columns.Add("Ergebnis", Ui.Px(100));
            int shown = 0;
            for (int i = hist.Entries.Count - 1; i >= 0 && shown < 40; i--)
            {
                HistEntry e = hist.Entries[i];
                if (e.Outcome == "angeboten") continue;
                string res = e.Outcome;
                if (e.Seconds > 0 && e.Outcome != "gestartet") res += " (" + (e.Seconds >= 60 ? (e.Seconds / 60) + " Min." : e.Seconds + " s") + ")";
                recent.Items.Add(new ListViewItem(new string[] { e.At.ToString("dd.MM. HH:mm"), e.Reason, e.Task, res }));
                shown++;
            }
            t.Controls.Add(recent, 0, 1);
            return tp;
        }

        // ---------- Übernehmen ----------

        void ApplyAll()
        {
            cfg.IntervalMin = (int)nInterval.Value;
            cfg.JitterPct = (int)nJitter.Value;
            cfg.GraceMin = (int)nGrace.Value;
            cfg.MaxPerDay = (int)nMax.Value;
            cfg.MinGapMin = (int)nGap.Value;
            cfg.NaturalBreakMin = (int)nBreak.Value;
            cfg.QuietOn = cQuiet.Checked;
            cfg.QuietFromMin = tFrom.Value.Hour * 60 + tFrom.Value.Minute;
            cfg.QuietToMin = tTo.Value.Hour * 60 + tTo.Value.Minute;
            cfg.SessionMin = (int)nSession.Value;
            cfg.MicroSec = (int)nMicro.Value;
            cfg.SoundOn = cSound.Checked;
            cfg.SpeechOn = cSpeech.Checked;
            cfg.BeatVoiceOn = cBeat.Checked;
            VoiceInfo sel = cbVoice.SelectedItem as VoiceInfo;
            cfg.VoiceId = sel != null ? sel.Id : "";
            cfg.SpeechRate = (int)nRate.Value;
            cfg.HotkeysOn = cHotkeys.Checked;
            cfg.MeetingOn = cMeeting.Checked;
            cfg.MeetingMinMin = (int)nMeeting.Value;
            cfg.DistractionOn = cDistract.Checked;
            cfg.DistractionMin = (int)nDistract.Value;
            cfg.DistractionWords = tbWords.Text.Trim();
            cfg.RestlessOn = cRestless.Checked;
            cfg.RestlessSwitches = (int)nRestless.Value;
            cfg.PauseFullscreen = cFull.Checked;
            cfg.PauseMic = cMic.Checked;
            cfg.MicIgnore = tbMicIgnore.Text.Trim();
            cfg.ExcludedApps = tbExcl.Text.Trim();
            cfg.Save();

            SyncChecks();
            menu.Items = new List<MenuItem>(items);
            menu.Save();

            Autostart.Set(cAutostart.Checked);
            if (Applied != null) Applied();
        }

        static void Open(string what)
        {
            Open(what, null);
        }

        static void Open(string what, string arg)
        {
            try
            {
                if (arg == null) Process.Start(what);
                else Process.Start(what, "\"" + arg + "\"");
            }
            catch (Exception ex)
            {
                Log.Error("Öffnen " + what, ex);
            }
        }
    }

    /// <summary>Kleine Statistik ohne Serien: nur, was zusammengekommen ist.</summary>
    class StatsPanel : Control
    {
        readonly History h;

        public StatsPanel(History hist)
        {
            h = hist;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.Smooth(g);
            g.Clear(Color.White);
            DateTime monday = DateTime.Today.AddDays(-(((int)DateTime.Today.DayOfWeek + 6) % 7));
            int week = h.StartsSince(monday);
            int total = h.TotalStarts;
            int minutes = h.MinutesTotal();

            float x = 0, w = Width;
            Tile(g, new RectangleF(x, 0, w / 3f - Ui.Pf(8), Ui.Pf(78)), total.ToString(), total == 1 ? "Anlauf insgesamt" : "Anläufe insgesamt", Ui.Accents[0]);
            Tile(g, new RectangleF(w / 3f, 0, w / 3f - Ui.Pf(8), Ui.Pf(78)), week.ToString(), "seit Montag", Ui.Accents[1]);
            Tile(g, new RectangleF(2 * w / 3f, 0, w / 3f - Ui.Pf(8), Ui.Pf(78)), minutes.ToString(), "Minuten im echten Leben", Ui.Accents[5]);

            Dictionary<string, int> byCat = h.StartsByCategory();
            float y = Ui.Pf(92);
            int max = 1;
            foreach (int v in byCat.Values) max = Math.Max(max, v);
            if (byCat.Count == 0)
            {
                Ui.Text(g, "Noch keine Anläufe. Der erste ist der wichtigste – Strg+Alt+5 oder Klick auf Fünfi im Infobereich.",
                    Ui.F(9f, FontStyle.Regular), Ui.Muted, new RectangleF(0, y, w, Ui.Pf(40)), StringAlignment.Near, StringAlignment.Near, true);
            }
            else
            {
                List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>(byCat);
                list.Sort(delegate(KeyValuePair<string, int> a, KeyValuePair<string, int> b) { return b.Value.CompareTo(a.Value); });
                int n = 0;
                foreach (KeyValuePair<string, int> kv in list)
                {
                    if (n++ >= 6) break;
                    Color c = Ui.CategoryColor(kv.Key);
                    Ui.Text(g, kv.Key, Ui.F(8.5f, FontStyle.Regular), Ui.Ink, new RectangleF(0, y, Ui.Pf(120), Ui.Pf(18)), StringAlignment.Near, StringAlignment.Center, false);
                    float bw = (w - Ui.Pf(170)) * kv.Value / (float)max;
                    using (System.Drawing.Drawing2D.GraphicsPath p = Ui.Round(new RectangleF(Ui.Pf(124), y + Ui.Pf(3), Math.Max(Ui.Pf(6), bw), Ui.Pf(12)), Ui.Pf(6)))
                    using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
                    Ui.Text(g, kv.Value.ToString(), Ui.F(8.5f, FontStyle.Bold), Ui.Darken(c, 0.2f), new RectangleF(Ui.Pf(130) + bw, y, Ui.Pf(40), Ui.Pf(18)), StringAlignment.Near, StringAlignment.Center, false);
                    y += Ui.Pf(20);
                }
            }
            Ui.Text(g, "Hier zählen Anläufe, nicht Perfektion. Keine Serien, die reißen können.", Ui.F(8f, FontStyle.Italic), Ui.Muted,
                new RectangleF(0, Height - Ui.Pf(18), w, Ui.Pf(18)), StringAlignment.Near, StringAlignment.Center, false);
        }

        void Tile(Graphics g, RectangleF r, string big, string small, Color c)
        {
            using (System.Drawing.Drawing2D.GraphicsPath p = Ui.Round(r, Ui.Pf(12)))
            using (SolidBrush b = new SolidBrush(Ui.Lighten(c, 0.88f)))
                g.FillPath(b, p);
            Ui.Text(g, big, Ui.F(20f, FontStyle.Bold), Ui.Darken(c, 0.15f), new RectangleF(r.X + Ui.Pf(12), r.Y + Ui.Pf(6), r.Width - Ui.Pf(16), Ui.Pf(40)), StringAlignment.Near, StringAlignment.Center, false);
            Ui.Text(g, small, Ui.F(8.5f, FontStyle.Regular), Ui.Darken(c, 0.35f), new RectangleF(r.X + Ui.Pf(12), r.Y + Ui.Pf(46), r.Width - Ui.Pf(16), Ui.Pf(22)), StringAlignment.Near, StringAlignment.Center, false);
        }
    }

    class ItemDialog : Form
    {
        readonly ComboBox cbCat;
        readonly TextBox tbText, tbStep;
        readonly NumericUpDown nSec;
        readonly CheckBox cOwn;
        readonly CheckBox cRhythm, cHold;
        readonly NumericUpDown nMinD, nMaxD, nHoldStart, nHoldMax, nHoldStep;
        readonly ComboBox cbGroup;

        ItemDialog(MenuItem it, bool isNew)
        {
            Text = isNew ? "Neue Idee" : "Idee bearbeiten";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            Font = Ui.F(9f, FontStyle.Regular);
            BackColor = Color.White;
            ClientSize = new Size(Ui.Px(640), Ui.Px(560));

            TableLayoutPanel t = new TableLayoutPanel();
            t.Dock = DockStyle.Fill;
            t.ColumnCount = 2;
            t.Padding = new Padding(Ui.Px(14));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(t);

            cbCat = new ComboBox();
            cbCat.DropDownStyle = ComboBoxStyle.DropDown;
            cbCat.Items.AddRange(TaskMenu.Categories);
            cbCat.Text = it.Category;
            cbCat.Dock = DockStyle.Fill;
            tbText = new TextBox();
            tbText.Text = it.Text;
            tbText.Dock = DockStyle.Fill;
            tbStep = new TextBox();
            tbStep.Text = it.Step;
            tbStep.Multiline = true;
            tbStep.WordWrap = true;
            tbStep.ScrollBars = ScrollBars.Vertical;
            tbStep.Height = Ui.Px(96);
            tbStep.Dock = DockStyle.Fill;
            cOwn = new CheckBox();
            cOwn.Text = "Eigene Dauer:";
            cOwn.AutoSize = true;
            cOwn.Checked = it.Seconds > 0;
            nSec = new NumericUpDown();
            nSec.Minimum = 10;
            nSec.Maximum = 3600;
            nSec.Increment = 30;
            nSec.Value = it.Seconds > 0 ? it.Seconds : 300;
            nSec.Width = Ui.Px(80);
            nSec.Enabled = cOwn.Checked;
            cOwn.CheckedChanged += delegate { nSec.Enabled = cOwn.Checked; };

            AddRow(t, "Kategorie", cbCat);
            AddRow(t, "Idee", tbText);
            AddRow(t, "Mini-Schritt oder Schrittfolge", tbStep);
            Label hint = new Label();
            hint.Text = "Schrittfolge: Schritte mit > trennen, je Schritt Titel: Anleitung (Sekunden), etwa: "
                + "Nacken rechts: Kopf zur rechten Schulter neigen (25 s) > Nacken links: Kopf zur linken Schulter neigen (25 s). "
                + "Schritte ohne Sekundenangabe teilen sich die Session-Dauer. (H) statt Sekunden: Haltezeit aus der Steigerung unten. "
                + "Takt: {10×: runter 2, # 2} = 10-mal „runter“ und nach 2 s die Zahl; Phasen mit Komma, Sekunden mit Punkt (1.5).";
            hint.ForeColor = Ui.Muted;
            hint.AutoSize = true;
            hint.MaximumSize = new Size(Ui.Px(440), 0);
            t.Controls.Add(new Label(), 0, t.RowCount);
            t.Controls.Add(hint, 1, t.RowCount);
            t.RowCount++;
            FlowLayoutPanel dur = new FlowLayoutPanel();
            dur.AutoSize = true;
            dur.Controls.Add(cOwn);
            dur.Controls.Add(nSec);
            Label sek = new Label();
            sek.Text = "Sekunden (sonst Standard aus den Einstellungen)";
            sek.AutoSize = true;
            sek.Margin = new Padding(0, Ui.Px(6), 0, 0);
            dur.Controls.Add(sek);
            AddRow(t, "Dauer", dur);

            // Regeln: Rhythmus, Muskelgruppe, Haltezeit
            cRhythm = new CheckBox();
            cRhythm.Text = "Alle";
            cRhythm.AutoSize = true;
            cRhythm.Checked = it.HasRhythm;
            nMinD = Num(1, 60, it.MinDays > 0 ? it.MinDays : 2, 1);
            nMaxD = Num(1, 90, it.MaxDays > 0 ? it.MaxDays : 3, 1);
            FlowLayoutPanel rh = Flow(cRhythm, nMinD, Lbl("bis"), nMaxD, Lbl("Tage  (frühestens / spätestens)"));
            AddRow(t, "Rhythmus", rh);
            AddHint(t, "Alle 2 bis 3 Tage heißt: nie an zwei Tagen hintereinander; ab dem zweiten Tag schlägt Fünfi es bevorzugt vor, am dritten zuerst.");

            cbGroup = new ComboBox();
            cbGroup.DropDownStyle = ComboBoxStyle.DropDown;
            cbGroup.Items.AddRange(new object[] { "Beine", "Rumpf", "Oberkörper", "Arme", "Rücken", "Schultern" });
            cbGroup.Text = it.Group;
            cbGroup.Width = Ui.Px(160);
            AddRow(t, "Muskelgruppe", Flow(cbGroup, Lbl("(optional)")));
            AddHint(t, "Ideen derselben Gruppe teilen sich die Erholung: Wandsitz heute sperrt morgen auch andere Bein-Übungen mit Rhythmus.");

            cHold = new CheckBox();
            cHold.Text = "Haltezeit";
            cHold.AutoSize = true;
            cHold.Checked = it.HasHold;
            nHoldStart = Num(3, 3600, it.HoldStart > 0 ? it.HoldStart : 20, 5);
            nHoldMax = Num(3, 3600, it.HoldMax > 0 ? it.HoldMax : 60, 5);
            nHoldStep = Num(1, 120, it.HoldStep > 0 ? it.HoldStep : 5, 1);
            AddRow(t, "Steigerung", Flow(cHold, nHoldStart, Lbl("s  →  Ziel"), nHoldMax, Lbl("s,  Stufe"), nHoldStep, Lbl("s")));
            AddHint(t, "Gilt für Schritte mit (H), etwa „Satz 1: Rücken an die Wand … (H)“. Nach jeder Einheit fragt Fünfi: leicht (+2 Stufen), passt (+1 Stufe), hart (bleibt; zweimal hart: −1).");

            EventHandler sync = delegate
            {
                nMinD.Enabled = nMaxD.Enabled = cRhythm.Checked;
                nHoldStart.Enabled = nHoldMax.Enabled = nHoldStep.Enabled = cHold.Checked;
            };
            cRhythm.CheckedChanged += sync;
            cHold.CheckedChanged += sync;
            sync(null, EventArgs.Empty);

            FlowLayoutPanel btns = new FlowLayoutPanel();
            btns.FlowDirection = FlowDirection.RightToLeft;
            btns.Dock = DockStyle.Bottom;
            btns.Height = Ui.Px(46);
            btns.Padding = new Padding(Ui.Px(10));
            Button ok = new Button();
            ok.Text = "OK";
            ok.DialogResult = DialogResult.OK;
            ok.AutoSize = true;
            Button cancel = new Button();
            cancel.Text = "Abbrechen";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.AutoSize = true;
            btns.Controls.Add(cancel);
            btns.Controls.Add(ok);
            Controls.Add(btns);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        static NumericUpDown Num(int min, int max, int value, int inc)
        {
            NumericUpDown n = new NumericUpDown();
            n.Minimum = min;
            n.Maximum = max;
            n.Value = Math.Max(min, Math.Min(max, value));
            n.Increment = inc;
            n.Width = Ui.Px(58);
            return n;
        }

        static Label Lbl(string text)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Margin = new Padding(0, Ui.Px(6), Ui.Px(4), 0);
            return l;
        }

        static FlowLayoutPanel Flow(params Control[] cs)
        {
            FlowLayoutPanel f = new FlowLayoutPanel();
            f.AutoSize = true;
            f.WrapContents = false;
            f.Margin = new Padding(0);
            foreach (Control c in cs) f.Controls.Add(c);
            return f;
        }

        static void AddHint(TableLayoutPanel t, string text)
        {
            Label hint = new Label();
            hint.Text = text;
            hint.ForeColor = Ui.Muted;
            hint.AutoSize = true;
            hint.MaximumSize = new Size(Ui.Px(470), 0);
            hint.Margin = new Padding(0, 0, 0, Ui.Px(6));
            t.Controls.Add(new Label(), 0, t.RowCount);
            t.Controls.Add(hint, 1, t.RowCount);
            t.RowCount++;
        }

        static void AddRow(TableLayoutPanel t, string label, Control c)
        {
            Label l = new Label();
            l.Text = label;
            l.AutoSize = true;
            l.Margin = new Padding(0, Ui.Px(7), Ui.Px(10), Ui.Px(4));
            t.Controls.Add(l, 0, t.RowCount);
            t.Controls.Add(c, 1, t.RowCount);
            t.RowCount++;
        }

        /// <summary>Für Bildschirmfotos.</summary>
        public static Form ForPreview(MenuItem it)
        {
            return new ItemDialog(it, false);
        }

        public static bool Edit(IWin32Window owner, MenuItem it, bool isNew)
        {
            using (ItemDialog d = new ItemDialog(it, isNew))
            {
                while (d.ShowDialog(owner) == DialogResult.OK)
                {
                    string text = d.tbText.Text.Trim();
                    string cat = d.cbCat.Text.Trim();
                    if (text.Length == 0 || cat.Length == 0)
                    {
                        MessageBox.Show(d, "Bitte Kategorie und Idee ausfüllen.", "Fünfi");
                        continue;
                    }
                    it.Category = cat.Replace("|", "/");
                    it.Text = text.Replace("|", "/");
                    it.Step = d.tbStep.Text.Replace("\r", " ").Replace("\n", " ").Trim().Replace("|", "/");
                    it.Seconds = d.cOwn.Checked ? (int)d.nSec.Value : 0;
                    List<string> rules = new List<string>();
                    if (d.cRhythm.Checked)
                    {
                        int a = (int)d.nMinD.Value, b = Math.Max(a, (int)d.nMaxD.Value);
                        rules.Add("Abstand=" + a + (b > a ? "-" + b : ""));
                    }
                    string grp = d.cbGroup.Text.Trim();
                    if (grp.Length > 0) rules.Add("Gruppe=" + grp);
                    if (d.cHold.Checked)
                    {
                        int hs = (int)d.nHoldStart.Value, hm = Math.Max(hs, (int)d.nHoldMax.Value), st = (int)d.nHoldStep.Value;
                        rules.Add("Halten=" + hs + (hm > hs ? "-" + hm + "+" + st : ""));
                        if (it.Step.IndexOf("(H)", StringComparison.OrdinalIgnoreCase) < 0)
                            MessageBox.Show(d, "Hinweis: Die Haltezeit wirkt nur auf Schritte mit (H) in der Schrittfolge.", "Fünfi");
                    }
                    it.ParseRules(string.Join("; ", rules.ToArray()));
                    return true;
                }
                return false;
            }
        }
    }
}
