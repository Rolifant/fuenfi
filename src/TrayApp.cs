using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Fuenfi
{
    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "Fuenfi";

        static string Command
        {
            get { return "\"" + Application.ExecutablePath + "\" --autostart"; }
        }

        public static bool IsOn()
        {
            if (!Native.IsWindows) return false;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                    return k != null && k.GetValue(Name) != null;
            }
            catch
            {
                return false;
            }
        }

        public static void Set(bool on)
        {
            if (!Native.IsWindows) return;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (on) k.SetValue(Name, Command);
                    else k.DeleteValue(Name, false);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Autostart", ex);
            }
        }

        /// <summary>Exe verschoben? Dann den Eintrag nachziehen.</summary>
        public static void Refresh()
        {
            if (!Native.IsWindows) return;
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    string v = k.GetValue(Name) as string;
                    if (v != null && v != Command) k.SetValue(Name, Command);
                }
            }
            catch
            {
            }
        }
    }

    class HotkeyWindow : NativeWindow, IDisposable
    {
        public event Action<int> Pressed;
        readonly List<int> ids = new List<int>();
        public string Problem = "";

        public HotkeyWindow()
        {
            CreateParams cp = new CreateParams();
            cp.Caption = "FuenfiHotkeys";
            CreateHandle(cp);
        }

        public void Register(bool on)
        {
            Unregister();
            Problem = "";
            if (!on || !Native.IsWindows) return;
            const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_NOREPEAT = 0x4000;
            if (Native.RegisterHotKey(Handle, 1, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 0x35)) ids.Add(1);
            else Problem += "Strg+Alt+5 ist schon von einem anderen Programm belegt. ";
            if (Native.RegisterHotKey(Handle, 2, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, 0x46)) ids.Add(2);
            else Problem += "Strg+Alt+F ist schon von einem anderen Programm belegt. ";
            if (Problem.Length > 0) Log.Info(Problem);
        }

        void Unregister()
        {
            foreach (int id in ids)
            {
                try { Native.UnregisterHotKey(Handle, id); } catch { }
            }
            ids.Clear();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312 && Pressed != null) Pressed(m.WParam.ToInt32());
            base.WndProc(ref m);
        }

        public void Dispose()
        {
            Unregister();
            DestroyHandle();
        }
    }

    class TrayApp : ApplicationContext
    {
        readonly Settings cfg;
        readonly TaskMenu menu;
        readonly History hist;
        readonly Engine engine;
        readonly IContextSource ctx;
        readonly Random rnd = new Random();
        readonly NotifyIcon tray;
        readonly ContextMenuStrip cms;
        readonly Timer tick;
        readonly HotkeyWindow hk;
        ToolStripMenuItem miStatus, miResume;

        NudgeCard card;
        SessionForm session;
        AnchorForm anchor;
        SettingsForm settingsForm;
        Color cardAccent = Ui.Accents[0];
        int lastAccent = -1;
        Mood lastMood = Mood.Happy;
        Icon curIcon;
        string iconKey = "", tipText = "";
        double lastIdle;
        public const string QuitEventName = "Local\\Fuenfi-Beenden";
        readonly System.Threading.EventWaitHandle quitEvent;
        string lastMicApps = "";

        public TrayApp(bool fromAutostart)
        {
            cfg = Settings.Load();
            menu = TaskMenu.LoadOrCreate();
            hist = History.Load();
            engine = new Engine(cfg, rnd);
            LoadState();
            engine.Due += OnDue;
            ctx = new WinContext();
            Sound.Enabled = cfg.SoundOn;
            Voice.Enabled = cfg.SpeechOn;

            cms = BuildMenu();
            tray = new NotifyIcon();
            tray.ContextMenuStrip = cms;
            tray.Text = "Fünfi";
            tray.MouseClick += delegate(object o, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) ShowManual();
            };
            UpdateTray(DateTime.Now, true);
            tray.Visible = true;

            hk = new HotkeyWindow();
            hk.Pressed += delegate(int id)
            {
                if (id == 1) ShowManual();
                else if (id == 2) ShowAnchor();
            };
            hk.Register(cfg.HotkeysOn);

            Autostart.Refresh();

            try
            {
                quitEvent = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, QuitEventName);
                quitEvent.Reset();
            }
            catch (Exception ex)
            {
                Log.Error("Beenden-Signal", ex);
            }

            tick = new Timer();
            tick.Interval = 1000;
            tick.Tick += OnTick;
            tick.Start();

            Log.Info("Fünfi gestartet" + (fromAutostart ? " (Autostart)" : ""));

            if (!cfg.FirstRunDone)
            {
                cfg.FirstRunDone = true;
                cfg.Save();
                Autostart.Set(true);
                Timer once = new Timer();
                once.Interval = 1200;
                once.Tick += delegate
                {
                    once.Stop();
                    once.Dispose();
                    ShowWelcome();
                };
                once.Start();
            }
        }

        // ---------- Zustand ----------

        string StatePath
        {
            get { return Paths.Data("zustand.ini"); }
        }

        void LoadState()
        {
            Ini i = Ini.Load(StatePath);
            DateTime today = i.GetTime("Tag", DateTime.MinValue);
            if (today.Date == DateTime.Today)
            {
                engine.Today = today.Date;
                engine.TodayCount = i.GetInt("AnstupserHeute", 0, 0, 1000);
            }
            DateTime p = i.GetTime("PauseBis", DateTime.MinValue);
            if (p > DateTime.Now) engine.PausedUntil = p;
            engine.LastNudge = i.GetTime("LetzterAnstupser", DateTime.MinValue);
        }

        void SaveState()
        {
            try
            {
                StringBuilder b = new StringBuilder();
                b.AppendLine("# Fünfi – interner Zustand");
                b.AppendLine("Tag=" + TextUtil.Stamp(engine.Today == DateTime.MinValue ? DateTime.Today : engine.Today));
                b.AppendLine("AnstupserHeute=" + engine.TodayCount);
                b.AppendLine("PauseBis=" + (engine.PausedUntil > DateTime.Now ? TextUtil.Stamp(engine.PausedUntil) : ""));
                b.AppendLine("LetzterAnstupser=" + (engine.LastNudge == DateTime.MinValue ? "" : TextUtil.Stamp(engine.LastNudge)));
                File.WriteAllText(StatePath, b.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex)
            {
                Log.Error("Zustand speichern", ex);
            }
        }

        // ---------- Takt ----------

        void OnTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            try
            {
                if (quitEvent != null && quitEvent.WaitOne(0))
                {
                    Log.Info("Neue Fünfi-Instanz übernimmt");
                    ExitApp();
                    return;
                }
            }
            catch
            {
            }
            Snapshot snap;
            try
            {
                snap = ctx.Read(now);
            }
            catch (Exception ex)
            {
                Log.Error("Kontext lesen", ex);
                snap = new Snapshot();
            }
            lastIdle = snap.IdleSec;
            string mics = string.Join(", ", snap.MicApps.ToArray());
            if (mics != lastMicApps)
            {
                lastMicApps = mics;
                Log.Info(mics.Length == 0 ? "Mikrofon: frei" : "Mikrofon in Benutzung: " + mics + (engine.MicRelevant(snap) ? "" : " (Dauernutzer, wird ignoriert)"));
            }
            engine.UiBusy = card != null || session != null || anchor != null;
            try
            {
                engine.Tick(now, snap);
            }
            catch (Exception ex)
            {
                Log.Error("Takt", ex);
            }
            if (session != null) session.ExternalIdleSec = snap.IdleSec;
            UpdateTray(now, false);
        }

        void UpdateTray(DateTime now, bool force)
        {
            string key;
            Color c;
            Mood m;
            if (session != null) { key = "session"; c = Ui.Accents[5]; m = Mood.Working; }
            else if (now < engine.PausedUntil || engine.IsQuiet(now)) { key = "pause"; c = Color.FromArgb(140, 150, 170); m = Mood.Sleepy; }
            else if (engine.Waiting) { key = "wait"; c = Ui.Accents[0]; m = Mood.Hopeful; }
            else { key = "normal"; c = Ui.Accents[0]; m = Mood.Happy; }
            if (force || key != iconKey)
            {
                iconKey = key;
                SetIcon(c, m);
            }
            string tip = session != null ? "Fünfi – Session läuft" : "Fünfi – " + engine.Status(now);
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            if (tip != tipText)
            {
                tipText = tip;
                try { tray.Text = tip; } catch { }
            }
        }

        void SetIcon(Color c, Mood m)
        {
            try
            {
                int size = SystemInformation.SmallIconSize.Width;
                if (size < 16) size = 16;
                using (Bitmap bmp = Mascot.FaceBitmap(size, c, m))
                {
                    IntPtr h = bmp.GetHicon();
                    Icon ic = (Icon)Icon.FromHandle(h).Clone();
                    if (Native.IsWindows) Native.DestroyIcon(h);
                    Icon old = curIcon;
                    curIcon = ic;
                    tray.Icon = ic;
                    if (old != null) old.Dispose();
                }
            }
            catch (Exception ex)
            {
                Log.Error("Symbol", ex);
            }
        }

        // ---------- Menü im Infobereich ----------

        ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip m = new ContextMenuStrip();
            miStatus = new ToolStripMenuItem("…");
            miStatus.Enabled = false;
            m.Items.Add(miStatus);
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem now5 = new ToolStripMenuItem("5 Minuten – was soll ich tun?   (Strg+Alt+5)", null, delegate { ShowManual(); });
            now5.Font = new Font(now5.Font, FontStyle.Bold);
            m.Items.Add(now5);
            m.Items.Add(new ToolStripMenuItem("30 Sekunden zappeln", null, delegate { StartMicro(Reason.Manual); }));
            m.Items.Add(new ToolStripMenuItem("Fels in der Brandung   (Strg+Alt+F)", null, delegate { ShowAnchor(); }));
            m.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem pause = new ToolStripMenuItem("Pause");
            pause.DropDownItems.Add(new ToolStripMenuItem("30 Minuten", null, delegate { Pause(30); }));
            pause.DropDownItems.Add(new ToolStripMenuItem("1 Stunde", null, delegate { Pause(60); }));
            pause.DropDownItems.Add(new ToolStripMenuItem("2 Stunden", null, delegate { Pause(120); }));
            pause.DropDownItems.Add(new ToolStripMenuItem("Bis morgen früh", null, delegate { engine.PauseUntilTomorrow(DateTime.Now); SaveState(); UpdateTray(DateTime.Now, true); }));
            m.Items.Add(pause);
            miResume = new ToolStripMenuItem("Pause beenden", null, delegate { engine.Resume(); SaveState(); UpdateTray(DateTime.Now, true); });
            m.Items.Add(miResume);
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Mein 5-Minuten-Menü …", null, delegate { OpenSettings(2); }));
            m.Items.Add(new ToolStripMenuItem("Einstellungen …", null, delegate { OpenSettings(0); }));
            m.Items.Add(new ToolStripMenuItem("Verlauf …", null, delegate { OpenSettings(3); }));
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Beenden", null, delegate { ExitApp(); }));
            m.Opening += delegate
            {
                DateTime now = DateTime.Now;
                miStatus.Text = engine.Status(now) + "  ·  heute " + hist.StartsSince(DateTime.Today) + " Anläufe";
                miResume.Visible = now < engine.PausedUntil;
            };
            return m;
        }

        void Pause(int minutes)
        {
            engine.PauseFor(DateTime.Now, minutes);
            SaveState();
            UpdateTray(DateTime.Now, true);
        }

        // ---------- Anstupser ----------

        void OnDue(NudgeRequest req)
        {
            SaveState();
            ShowCard(req);
        }

        Color NextAccent()
        {
            int i;
            do { i = rnd.Next(Ui.Accents.Length); } while (i == lastAccent && Ui.Accents.Length > 1);
            lastAccent = i;
            return Ui.Accents[i];
        }

        Mood NextMood()
        {
            Mood[] pool = { Mood.Happy, Mood.Excited, Mood.Wink, Mood.Hopeful, Mood.Happy, Mood.Wink };
            Mood m;
            do { m = pool[rnd.Next(pool.Length)]; } while (m == lastMood);
            lastMood = m;
            return m;
        }

        void ShowManual()
        {
            if (session != null)
            {
                session.Activate();
                return;
            }
            if (card != null) return;
            NudgeRequest r = new NudgeRequest();
            r.Reason = Reason.Manual;
            r.At = DateTime.Now;
            ShowCard(r);
        }

        void ShowCard(NudgeRequest req)
        {
            if (card != null || session != null) return;
            try
            {
                menu.ReloadIfChanged();
                bool micro = req.Reason == Reason.Restless;
                MenuItem it = menu.Pick(rnd, req.Reason, hist, null, micro, DateTime.Now, req.ActiveMin);
                Color acc = NextAccent();
                NudgeCard c = new NudgeCard(req, it, acc, NextMood(), Texts.Headline(req, cfg, rnd), Texts.Subline(rnd),
                    Texts.Footer(req, rnd), null, cfg);
                c.Act += delegate(string a) { OnCardAction(c, a); };
                c.FormClosed += delegate { if (card == c) card = null; };
                card = c;
                cardAccent = acc;
                hist.Add(req.Reason, it, "angeboten", 0);
                c.ShowCard();
                if (req.Reason != Reason.Manual && cfg.SoundOn) Sound.Pop();
            }
            catch (Exception ex)
            {
                Log.Error("Anstupser anzeigen", ex);
                card = null;
            }
        }

        void ShowWelcome()
        {
            NudgeRequest r = new NudgeRequest();
            r.Reason = Reason.Welcome;
            string body = "Ich wohne unten rechts im Infobereich und stupse dich ab und zu an: "
                + cfg.SessionMin + " Minuten was anderes. Danach darfst du immer aufhören. "
                + "Ich starte mit Windows und bin still bei Vollbild, Calls und nachts.";
            NudgeCard c = new NudgeCard(r, null, Ui.Accents[0], Mood.Excited, "Hallo, ich bin Fünfi!", "Dein Anstupser für die 5-Minuten-Regel.",
                "Strg+Alt+5 holt mich jederzeit", body, cfg);
            c.AutoHideSec = 900;
            c.WobbleSec = 100000;
            c.Act += delegate(string a) { OnCardAction(c, a); };
            c.FormClosed += delegate { if (card == c) card = null; };
            card = c;
            c.ShowCard();
        }

        void CloseCard(NudgeCard c)
        {
            if (c == null) return;
            if (card == c) card = null;
            try { c.Close(); } catch { }
        }

        void OnCardAction(NudgeCard c, string a)
        {
            DateTime now = DateTime.Now;
            NudgeRequest req = c.Request;
            MenuItem it = c.Item;
            try
            {
                switch (a)
                {
                    case "start":
                        CloseCard(c);
                        StartSession(it, req.Reason, cardAccent);
                        break;
                    case "dice":
                        {
                            MenuItem n = menu.Pick(rnd, req.Reason, hist, it, it != null && it.IsMicro, now, req.ActiveMin);
                            c.ShuffleTo(n, menu.Decoys(rnd, 8, n.IsMicro));
                            break;
                        }
                    case "micro":
                        CloseCard(c);
                        if (req.Reason == Reason.Restless) ShowAnchor();
                        else StartMicro(req.Reason);
                        break;
                    case "pick":
                        ShowPickMenu(c);
                        break;
                    case "later15":
                        engine.Snooze(now, 15);
                        hist.Add(req.Reason, it, "später", 0);
                        CloseCard(c);
                        break;
                    case "later60":
                        engine.Snooze(now, 60);
                        hist.Add(req.Reason, it, "später", 0);
                        CloseCard(c);
                        break;
                    case "today":
                        engine.PauseUntilTomorrow(now);
                        hist.Add(req.Reason, it, "heute nicht", 0);
                        CloseCard(c);
                        UpdateTray(now, true);
                        break;
                    case "close":
                        if (req.Reason != Reason.Manual) engine.Ignored();
                        hist.Add(req.Reason, it, "weggeklickt", 0);
                        CloseCard(c);
                        break;
                    case "ignored":
                        if (req.Reason != Reason.Manual) engine.Ignored();
                        hist.Add(req.Reason, it, "ignoriert", 0);
                        CloseCard(c);
                        break;
                    case "try":
                        CloseCard(c);
                        ShowManual();
                        break;
                    case "settings":
                        CloseCard(c);
                        OpenSettings(0);
                        break;
                    case "ok":
                        CloseCard(c);
                        break;
                }
            }
            catch (Exception ex)
            {
                Log.Error("Aktion " + a, ex);
            }
            SaveState();
        }

        void ShowPickMenu(NudgeCard c)
        {
            ContextMenuStrip m = new ContextMenuStrip();
            ToolStripMenuItem head = new ToolStripMenuItem("Lieber was anderes:");
            head.Enabled = false;
            m.Items.Add(head);
            foreach (MenuItem alt in menu.Alternatives(rnd, c.Request.Reason, hist, c.Item, 5, DateTime.Now))
            {
                MenuItem chosen = alt;
                m.Items.Add(new ToolStripMenuItem(chosen.Category + ":  " + TextUtil.Clip(chosen.Text, 60), null, delegate
                {
                    c.SetItem(chosen);
                }));
            }
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add(new ToolStripMenuItem("Mein Menü bearbeiten …", null, delegate { OpenSettings(2); }));
            m.Show(Cursor.Position);
        }

        // ---------- Sessions ----------

        void StartMicro(Reason reason)
        {
            menu.ReloadIfChanged();
            MenuItem it = menu.Pick(rnd, reason, hist, null, true, DateTime.Now, 0);
            StartSession(it, reason, NextAccent());
        }

        void StartSession(MenuItem it, Reason reason, Color acc)
        {
            if (it == null) return;
            if (session != null)
            {
                session.Activate();
                return;
            }
            int nr = hist.TotalStarts + 1;
            SessionForm s = new SessionForm(it, acc, it.DurationSec(cfg), cfg, nr);
            s.Outcome += delegate(string outcome, int secs)
            {
                hist.Add(reason, it, outcome, secs);
                engine.SessionDone(DateTime.Now);
                SaveState();
            };
            s.FormClosed += delegate { if (session == s) session = null; UpdateTray(DateTime.Now, true); };
            hist.Add(reason, it, "gestartet", 0);
            session = s;
            s.ExternalIdleSec = lastIdle;
            s.ShowSession();
            UpdateTray(DateTime.Now, true);
            if (cfg.SoundOn) Sound.Start();
            if (cfg.SpeechOn)
            {
                int sec = it.DurationSec(cfg);
                string dur = sec % 60 == 0 ? (sec / 60 == 1 ? "eine Minute" : (sec / 60) + " Minuten") : sec + " Sekunden";
                List<StepInfo> plan = it.StepPlan(cfg);
                string first = plan.Count > 1 ? " " + plan.Count + " Schritte. Erster Schritt: " + TextUtil.Speakable(plan[0].Spoken) : "";
                Voice.Say("Los geht's. " + TextUtil.Speakable(it.Text) + ". " + dur + "." + first);
            }
        }

        void ShowAnchor()
        {
            if (anchor != null)
            {
                anchor.Activate();
                return;
            }
            AnchorForm a = new AnchorForm(2);
            a.FormClosed += delegate { if (anchor == a) anchor = null; };
            anchor = a;
            hist.Add(Reason.Manual, new MenuItem("Fels", "Fels in der Brandung", "", 30), "Fels", 30);
            a.ShowAnchor();
        }

        // ---------- Einstellungen ----------

        void OpenSettings(int tab)
        {
            if (settingsForm != null)
            {
                settingsForm.Activate();
                return;
            }
            SettingsForm f = new SettingsForm(cfg, menu, hist, tab, hk.Problem);
            f.Applied += delegate
            {
                Sound.Enabled = cfg.SoundOn;
                Voice.Enabled = cfg.SpeechOn;
                hk.Register(cfg.HotkeysOn);
                engine.NewTarget(1.0);
                UpdateTray(DateTime.Now, true);
            };
            f.FormClosed += delegate { settingsForm = null; };
            settingsForm = f;
            f.Show();
            f.Activate();
        }

        void ExitApp()
        {
            try
            {
                SaveState();
                tick.Stop();
                hk.Dispose();
                tray.Visible = false;
                tray.Dispose();
                Log.Info("Fünfi beendet");
            }
            catch
            {
            }
            ExitThread();
        }
    }
}
