using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fuenfi
{
    /// <summary>Stand einer Idee mit Regeln (Rhythmus, Muskelgruppe, Haltezeit) an einem Tag.</summary>
    class TrainingStatus
    {
        public bool HasRule;                         // Rhythmus vorhanden
        public bool Never;                           // noch nie gemacht (Gruppe eingeschlossen)
        public DateTime LastDay = DateTime.MinValue; // letzter Trainingstag dieser Idee bzw. ihrer Gruppe
        public string LastBy = "";                   // welche Idee der Gruppe zuletzt
        public bool DoneToday;                       // diese Idee heute erledigt
        public bool Blocked, Due, LastChance, Overdue;
        public DateTime NextFrom, NextUntil;
        public int Hold;
        public int Sets;
        public string Note = "";                     // kurz für Karte und Menü
    }

    class TrainingEntry
    {
        public DateTime At;
        public string Category = "";
        public string Task = "";
        public int Hold, Sets, Planned, NextHold;
        public string Rating = "";

        public string Key
        {
            get { return (Category + "|" + Task).ToLowerInvariant(); }
        }

        /// <summary>Zählt als Trainingstag (eine reine Anpassung der Haltezeit nicht).</summary>
        public bool Counts
        {
            get { return Rating != "angepasst"; }
        }
    }

    /// <summary>
    /// Trainingstagebuch in training.csv. Daraus ergeben sich letzter Trainingstag, Erholung und die nächste Haltezeit.
    /// Bewertungen: leicht, passt, hart, unbewertet, abgebrochen, erledigt, ohne Fünfi, angepasst.
    /// </summary>
    class TrainingLog
    {
        public readonly List<TrainingEntry> Entries = new List<TrainingEntry>();
        string path;

        public static string DefaultPath
        {
            get { return Paths.Data("training.csv"); }
        }

        public static TrainingLog Load()
        {
            return Load(DefaultPath);
        }

        public static TrainingLog Load(string file)
        {
            TrainingLog t = new TrainingLog();
            t.path = file;
            try
            {
                if (!File.Exists(file)) return t;
                foreach (string line in File.ReadAllLines(file, Encoding.UTF8))
                {
                    string[] p = line.Split(';');
                    if (p.Length < 9 || p[0] == "Datum") continue;
                    DateTime at;
                    if (!DateTime.TryParseExact(p[0] + " " + p[1], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) continue;
                    TrainingEntry e = new TrainingEntry();
                    e.At = at;
                    e.Category = p[2];
                    e.Task = p[3];
                    int.TryParse(p[4], out e.Hold);
                    int.TryParse(p[5], out e.Sets);
                    int.TryParse(p[6], out e.Planned);
                    e.Rating = p[7];
                    int.TryParse(p[8], out e.NextHold);
                    t.Entries.Add(e);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Trainingstagebuch lesen", ex);
            }
            return t;
        }

        void Save()
        {
            try
            {
                StringBuilder b = new StringBuilder();
                b.AppendLine("Datum;Uhrzeit;Kategorie;Idee;Haltezeit;Sätze;von;Bewertung;Nächste Haltezeit");
                foreach (TrainingEntry e in Entries) b.AppendLine(Line(e));
                File.WriteAllText(path, b.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex)
            {
                Log.Error("Trainingstagebuch schreiben", ex);
            }
        }

        static string Line(TrainingEntry e)
        {
            return e.At.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ";" + e.At.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                + ";" + Clean(e.Category) + ";" + Clean(e.Task) + ";" + e.Hold + ";" + e.Sets + ";" + e.Planned + ";" + e.Rating + ";" + e.NextHold;
        }

        static string Clean(string s)
        {
            return (s ?? "").Replace(';', ',').Replace('\r', ' ').Replace('\n', ' ');
        }

        void Append(TrainingEntry e)
        {
            Entries.Add(e);
            try
            {
                bool header = !File.Exists(path);
                StringBuilder b = new StringBuilder();
                if (header) b.AppendLine("Datum;Uhrzeit;Kategorie;Idee;Haltezeit;Sätze;von;Bewertung;Nächste Haltezeit");
                b.AppendLine(Line(e));
                File.AppendAllText(path, b.ToString(), header ? new UTF8Encoding(true) : new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Error("Trainingstagebuch schreiben", ex);
            }
        }

        // ---------------- Auswertung ----------------

        TrainingEntry LastCounted(string key)
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
                if (Entries[i].Key == key && Entries[i].Counts) return Entries[i];
            return null;
        }

        TrainingEntry LastAny(string key)
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
                if (Entries[i].Key == key) return Entries[i];
            return null;
        }

        static int MaxHold(MenuItem it)
        {
            return Math.Max(it.HoldStart, it.HoldMax);
        }

        /// <summary>Haltezeit für die nächste Einheit (aus dem Tagebuch, sonst Startwert).</summary>
        public int CurrentHold(MenuItem it)
        {
            if (!it.HasHold) return 0;
            TrainingEntry e = LastAny(it.Key);
            int h = e != null && e.NextHold > 0 ? e.NextHold : it.HoldStart;
            return Math.Max(5, Math.Min(MaxHold(it), h));
        }

        /// <summary>Steigerung: leicht +2 Stufen, passt/unbewertet +1, hart oder abgebrochen bleibt (zweimal hintereinander: −1).</summary>
        public static int Progress(MenuItem it, int hold, string rating, bool prevHard)
        {
            if (!it.HasHold) return 0;
            int max = MaxHold(it);
            if (it.HoldMax <= it.HoldStart) return Math.Max(5, Math.Min(max, hold));
            int step = Math.Max(1, it.HoldStep);
            int n = hold;
            switch (rating)
            {
                case "leicht": n = hold + 2 * step; break;
                case "passt":
                case "unbewertet": n = hold + step; break;
                case "hart":
                case "abgebrochen": n = prevHard ? hold - step : hold; break;
            }
            int floor = Math.Max(5, Math.Min(it.HoldStart, hold));
            return Math.Max(floor, Math.Min(max, n));
        }

        static bool IsHard(TrainingEntry e)
        {
            return e != null && (e.Rating == "hart" || e.Rating == "abgebrochen");
        }

        /// <summary>Trägt eine Einheit ein und liefert den Eintrag (mit nächster Haltezeit).</summary>
        public TrainingEntry Record(MenuItem it, int hold, int sets, int planned, string rating, DateTime at)
        {
            TrainingEntry e = new TrainingEntry();
            e.At = at;
            e.Category = it.Category;
            e.Task = it.Text;
            e.Hold = it.HasHold ? hold : 0;
            e.Sets = sets;
            e.Planned = planned;
            e.Rating = rating;
            bool prevHard = IsHard(LastCounted(it.Key));
            e.NextHold = it.HasHold ? (rating == "ohne Fünfi" ? hold : Progress(it, hold, rating, prevHard)) : 0;
            Append(e);
            return e;
        }

        /// <summary>Haltezeit von Hand festlegen (zählt nicht als Trainingstag).</summary>
        public void SetHold(MenuItem it, int hold, DateTime at)
        {
            TrainingEntry e = new TrainingEntry();
            e.At = at;
            e.Category = it.Category;
            e.Task = it.Text;
            e.Hold = CurrentHold(it);
            e.Rating = "angepasst";
            e.NextHold = Math.Max(5, Math.Min(3600, hold));
            Append(e);
        }

        /// <summary>Löscht die Einträge dieser Idee von einem Tag (Rücknahme eines Versehens).</summary>
        public int RemoveDay(MenuItem it, DateTime day)
        {
            int n = Entries.RemoveAll(delegate(TrainingEntry e) { return e.Key == it.Key && e.At.Date == day.Date && e.Counts; });
            if (n > 0) Save();
            return n;
        }

        public DateTime LastDay(MenuItem it)
        {
            TrainingEntry e = LastCounted(it.Key);
            return e == null ? DateTime.MinValue : e.At.Date;
        }

        /// <summary>Berechnet den Stand aller Ideen mit Regeln und setzt CurrentHold und TrainingNote an den Ideen.</summary>
        public Dictionary<string, TrainingStatus> Compute(List<MenuItem> items, DateTime now)
        {
            Dictionary<string, TrainingStatus> res = new Dictionary<string, TrainingStatus>();
            DateTime today = now.Date;
            Dictionary<string, DateTime> own = new Dictionary<string, DateTime>();
            foreach (MenuItem it in items) own[it.Key] = LastDay(it);

            foreach (MenuItem it in items)
            {
                if (!it.HasRhythm && !it.HasHold)
                {
                    it.CurrentHold = 0;
                    it.TrainingNote = "";
                    continue;
                }
                TrainingStatus st = new TrainingStatus();
                st.HasRule = it.HasRhythm;
                DateTime mine = own[it.Key];
                st.DoneToday = mine == today;
                DateTime last = mine;
                string by = it.Text;
                if (it.Group.Length > 0)
                {
                    foreach (MenuItem o in items)
                    {
                        if (o == it || o.RecoveryKey != it.RecoveryKey) continue;
                        DateTime d = own[o.Key];
                        if (d > last)
                        {
                            last = d;
                            by = o.Text;
                        }
                    }
                }
                st.LastDay = last;
                st.LastBy = by;
                st.Hold = CurrentHold(it);
                st.Sets = it.HoldSteps;
                it.CurrentHold = st.Hold;

                if (st.HasRule)
                {
                    if (last == DateTime.MinValue)
                    {
                        st.Never = true;
                        st.Due = true;
                    }
                    else
                    {
                        int days = (today - last).Days;
                        st.NextFrom = last.AddDays(it.MinDays);
                        st.NextUntil = last.AddDays(Math.Max(it.MinDays, it.MaxDays));
                        st.Blocked = days < it.MinDays;
                        st.Due = !st.Blocked;
                        st.LastChance = st.Due && days == Math.Max(it.MinDays, it.MaxDays);
                        st.Overdue = st.Due && days > Math.Max(it.MinDays, it.MaxDays);
                    }
                }
                st.Note = Note(it, st, today);
                it.TrainingNote = st.Note;
                res[it.Key] = st;
            }
            return res;
        }

        static string Note(MenuItem it, TrainingStatus st, DateTime today)
        {
            if (!st.HasRule) return st.DoneToday ? "heute erledigt" : "";
            if (st.DoneToday) return "heute erledigt, wieder ab " + Day(st.NextFrom, today);
            if (st.Blocked)
            {
                string after = st.LastBy != it.Text ? " nach " + st.LastBy : "";
                return "Erholung" + after + ", wieder ab " + Day(st.NextFrom, today);
            }
            if (st.Never) return "bereit";
            if (st.Overdue || st.LastChance) return "heute dran";
            return "dran, spätestens " + Day(st.NextUntil, today);
        }

        static readonly string[] WeekDays = { "So", "Mo", "Di", "Mi", "Do", "Fr", "Sa" };

        public static string Day(DateTime d, DateTime today)
        {
            int diff = (d.Date - today.Date).Days;
            if (diff == 0) return "heute";
            if (diff == 1) return "morgen";
            if (diff == 2) return "übermorgen";
            if (diff == -1) return "gestern";
            return WeekDays[(int)d.DayOfWeek] + " " + d.ToString("dd.MM.", CultureInfo.InvariantCulture);
        }
    }
}
