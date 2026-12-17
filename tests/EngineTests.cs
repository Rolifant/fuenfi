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

            Console.WriteLine(fails == 0 ? "\nALLE TESTS OK" : "\n" + fails + " FEHLER");
            return fails == 0 ? 0 : 1;
        }

        static void Check2(bool ok)
        {
            if (!ok) { fails++; Console.WriteLine("  FAIL Mikro in Hauptauswahl"); }
        }
    }
}
