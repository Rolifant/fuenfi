using System;
using System.Collections.Generic;

namespace Fuenfi
{
    /// <summary>
    /// Wechselnde Texte: Gleich aussehende Hinweise nutzen sich schnell ab,
    /// wechselnde deutlich langsamer (Vance/Anderson u. a., „polymorphe“ Warnungen).
    /// </summary>
    static class Texts
    {
        static readonly Dictionary<string, int> last = new Dictionary<string, int>();

        static readonly string[] Interval =
        {
            "Pssst … Lust auf {s} Minuten was anderes?",
            "Du bist seit {a} Minuten am Bildschirm. Kleiner Ausflug?",
            "Mini-Mission gefällig?",
            "Nur {s} Minuten. Ich zähle mit.",
            "Zeit für einen kleinen Seitenwechsel?",
            "Dein Stuhl hätte gern {s} Minuten frei.",
            "Wie wär's mit {s} Minuten echter Welt?",
            "Kurz aufstehen? Die Ideen laufen nicht weg.",
            "{s} Minuten. Nicht perfekt – nur anfangen.",
            "Ich hab da was Kleines für dich.",
            "Pause mit Ergebnis? {s} Minuten reichen.",
            "{a} Minuten am Stück. Respekt! Und jetzt kurz was anderes?",
            "Klitzekleiner Vorschlag:",
            "Bock auf einen {s}-Minuten-Sprint?",
            "Kurzer Tapetenwechsel?",
            "Ein Ding, {s} Minuten, dann bist du frei.",
            "Hallo du. Kleiner Anstupser von mir.",
            "Gerade ein guter Moment für {s} Minuten?"
        };

        static readonly string[] Meeting =
        {
            "Meeting überstanden! Kurz die Beine lockern?",
            "Call vorbei. {s} Minuten durchlüften?",
            "Das Gespräch ist rum. Jetzt kurz du.",
            "Nach so viel Reden: {s} Minuten Bewegung?",
            "Geschafft! Kleine Belohnung gefällig?"
        };

        static readonly string[] Distraction =
        {
            "{m} Minuten {app}. Alles gut – Lust auf {s} Minuten was Handfestes?",
            "{app} läuft dir nicht weg. {s} Minuten echte Welt?",
            "Kurz raus aus dem {app}-Strudel?",
            "{app} seit {m} Minuten. Wie wär's mit einem kleinen Gegenprogramm?",
            "Kleine {app}-Pause mit Ergebnis?"
        };

        static readonly string[] Restless =
        {
            "Ganz schön viel Hin und Her gerade. 30 Sekunden zappeln?",
            "Viele Fenster, viel im Kopf? Kurz den Fels machen?",
            "Hibbelig? Gib der Energie kurz ein Ventil.",
            "Kopf auf Hochtouren? Erst kurz bewegen, dann weiter."
        };

        static readonly string[] Manual =
        {
            "Super, du willst! Wie wär's damit?",
            "Auf geht's – ich hätte da was:",
            "Gute Entscheidung. Mein Vorschlag:",
            "Du sagst los, ich sag was:"
        };

        static readonly string[] Sub =
        {
            "Danach darfst du sofort aufhören. Ehrenwort.",
            "Schlecht anfangen ist ausdrücklich erlaubt.",
            "Es zählt der Anlauf, nicht das Ergebnis.",
            "Fertig werden ist optional.",
            "Nur der erste Schritt. Der Rest ist Bonus.",
            "Kein Plan nötig. Einfach loslegen.",
            "Perfekt ist hier verboten. Anfangen reicht."
        };

        static readonly string[] EndHead =
        {
            "Geschafft!", "Zack – erledigt!", "Das war's schon!", "Stark!", "Läuft bei dir!", "Anlauf geschafft!"
        };

        static readonly string[] EndSub =
        {
            "Du darfst jetzt aufhören. Oder weitermachen, wenn's gerade läuft.",
            "Aufhören ist völlig okay. Weitermachen auch.",
            "Fertig oder nicht – der Anfang ist gemacht.",
            "Wenn du im Flow bist: einfach weiter. Sonst: Feierabend für die Aufgabe."
        };

        static readonly string[] Tips =
        {
            "Tipp: Strg+Alt+5 holt mich jederzeit.",
            "Tipp: Strg+Alt+F startet den Fels in der Brandung.",
            "Tipp: Rechtsklick auf mich im Infobereich für Pause und Menü.",
            "Tipp: Mein Menü kannst du unter Einstellungen selbst füllen."
        };

        static string Pick(string pool, string[] arr, Random r)
        {
            int prev;
            if (!last.TryGetValue(pool, out prev)) prev = -1;
            int i = r.Next(arr.Length);
            if (arr.Length > 1 && i == prev) i = (i + 1 + r.Next(arr.Length - 1)) % arr.Length;
            last[pool] = i;
            return arr[i];
        }

        static string Fill(string t, NudgeRequest q, Settings s)
        {
            return t.Replace("{s}", s.SessionMin.ToString())
                    .Replace("{a}", Math.Max(1, q.ActiveMin).ToString())
                    .Replace("{m}", Math.Max(1, q.AppMin).ToString())
                    .Replace("{app}", q.App ?? "");
        }

        public static string Headline(NudgeRequest q, Settings s, Random r)
        {
            switch (q.Reason)
            {
                case Reason.Meeting: return Fill(Pick("meet", Meeting, r), q, s);
                case Reason.Distraction: return Fill(Pick("dist", Distraction, r), q, s);
                case Reason.Restless: return Fill(Pick("rest", Restless, r), q, s);
                case Reason.Manual: return Fill(Pick("man", Manual, r), q, s);
                default:
                    string h = Pick("int", Interval, r);
                    if (h.Contains("{a}") && q.ActiveMin < 15) h = Interval[0];
                    return Fill(h, q, s);
            }
        }

        static readonly string[] TrainingHead =
        {
            "Heute ist Trainingstag.",
            "Deine Muskeln sind wieder erholt.",
            "Zeit für ein bisschen Kraft?",
            "Kurz stark sein?",
            "Dein Training wäre wieder dran."
        };

        public static string TrainingHeadline(Random r)
        {
            return Pick("train", TrainingHead, r);
        }

        public static string Subline(Random r)
        {
            return Pick("sub", Sub, r);
        }

        public static string Footer(NudgeRequest q, Random r)
        {
            switch (q.Reason)
            {
                case Reason.Interval:
                    string why = q.Breakpoint == "App-Wechsel" ? " · guter Moment: App-Wechsel"
                               : q.Breakpoint == "Denkpause" ? " · guter Moment: kurze Denkpause" : "";
                    return Math.Max(1, q.ActiveMin) + " Min. aktiv am PC" + why;
                case Reason.Meeting: return "Mikrofon war " + q.MeetingMin + " Min. an";
                case Reason.Distraction: return q.App + " seit " + Math.Max(1, q.AppMin) + " Min. vorne";
                case Reason.Restless: return q.Switches + " Fensterwechsel in 2 Minuten";
                default: return Pick("tip", Tips, r);
            }
        }

        public static string EndHeadline(Random r)
        {
            return Pick("endh", EndHead, r);
        }

        public static string EndSubline(Random r)
        {
            return Pick("ends", EndSub, r);
        }

        public static bool IsMilestone(int n)
        {
            int[] m = { 1, 5, 10, 25, 50, 75, 100, 150, 200, 250, 300, 400, 500, 750, 1000 };
            return Array.IndexOf(m, n) >= 0;
        }

        public static string Milestone(int n)
        {
            if (n == 1) return "Dein allererster Anlauf mit mir!";
            return "Das war dein " + n + ". Anlauf!";
        }
    }
}
