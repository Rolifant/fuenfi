using System;
using System.Collections.Generic;
using System.IO;

namespace Fuenfi
{
    static class EngineTests
    {
        static int fails;

        static void Check(bool ok, string name)
        {
            Console.WriteLine((ok ? "  ok   " : "  FAIL ") + name);
            if (!ok) fails++;
        }

        class Sim
        {
            public Engine E;
            public DateTime T;
            public List<NudgeRequest> Got = new List<NudgeRequest>();
            public Snapshot S = new Snapshot();

            public Sim(Settings s, DateTime start)
            {
                E = new Engine(s, new Random(1));
                T = start;
                S.App = "excel";
                S.Window = 1;
                E.Due += delegate(NudgeRequest r) { Got.Add(r); };
            }

            public void Run(int seconds)
            {
                for (int i = 0; i < seconds; i++)
                {
                    T = T.AddSeconds(1);
                    E.Tick(T, S);
                }
            }
        }

        static Settings Base()
        {
            Settings s = new Settings();
            s.IntervalMin = 50;
            s.JitterPct = 0;
            s.GraceMin = 10;
            s.QuietOn = true;
            s.QuietFromMin = 21 * 60;
            s.QuietToMin = 8 * 60;
            s.DistractionMin = 12;
            s.MeetingMinMin = 10;
            return s;
        }

        static int Main()
        {
            Paths.DataDir = Path.GetTempPath();
            DateTime day = new DateTime(2026, 12, 17, 9, 0, 0);

            Console.WriteLine("Intervall + guter Moment");
            {
                Sim m = new Sim(Base(), day);
                m.Run(49 * 60);
                Check(m.Got.Count == 0, "vor 50 Min. kein Anstupser");
                m.Run(2 * 60);
                Check(m.Got.Count == 0 && m.E.Waiting, "fällig: wartet auf guten Moment");
                m.S.App = "outlook"; m.S.Window = 2;
                m.Run(1);
                Check(m.Got.Count == 1 && m.Got[0].Reason == Reason.Interval && m.Got[0].Breakpoint == "App-Wechsel", "App-Wechsel löst aus");
                Check(m.E.ActiveSec < 2, "Zähler zurückgesetzt");
            }
            {
                Sim m = new Sim(Base(), day);
                m.Run(50 * 60 + 9 * 60);
                Check(m.Got.Count == 0, "ohne Übergang: wartet bis Frist");
                m.Run(70);
                Check(m.Got.Count == 1 && m.Got[0].Breakpoint == "Zeit", "spätestens nach Frist");
            }
            {
                Sim m = new Sim(Base(), day);
                m.Run(51 * 60);
                m.S.IdleSec = 10;
                m.Run(1);
                Check(m.Got.Count == 0, "10 s ohne Eingabe: noch kein Übergang");
                m.S.IdleSec = 20;
                m.Run(1);
                Check(m.Got.Count == 1 && m.Got[0].Breakpoint == "Denkpause", "20 s Denkpause = guter Moment");
            }

            Console.WriteLine("Pausen und Stille");
            {
                Sim m = new Sim(Base(), day);
                m.Run(30 * 60);
                m.S.IdleSec = 6 * 60;
                m.Run(1);
                Check(m.E.ActiveSec == 0, "6 Min. weg = natürliche Pause, Zähler 0");
                m.S.IdleSec = 0;
                m.Run(45 * 60);
                Check(m.Got.Count == 0, "danach wieder volle 50 Min.");
            }
            {
                Sim m = new Sim(Base(), day);
                m.S.Busy = true;
                m.Run(80 * 60);
                Check(m.Got.Count == 0, "Vollbild: still");
                m.S.Busy = false;
                m.Run(2);
                Check(m.Got.Count == 1, "nach Vollbild sofort (Frist abgelaufen)");
            }
            {
                Sim m = new Sim(Base(), new DateTime(2026, 12, 17, 19, 30, 0));
                m.Run(80 * 60);
                Check(m.Got.Count == 1, "19:30 gestartet: einer vor der Ruhezeit");
                m.Run(150 * 60);
                Check(m.Got.Count == 1, "ab 21 Uhr Ruhezeit");
            }
            {
                Sim m = new Sim(Base(), day);
                m.E.PauseFor(day, 120);
                m.Run(100 * 60);
                Check(m.Got.Count == 0, "Pause 2 h hält");
                m.Run(25 * 60);
                Check(m.Got.Count == 1, "nach Pause wieder aktiv");
            }
            {
                Settings s = Base();
                s.IntervalMin = 5; s.MinGapMin = 5; s.MaxPerDay = 3; s.MeetingOn = false; s.DistractionOn = false; s.RestlessOn = false;
                Sim m = new Sim(s, day);
                m.Run(120 * 60);
                Check(m.Got.Count == 3, "Tageslimit 3 (" + m.Got.Count + ")");
                m.T = new DateTime(2026, 12, 18, 9, 0, 0);
                m.Run(20 * 60);
                Check(m.Got.Count > 3, "neuer Tag, neues Glück");
            }

            Console.WriteLine("Situationen");
            {
                Sim m = new Sim(Base(), day);
                m.S.MicActive = true;
                m.Run(25 * 60);
                Check(m.Got.Count == 0, "während Mikrofon still");
                m.S.MicActive = false;
                m.Run(15);
                Check(m.Got.Count == 0, "kurz nach Mikrofon-Ende noch nicht (Aussetzer)");
                m.Run(60);
                Check(m.Got.Count == 1 && m.Got[0].Reason == Reason.Meeting && m.Got[0].MeetingMin == 25, "Meeting-Ende erkannt (" + (m.Got.Count > 0 ? m.Got[0].Reason + "/" + m.Got[0].MeetingMin : "-") + ")");
            }
            {
                Sim m = new Sim(Base(), day);
                m.S.MicActive = true;
                m.Run(4 * 60);
                m.S.MicActive = false;
                m.Run(120);
                Check(m.Got.Count == 0, "kurzes Telefonat (4 Min.) zählt nicht");
            }
            {
                Sim m = new Sim(Base(), day);
                m.S.App = "firefox"; m.S.Title = "Katzenvideo - YouTube — Mozilla Firefox";
                m.Run(11 * 60);
                Check(m.Got.Count == 0, "11 Min. YouTube: noch nichts");
                m.Run(70);
                Check(m.Got.Count == 1 && m.Got[0].Reason == Reason.Distraction && m.Got[0].App == "YouTube", "nach 12 Min. Ablenkungs-Anstupser");
            }
            {
                Sim m = new Sim(Base(), day);
                m.S.App = "firefox"; m.S.Title = "YouTube";
                m.Run(6 * 60);
                m.S.Title = "Rechnung.pdf"; m.S.Window = 3;
                m.Run(60);
                m.S.Title = "YouTube"; m.S.Window = 1;
                m.Run(7 * 60);
                Check(m.Got.Count == 0, "Unterbrechung > 30 s setzt Ablenkungszähler zurück");
            }
            {
                Sim m = new Sim(Base(), day);
                for (int i = 0; i < 24; i++) { m.S.Window = 100 + i; m.S.App = i % 2 == 0 ? "excel" : "chrome"; m.Run(4); }
                Check(m.Got.Count == 1 && m.Got[0].Reason == Reason.Restless, "viele Fensterwechsel = Unruhe");
            }

            Console.WriteLine("Mikrofon-Dauernutzer");
            {
                Sim m = new Sim(Base(), day);
                m.S.MicActive = true; m.S.MicApps.Add("obs64");
                m.Run(61 * 60);
                Check(m.Got.Count == 1 && m.Got[0].Reason == Reason.Interval, "OBS hält Mikrofon offen: Anstupser kommen trotzdem");
            }
            {
                Sim m = new Sim(Base(), day);
                m.S.MicActive = true; m.S.MicApps.Add("obs64"); m.S.MicApps.Add("msteams");
                m.Run(61 * 60);
                Check(m.Got.Count == 0, "Teams-Call (neben OBS): still");
                m.S.MicApps.Remove("msteams");
                m.Run(60);
                Check(m.Got.Count == 1 && m.Got[0].Reason == Reason.Meeting, "Teams aus, OBS an: Meeting-Ende erkannt");
            }
            {
                Sim m = new Sim(Base(), day);
                m.S.MicActive = true; m.S.MicApps.Add("unbekannt");
                m.Run(4 * 3600 + 120);
                Check(m.Got.Count == 1, "unbekannter Dauernutzer: nach 4 h wieder Anstupser (" + m.Got.Count + ")");
            }
            Check(WinContext.ShortName("C:#Program Files#obs-studio#bin#64bit#obs64.exe", true) == "obs64", "Kurzname klassische App");
            Check(WinContext.ShortName("MSTeams_8wekyb3d8bbwe", false) == "msteams", "Kurzname Store-App");

            Console.WriteLine("Rückmeldungen");
            {
                Sim m = new Sim(Base(), day);
                m.Run(50 * 60 + 11 * 60);
                Check(m.Got.Count == 1, "erster Anstupser");
                m.E.Snooze(m.T, 15);
                m.Run(14 * 60);
                Check(m.Got.Count == 1, "Später (15): noch nicht");
                m.Run(2 * 60 + 11 * 60);
                Check(m.Got.Count == 2, "Später (15): kommt wieder");
            }
            {
                Sim m = new Sim(Base(), day);
                m.E.PauseUntilTomorrow(new DateTime(2026, 12, 17, 15, 0, 0));
                Check(m.E.PausedUntil == new DateTime(2026, 12, 18, 8, 0, 0), "Heute nicht mehr = bis morgen 08:00");
                Check(m.E.Status(new DateTime(2026, 12, 17, 15, 0, 0)).StartsWith("Pause bis morgen"), "Status zeigt Pause");
            }
            {
                Sim m = new Sim(Base(), day);
                m.E.UiBusy = true;
                m.Run(80 * 60);
                Check(m.Got.Count == 0, "kein Anstupser, solange Fenster offen");
            }

            Console.WriteLine("Menü");
            {
                TaskMenu tm = new TaskMenu();
                tm.Items = TaskMenu.Defaults();
                Random r = new Random(3);
                Dictionary<string, int> cnt = new Dictionary<string, int>();
                for (int i = 0; i < 4000; i++)
                {
                    MenuItem it = tm.Pick(r, Reason.Meeting, null, null, false, day, 0);
                    int n; cnt.TryGetValue(it.Category, out n); cnt[it.Category] = n + 1;
                    Check2(!it.IsMicro);
                }
                int bew, pap;
                cnt.TryGetValue("Bewegung", out bew); cnt.TryGetValue("Papierkram", out pap);
                Check(bew > pap * 4, "nach Meeting deutlich öfter Bewegung (" + bew + " vs. " + pap + " Papierkram)");
                MenuItem a = tm.Pick(r, Reason.Interval, null, null, true, day, 0);
                Check(a.IsMicro, "Zappeln-Auswahl liefert Mikrobewegung");
                List<MenuItem> alt = tm.Alternatives(r, Reason.Interval, null, tm.Items[0], 5, day);
                HashSet<string> cats = new HashSet<string>();
                foreach (MenuItem x in alt) cats.Add(x.Category);
                Check(alt.Count == 5 && cats.Count >= 4, "5 Alternativen aus verschiedenen Kategorien (" + cats.Count + ")");
                Check(tm.Items[0].Steps.Length == 5, "5-Dinge-Runde hat 5 Schritte");
                MenuItem p = MenuItem.Parse("#aus: Putzen | Fenster putzen | Eimer holen | 600");
                Check(p != null && !p.Enabled && p.Seconds == 600 && p.Step == "Eimer holen", "Menüzeile parsen");
                Check(MenuItem.Parse("# Kategorie | Idee | Kommentar") == null, "Kommentarzeile ignoriert");
            }

            Console.WriteLine("Schrittfolgen");
            {
                Settings st = new Settings();
                List<MenuItem> defs = TaskMenu.Defaults();
                MenuItem dehnen = defs.Find(delegate(MenuItem x) { return x.Text.StartsWith("Dehnen"); });
                List<StepInfo> plan = dehnen.StepPlan(st);
                Check(plan.Count == 12 && dehnen.DurationSec(st) == 300, "Dehnen: 12 Schritte, 300 s (" + plan.Count + ", " + dehnen.DurationSec(st) + ")");
                Check(plan[1].Title == "Nacken links" && plan[1].Seconds == 25 && plan[1].Start == 25 && plan[1].Text.StartsWith("Kopf zur linken"), "Dehnen: Titel, Dauer, Start, Anleitung");
                Check(plan[9].Title == "Hüfte rechts" && plan[9].Seconds == 30, "Dehnen: Hüfte 30 s");
                MenuItem runde = defs[0];
                Check(runde.StepPlan(st).Count == 5 && runde.StepPlan(st)[4].Start == 240 && runde.DurationSec(st) == 300, "5-Dinge-Runde: 5 × 60 s");
                st.SessionMin = 10;
                Check(runde.DurationSec(st) == 600 && dehnen.DurationSec(st) == 300, "Session 10 Min.: Runde skaliert, Dehnen bleibt bei festen Zeiten");
                st.SessionMin = 5;
                MenuItem mix = new MenuItem("Test", "Mix", "A: eins (100 s) > B: zwei > C: drei", 0);
                List<StepInfo> mp = mix.StepPlan(st);
                Check(mp[0].Seconds == 100 && mp[1].Seconds == 100 && mp[2].Seconds == 100 && mix.DurationSec(st) == 300, "gemischt: Rest wird aufgeteilt");
                StepInfo one = MenuItem.ParseStep("Fenster auf: weit öffnen (20 Sek.)");
                Check(one.Title == "Fenster auf" && one.Text == "Weit öffnen" && one.Seconds == 20, "Schritt mit „Sek.“ parsen");
                Check(MenuItem.ParseStep("Dinge ohne Platz (ab in eine Kiste)").Seconds == 0, "Klammertext ohne Zeit ist keine Dauer");
                int multi = 0;
                foreach (MenuItem d in defs) if (d.Steps.Length > 1) multi++;
                Check(multi >= 25, "Standard-Ideen mit Schrittfolge: " + multi);
            }
            Console.WriteLine("Menü-Update 1.0 → 2");
            {
                TaskMenu tm = new TaskMenu();
                tm.Items.Add(new MenuItem("Bewegung", "Dehnen: Nacken, Schultern, Rücken, Hüfte", "Arme über den Kopf strecken", 0));
                tm.Items.Add(new MenuItem("Putzen", "Klo kurz putzen", "Mein eigener Schritt", 0));
                MenuItem off = new MenuItem("Aufräumen", "Spülmaschine ausräumen", "Nur das Besteck", 0);
                off.Enabled = false;
                tm.Items.Add(off);
                int n = tm.Upgrade();
                Check(n == 2 && tm.Items[0].Steps.Length == 12, "unveränderte Standard-Ideen bekommen die Schrittfolge");
                Check(tm.Items[1].Step == "Mein eigener Schritt", "eigene Änderung bleibt");
                Check(!tm.Items[2].Enabled && tm.Items[2].Steps.Length == 4, "abgeschaltete Idee bleibt abgeschaltet");
            }

            Console.WriteLine("Training: Regeln, Rhythmus, Gruppen, Steigerung");
            {
                Settings st = new Settings();
                List<MenuItem> defs = TaskMenu.Defaults();
                MenuItem wand = defs.Find(delegate(MenuItem x) { return x.Text == "Wandsitz"; });
                MenuItem plank = defs.Find(delegate(MenuItem x) { return x.Text.StartsWith("Unterarmstütz"); });
                Check(wand != null && plank != null, "Standard: Wandsitz und Plank vorhanden");
                Check(wand.MinDays == 2 && wand.MaxDays == 3 && wand.Group == "Beine" && wand.HoldStart == 20 && wand.HoldMax == 60 && wand.HoldStep == 5, "Regeln Wandsitz gelesen");
                Check(plank.Group == "Rumpf" && plank.HoldStart == 15, "Regeln Plank gelesen");
                MenuItem back = MenuItem.Parse(wand.ToLine());
                Check(back.RulesText == "Abstand=2-3; Gruppe=Beine; Halten=20-60+5" && back.Step == wand.Step && back.Seconds == 0, "Zeile mit Regeln: hin und zurück (" + back.RulesText + ")");
                Check(MenuItem.Parse("Bewegung | Alt | A > B | 120").RulesText == "" && MenuItem.Parse("Bewegung | Alt | A > B | 120").Seconds == 120, "alte Zeilen ohne Regeln bleiben gültig");
                Check(wand.HoldSteps == 3, "Wandsitz: 3 Halte-Sätze");
                List<StepInfo> wp = wand.StepPlan(st);
                Check(wp.Count == 7 && wp[1].IsHold && wp[1].Seconds == 20 && wp[1].Title == "Satz 1" && wand.DurationSec(st) == 258, "Wandsitz bei 20 s: 258 s gesamt (" + wand.DurationSec(st) + ")");
                Check(wp[1].SpokenFull.EndsWith("20 Sekunden halten."), "Ansage mit Haltezeit");
                wand.CurrentHold = 35;
                Check(wand.StepPlan(st)[3].Seconds == 35 && wand.DurationSec(st) == 303, "Haltezeit 35 s wirkt auf alle Sätze");
                wand.CurrentHold = 0;
                Check(!wand.IsMicro && !plank.IsMicro, "Training ist keine Mikrobewegung");

                // Steigerung
                Check(TrainingLog.Progress(wand, 20, "passt", false) == 25, "passt: +5");
                Check(TrainingLog.Progress(wand, 20, "leicht", false) == 30, "leicht: +10");
                Check(TrainingLog.Progress(wand, 20, "unbewertet", false) == 25, "unbewertet zählt wie passt");
                Check(TrainingLog.Progress(wand, 30, "hart", false) == 30, "hart: bleibt");
                Check(TrainingLog.Progress(wand, 30, "hart", true) == 25, "zweimal hart: −5");
                Check(TrainingLog.Progress(wand, 20, "abgebrochen", true) == 20, "nie unter den Startwert");
                Check(TrainingLog.Progress(wand, 58, "leicht", false) == 60, "nie über das Ziel");

                // Tagebuch und Rhythmus
                string tf = Path.Combine(Path.GetTempPath(), "fuenfi-training-test.csv");
                if (File.Exists(tf)) File.Delete(tf);
                TrainingLog tl = TrainingLog.Load(tf);
                MenuItem knie = new MenuItem("Training", "Kniebeugen-Test", "A > B", 0);
                knie.ParseRules("Abstand=2-3; Gruppe=beine");
                List<MenuItem> items = new List<MenuItem>();
                items.Add(wand);
                items.Add(plank);
                items.Add(knie);
                DateTime mon = new DateTime(2026, 12, 21, 10, 0, 0);
                Dictionary<string, TrainingStatus> s0 = tl.Compute(items, mon);
                Check(s0[wand.Key].Due && s0[wand.Key].Never && s0[wand.Key].Note == "bereit" && wand.CurrentHold == 20, "noch nie: bereit, 20 s");
                TrainingEntry e1 = tl.Record(wand, 20, 3, 3, "passt", mon);
                Check(e1.NextHold == 25, "nach „passt“: nächstes Mal 25 s");
                Dictionary<string, TrainingStatus> s1 = tl.Compute(items, mon.AddHours(2));
                Check(s1[wand.Key].DoneToday && s1[wand.Key].Blocked && wand.CurrentHold == 25, "Montag: erledigt, gesperrt, 25 s");
                Check(s1[wand.Key].Note == "heute erledigt, wieder ab übermorgen", "Hinweis: " + s1[wand.Key].Note);
                Check(TrainingLog.Day(mon.AddDays(4), mon) == "Fr 25.12." && TrainingLog.Day(mon.AddDays(-1), mon) == "gestern", "Tagesnamen");
                Dictionary<string, TrainingStatus> s2 = tl.Compute(items, mon.AddDays(1));
                Check(s2[wand.Key].Blocked && s2[wand.Key].Note == "Erholung, wieder ab morgen", "Dienstag: Erholung (" + s2[wand.Key].Note + ")");
                Check(s2[knie.Key].Blocked && s2[knie.Key].LastBy == "Wandsitz" && s2[knie.Key].Note == "Erholung nach Wandsitz, wieder ab morgen", "Gruppe Beine: Kniebeugen auch gesperrt (" + s2[knie.Key].Note + ")");
                Check(s2[plank.Key].Due && !s2[plank.Key].Blocked, "Rumpf unberührt");
                Dictionary<string, TrainingStatus> s3 = tl.Compute(items, mon.AddDays(2));
                Check(s3[wand.Key].Due && !s3[wand.Key].LastChance && s3[wand.Key].Note == "dran, spätestens morgen", "Mittwoch: dran (" + s3[wand.Key].Note + ")");
                Dictionary<string, TrainingStatus> s4 = tl.Compute(items, mon.AddDays(3));
                Check(s4[wand.Key].LastChance && s4[wand.Key].Note == "heute dran", "Donnerstag: letzter Tag");
                Dictionary<string, TrainingStatus> s5 = tl.Compute(items, mon.AddDays(5));
                Check(s5[wand.Key].Overdue && s5[wand.Key].Note == "heute dran", "Samstag: wieder dran, ohne Vorwurf");

                // Auswahl: gesperrt nie, fällig mit Vorrang
                TaskMenu tm = new TaskMenu();
                tm.Items = new List<MenuItem>(TaskMenu.Defaults());
                tm.Items.Add(knie);
                Random rr = new Random(5);
                tm.TrainingState = tl.Compute(tm.Items, mon.AddDays(1));
                bool picked = false;
                for (int i = 0; i < 600; i++)
                {
                    MenuItem x = tm.Pick(rr, Reason.Manual, null, null, false, mon.AddDays(1), 0);
                    if (x.Text == "Wandsitz" || x.Text == "Kniebeugen-Test") picked = true;
                }
                Check(!picked, "in der Erholung nie vorgeschlagen");
                History hh = new History();
                MenuItem due1 = tm.DueTraining(rr, hh, mon.AddDays(1));
                Check(due1 != null && due1.Text.StartsWith("Unterarmstütz"), "Dienstag: Plank hat Vorrang");
                tm.TrainingState = tl.Compute(tm.Items, mon.AddDays(3));
                MenuItem due2 = tm.DueTraining(rr, hh, mon.AddDays(3));
                Check(due2 != null && due2.Text == "Wandsitz", "Donnerstag: Wandsitz (letzter Tag) vor Plank (" + (due2 == null ? "-" : due2.Text) + ")");
                hh.LastOffered[due2.Key] = mon.AddDays(3).AddHours(-1);
                MenuItem due3 = tm.DueTraining(rr, hh, mon.AddDays(3));
                Check(due3 == null || due3.Text != "Wandsitz", "vor 1 h angeboten: kein erneuter Vorrang");
                Check(tm.DueTraining(rr, new History(), mon.AddDays(3).Date.AddHours(22)) == null, "abends kein Trainings-Vorrang");

                // Von Hand
                tl.SetHold(wand, 40, mon.AddDays(3));
                tl.Compute(items, mon.AddDays(3));
                Check(wand.CurrentHold == 40 && tl.LastDay(wand) == mon.Date, "Haltezeit von Hand: 40 s, zählt nicht als Trainingstag");
                tl.Record(plank, tl.CurrentHold(plank), 0, 3, "ohne Fünfi", mon.AddDays(2));
                TrainingLog tl2 = TrainingLog.Load(tf);
                Check(tl2.Entries.Count == 3 && tl2.CurrentHold(wand) == 40 && tl2.LastDay(plank) == mon.AddDays(2).Date, "Tagebuch aus Datei");
                Check(tl2.CurrentHold(plank) == 15, "ohne Fünfi: Haltezeit bleibt");
                Check(tl2.RemoveDay(plank, mon.AddDays(2)) == 1 && TrainingLog.Load(tf).LastDay(plank) == DateTime.MinValue, "Eintrag zurücknehmen");
                File.Delete(tf);

                // Menü-Update 2 → 3
                TaskMenu up = new TaskMenu();
                up.Items.Add(new MenuItem("Aufräumen", "Eins", "x", 0));
                up.Items.Add(new MenuItem("Bewegung", "Zwei", "y", 0));
                up.Items.Add(new MenuItem("Papierkram", "Drei", "z", 0));
                int added = up.AddNewDefaults(2);
                Check(added == 2 && up.Items[2].Text == "Wandsitz" && up.Items[3].Text.StartsWith("Unterarmstütz") && up.Items[4].Text == "Drei", "Update: Trainings nach Bewegung eingefügt");
                Check(up.AddNewDefaults(2) == 0 && up.AddNewDefaults(3) == 0, "Update: keine Doppelten");
            }

            Console.WriteLine("Takt: Ansagen im Rhythmus");
            {
                Settings st = new Settings();
                Beat b = Beat.Parse("10×: runter 2, # 2");
                Check(b != null && b.Reps == 10 && b.Phases.Count == 2 && Math.Abs(b.Cycle - 4) < 1e-9 && Math.Abs(b.Length - 40) < 1e-9, "Takt gelesen: 10 × (runter 2, # 2)");
                Check(b.Phases[1].Word(7) == "7" && b.Phases[0].Word(7) == "runter", "# wird zur Zahl");
                Beat b2 = Beat.Parse("einatmen 4; ausatmen 6");
                Check(b2 != null && b2.Reps == 0 && Math.Abs(b2.Cycle - 10) < 1e-9, "ohne Wiederholungszahl: läuft bis Schrittende");
                Beat b3 = Beat.Parse("3x hoch 1, halten 3, fallen lassen 2");
                Check(b3 != null && b3.Reps == 3 && b3.Phases[2].Text == "fallen lassen" && Math.Abs(b3.Cycle - 6) < 1e-9, "3x ohne Doppelpunkt, Phase mit zwei Wörtern");
                Check(Beat.Parse("15×: # 1, runter 1.2") != null && Math.Abs(Beat.Parse("15×: # 1, runter 1.2").Cycle - 2.2) < 1e-9, "Dezimalpunkt");
                Check(Beat.Parse("runter, hoch") == null && Beat.Parse("") == null && Beat.Parse("a 0.1") == null, "ungültige Takte werden ignoriert");
                Check(b.Words().Count == 11 && b.Words().Contains("10") && b.Words().Contains("runter"), "Ansagen für den Zwischenspeicher: runter + 1…10");
                StepInfo si = MenuItem.ParseStep("Kniebeugen 1: 10-mal, Po nach hinten {10×: runter 2, # 2} (45 s)");
                Check(si.Title == "Kniebeugen 1" && si.Text == "10-mal, Po nach hinten" && si.Seconds == 45 && si.Explicit && si.Beat != null && si.Beat.Reps == 10, "Schritt: Takt entfernt, Dauer erkannt (" + si.Text + ")");
                Check(si.Spoken.IndexOf('{') < 0 && si.SpokenFull.IndexOf("runter 2") < 0, "Takt wird nicht vorgelesen");

                List<MenuItem> defs = TaskMenu.Defaults();
                MenuItem knie = defs.Find(delegate(MenuItem x) { return x.Text.StartsWith("Kniebeugen und Wadenheben"); });
                List<StepInfo> kp = knie.StepPlan(st);
                double lead0 = TextUtil.SpeechSeconds("Los geht's. " + knie.Text + ". Etwa 5 Minuten. 9 Schritte. Erster Schritt: " + kp[0].Spoken);
                Check(kp[0].Beat != null && kp[0].Seconds >= lead0 + 40, "Kniebeugen 1: Zeit für Ansage + 10 Wiederholungen (" + kp[0].Seconds + " s)");
                bool fits = true;
                for (int i = 1; i < kp.Count; i++)
                    if (kp[i].Beat != null && kp[i].Beat.Reps > 0 && kp[i].Seconds < TextUtil.SpeechSeconds(kp[i].SpokenFull) + kp[i].Beat.Length) fits = false;
                Check(fits, "alle Takt-Schritte passen in ihre Dauer");
                int kd = knie.DurationSec(st);
                Check(kd >= 300 && kd <= 420, "Kniebeugen/Wadenheben insgesamt " + kd + " s");
                MenuItem zehen = defs.Find(delegate(MenuItem x) { return x.Text.StartsWith("Zehen in den Schuhen"); });
                Check(zehen.IsMicro && zehen.SingleBeat != null && zehen.SingleBeat.Reps == 10 && zehen.StepDisplay == "10-mal, ganz unauffällig", "Zappeln: Takt für den einzigen Schritt, Anzeige ohne Klammern");
                Check(zehen.DurationSec(st) >= 30 && zehen.DurationSec(st) <= 35, "Zappeln bleibt bei etwa 30 s (" + zehen.DurationSec(st) + ")");
                MenuItem wand = defs.Find(delegate(MenuItem x) { return x.Text == "Wandsitz"; });
                Check(wand.StepPlan(st)[0].Beat != null && wand.StepDisplay.IndexOf("(H)") < 0 && wand.StepDisplay.IndexOf('{') < 0, "Wandsitz: Aufwärmen im Takt, Anzeige ohne (H) und {…}");
                Check(knie.BeatWords().Contains("runter") && knie.BeatWords().Contains("15") && knie.BeatWords().Contains("halten"), "Ansagen einer Idee gesammelt");

                // Update 3 → 4: unveränderte Standard-Schritte bekommen den Takt, eigene bleiben
                TaskMenu up = new TaskMenu();
                up.Items.Add(new MenuItem("Bewegung", "Kniebeugen und Wadenheben im Wechsel", "Kniebeugen 1: 10-mal, Po nach hinten, Knie über den Füßen (45 s) > Wadenheben 1: 15-mal auf die Zehenspitzen und langsam ab (35 s) > Pause: locker ausschütteln (20 s) > Kniebeugen 2: 10-mal, ruhig und gleichmäßig (45 s) > Wadenheben 2: 15-mal, oben kurz halten (35 s) > Pause: locker ausschütteln (20 s) > Kniebeugen 3: 10-mal, so tief wie es angenehm ist (45 s) > Wadenheben 3: 15-mal (35 s) > Ausklang: ein paar Schritte gehen, durchatmen (20 s)", 0));
                up.Items.Add(new MenuItem("Zappeln", "Bauch anspannen und lösen", "5-mal", 0));
                up.Items.Add(new MenuItem("Zappeln", "Fäuste ballen und öffnen", "Meine eigene Variante", 0));
                MenuItem wv = new MenuItem("Training", "Wandsitz", "Aufwärmen: 10 lockere Kniebeugen, Beine ausschütteln (40 s) > Satz 1: Rücken an die Wand, Füße schulterbreit vor dem Körper, so tief rutschen, dass die Knie über den Fersen bleiben. Anfangs gern weniger tief als 90 Grad. Ruhig weiteratmen (H) > Pause: aufstehen, Beine locker ausschütteln (60 s) > Satz 2: wieder an die Wand, gleiche Position, weiteratmen, nicht pressen (H) > Pause: ein paar Schritte gehen (60 s) > Satz 3: letzter Satz, gleichmäßig atmen (H) > Lockern: Oberschenkel vorn dehnen, Ferse zum Po, je Seite 15 Sekunden (30 s)", 0);
                wv.ParseRules("Abstand=2-3; Gruppe=Beine; Halten=20-60+5");
                up.Items.Add(wv);
                int nb = up.UpgradeBeats();
                Check(nb == 3, "Update: 3 Ideen bekommen den Takt (" + nb + ")");
                Check(up.Items[0].Step.IndexOf("{10×: runter 2, # 2}") > 0 && up.Items[1].SingleBeat != null && up.Items[2].Step == "Meine eigene Variante", "eigene Schritte bleiben unverändert");
                Check(up.Items[3].RulesText == "Abstand=2-3; Gruppe=Beine; Halten=20-60+5" && up.Items[3].Step.StartsWith("Aufwärmen: 10 lockere Kniebeugen, danach"), "Trainingsregeln bleiben beim Update erhalten");
                Check(up.UpgradeBeats() == 0, "Update: kein zweites Mal");
            }

            Console.WriteLine(fails == 0 ? "\nALLE TESTS OK" : "\n" + fails + " FEHLER");
            return fails == 0 ? 0 : 1;
        }

        static void Check2(bool ok)
        {
            if (!ok) { fails++; Console.WriteLine("  FAIL Mikro in Hauptauswahl"); }
        }
    }
}
