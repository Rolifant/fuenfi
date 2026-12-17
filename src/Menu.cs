using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fuenfi
{
    class MenuItem
    {
        public string Category = "";
        public string Text = "";
        public string Step = "";
        public int Seconds;          // 0 = Standarddauer (Session bzw. Zappeln)
        public bool Enabled = true;

        public MenuItem() { }

        public MenuItem(string cat, string text, string step, int sec)
        {
            Category = cat;
            Text = text;
            Step = step;
            Seconds = sec;
        }

        public string[] Steps
        {
            get
            {
                if (Step == null || Step.IndexOf('>') < 0) return new string[0];
                List<string> r = new List<string>();
                foreach (string p in Step.Split('>'))
                {
                    string t = p.Trim();
                    if (t.Length > 0) r.Add(t);
                }
                return r.ToArray();
            }
        }

        public bool IsMicro
        {
            get
            {
                return string.Equals(Category, TaskMenu.Micro, StringComparison.OrdinalIgnoreCase)
                    || (Seconds > 0 && Seconds <= 90);
            }
        }

        public int DurationSec(Settings s)
        {
            if (Seconds > 0) return Seconds;
            return IsMicro ? s.MicroSec : s.SessionMin * 60;
        }

        public string Key
        {
            get { return (Category + "|" + Text).ToLowerInvariant(); }
        }

        public string ToLine()
        {
            string line = Category + " | " + Text + " | " + Step;
            if (Seconds > 0) line += " | " + Seconds;
            return (Enabled ? "" : "#aus: ") + line;
        }

        public static MenuItem Parse(string raw)
        {
            string line = raw.Trim();
            bool enabled = true;
            if (line.StartsWith("#aus:", StringComparison.OrdinalIgnoreCase))
            {
                enabled = false;
                line = line.Substring(5).Trim();
            }
            else if (line.StartsWith("#") || line.Length == 0)
            {
                return null;
            }
            string[] p = line.Split('|');
            if (p.Length < 2) return null;
            MenuItem m = new MenuItem();
            m.Category = p[0].Trim();
            m.Text = p[1].Trim();
            m.Step = p.Length > 2 ? p[2].Trim() : "";
            int sec;
            if (p.Length > 3 && int.TryParse(p[3].Trim(), out sec) && sec >= 10 && sec <= 3600) m.Seconds = sec;
            m.Enabled = enabled;
            if (m.Category.Length == 0 || m.Text.Length == 0) return null;
            return m;
        }

        public MenuItem Copy()
        {
            return (MenuItem)MemberwiseClone();
        }
    }

    /// <summary>Das persönliche 5-Minuten-Menü (Idee angelehnt an das „Dopamin-Menü“).</summary>
    class TaskMenu
    {
        public const string Micro = "Zappeln";
        public static readonly string[] Categories = { "Aufräumen", "Putzen", "Bewegung", "Papierkram", "Kopf sortieren", "Gönn dir", Micro };

        public List<MenuItem> Items = new List<MenuItem>();
        DateTime loadedStamp = DateTime.MinValue;

        public static string FilePath
        {
            get { return Paths.Data("menue.txt"); }
        }

        public static TaskMenu LoadOrCreate()
        {
            TaskMenu m = new TaskMenu();
            if (!File.Exists(FilePath))
            {
                m.Items = Defaults();
                m.Save();
            }
            else
            {
                m.LoadFile();
            }
            if (m.Items.Count == 0) m.Items = Defaults();
            return m;
        }

        void LoadFile()
        {
            List<MenuItem> list = new List<MenuItem>();
            try
            {
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    MenuItem it = MenuItem.Parse(line);
                    if (it != null) list.Add(it);
                }
                loadedStamp = File.GetLastWriteTimeUtc(FilePath);
            }
            catch (Exception ex)
            {
                Log.Error("Menü lesen", ex);
            }
            if (list.Count > 0) Items = list;
        }

        /// <summary>Lädt neu, falls menue.txt von außen (Editor) geändert wurde.</summary>
        public void ReloadIfChanged()
        {
            try
            {
                if (File.Exists(FilePath) && File.GetLastWriteTimeUtc(FilePath) != loadedStamp) LoadFile();
            }
            catch
            {
            }
        }

        public void Save()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("# Fünfis 5-Minuten-Menü");
            b.AppendLine("# Eine Idee pro Zeile:   Kategorie | Idee | erster Mini-Schritt | Sekunden (optional)");
            b.AppendLine("# Ohne Sekundenangabe gilt die Session-Dauer aus den Einstellungen (Zappeln: Zappel-Dauer).");
            b.AppendLine("# Mehrere Schritte mit > trennen: Fünfi teilt die Zeit auf und sagt jeden Schritt an.");
            b.AppendLine("# Abschalten ohne zu löschen: Zeile mit  #aus:  beginnen.");
            b.AppendLine("# Kategorien: " + string.Join(", ", Categories) + " (eigene sind auch möglich)");
            b.AppendLine();
            string last = null;
            foreach (MenuItem it in Items)
            {
                if (last != null && !string.Equals(last, it.Category, StringComparison.OrdinalIgnoreCase)) b.AppendLine();
                last = it.Category;
                b.AppendLine(it.ToLine());
            }
            try
            {
                File.WriteAllText(FilePath, b.ToString(), new UTF8Encoding(true));
                loadedStamp = File.GetLastWriteTimeUtc(FilePath);
            }
            catch (Exception ex)
            {
                Log.Error("Menü speichern", ex);
            }
        }

        public static List<MenuItem> Defaults()
        {
            List<MenuItem> d = new List<MenuItem>();
            // Aufräumen
            d.Add(new MenuItem("Aufräumen", "5-Dinge-Runde (Methode nach KC Davis)", "Müll > Geschirr > Wäsche > Dinge mit festem Platz > Dinge ohne Platz (ab in eine Kiste)", 0));
            d.Add(new MenuItem("Aufräumen", "5-Minuten-Raumrettung: der chaotischste Raum", "Im Türrahmen anfangen, einfach das Nächstbeste", 0));
            d.Add(new MenuItem("Aufräumen", "Eine Fläche freiräumen: Tisch, Theke oder Kommode", "Erst alles, was nicht dorthin gehört, auf einen Stapel", 0));
            d.Add(new MenuItem("Aufräumen", "Spülmaschine ausräumen", "Nur das Besteck", 0));
            d.Add(new MenuItem("Aufräumen", "Geschirr einräumen oder spülen", "Die Tassen zuerst", 0));
            d.Add(new MenuItem("Aufräumen", "Wäsche zusammenlegen", "Nur Socken paaren", 0));
            d.Add(new MenuItem("Aufräumen", "Eine Maschine Wäsche anstellen", "Wäschekorb zur Maschine tragen", 0));
            d.Add(new MenuItem("Aufräumen", "Müll, Altpapier und Leergut raus", "Beutel zuknoten", 0));
            d.Add(new MenuItem("Aufräumen", "Eine Schublade ausmisten", "Die mit dem Krimskrams", 0));
            d.Add(new MenuItem("Aufräumen", "Kühlschrank: Abgelaufenes raus", "Oberstes Fach", 0));
            d.Add(new MenuItem("Aufräumen", "Schreibtisch: alles weg, was nicht hingehört", "Tassen und Gläser einsammeln", 0));
            // Putzen
            d.Add(new MenuItem("Putzen", "Waschbecken und Spiegel im Bad", "Lappen nass machen", 0));
            d.Add(new MenuItem("Putzen", "Arbeitsfläche und Herd abwischen", "Krümel in die Hand wischen", 0));
            d.Add(new MenuItem("Putzen", "Einen Raum staubsaugen", "Sauger aus der Ecke holen", 0));
            d.Add(new MenuItem("Putzen", "Klo kurz putzen", "Reiniger unter den Rand", 0));
            d.Add(new MenuItem("Putzen", "Tastatur, Maus und Bildschirm säubern", "Tastatur umdrehen und ausklopfen", 0));
            d.Add(new MenuItem("Putzen", "Staub wischen auf Augenhöhe", "Tuch holen, ein Regal", 0));
            d.Add(new MenuItem("Putzen", "Pflanzen gießen", "Gießkanne füllen", 0));
            // Bewegung
            d.Add(new MenuItem("Bewegung", "Einmal raus: Briefkasten, Block, frische Luft", "Schuhe an", 0));
            d.Add(new MenuItem("Bewegung", "Fenster auf, 10 tiefe Atemzüge, Schultern kreisen", "Fenster auf", 0));
            d.Add(new MenuItem("Bewegung", "Treppe dreimal rauf und runter", "Aufstehen", 0));
            d.Add(new MenuItem("Bewegung", "Dehnen: Nacken, Schultern, Rücken, Hüfte", "Arme über den Kopf strecken", 0));
            d.Add(new MenuItem("Bewegung", "Kniebeugen und Wadenheben im Wechsel", "10 Kniebeugen, egal wie", 0));
            d.Add(new MenuItem("Bewegung", "Kurze Gassirunde", "Leine holen", 0));
            d.Add(new MenuItem("Bewegung", "Ein Lied laut und dazu bewegen", "Lieblingslied anmachen", 0));
            // Papierkram
            d.Add(new MenuItem("Papierkram", "Post öffnen und sortieren", "Nur die Umschläge aufschneiden", 0));
            d.Add(new MenuItem("Papierkram", "Einen Brief abheften", "Ordner aufschlagen", 0));
            d.Add(new MenuItem("Papierkram", "Eine liegengebliebene Mail beantworten (Entwurf reicht)", "Auf Antworten klicken, ein Satz", 0));
            d.Add(new MenuItem("Papierkram", "Downloads-Ordner aufräumen", "Nach Datum sortieren, Ältestes zuerst", 0));
            d.Add(new MenuItem("Papierkram", "Desktop entrümpeln: 10 Dateien wegsortieren", "Eine Datei verschieben", 0));
            d.Add(new MenuItem("Papierkram", "Eine Rechnung bezahlen oder vormerken", "Rechnung raussuchen", 0));
            d.Add(new MenuItem("Papierkram", "Einen überfälligen Termin vereinbaren", "Nummer oder Mail raussuchen", 0));
            // Kopf sortieren (Erklären wie für ein Kind, angelehnt an die Feynman-Methode)
            d.Add(new MenuItem("Kopf sortieren", "Erklär's Fünfi: laut sagen, woran du sitzt und was der nächste Schritt ist", "Anfangen mit: „Ich versuche gerade …“", 0));
            d.Add(new MenuItem("Kopf sortieren", "Das schwierigste Thema von heute so erklären, dass ein Kind es versteht", "Mit dem wichtigsten Satz anfangen", 0));
            d.Add(new MenuItem("Kopf sortieren", "Brain-Dump: alles aufschreiben, was im Kopf herumschwirrt", "Zettel und Stift", 0));
            d.Add(new MenuItem("Kopf sortieren", "Große Aufgabe zerlegen: nur den ersten Mini-Schritt finden", "Aufgabe oben auf einen Zettel", 0));
            d.Add(new MenuItem("Kopf sortieren", "Morgen vorbereiten: 3 Dinge notieren", "Das Wichtigste zuerst", 0));
            // Gönn dir
            d.Add(new MenuItem("Gönn dir", "Ein Glas Wasser trinken, kurz aus dem Fenster schauen", "Glas holen", 0));
            d.Add(new MenuItem("Gönn dir", "Tee oder Kaffee machen, ohne Handy", "Wasserkocher an", 0));
            d.Add(new MenuItem("Gönn dir", "Gesicht kalt waschen, Zähne putzen", "Ins Bad gehen", 0));
            d.Add(new MenuItem("Gönn dir", "Einen Snack in Ruhe essen", "Obst oder Nüsse holen", 0));
            // Zappeln (Mikrobewegungen, 30 Sekunden)
            d.Add(new MenuItem(Micro, "Zehen in den Schuhen krallen und lösen", "10-mal, ganz unauffällig", 0));
            d.Add(new MenuItem(Micro, "Fäuste ballen und öffnen", "Langsam, 10-mal", 0));
            d.Add(new MenuItem(Micro, "Schultern hochziehen, halten, fallen lassen", "3 Sekunden halten", 0));
            d.Add(new MenuItem(Micro, "Füße fest in den Boden drücken", "5 Sekunden drücken, lösen", 0));
            d.Add(new MenuItem(Micro, "Sitzend Knie heben im Wechsel", "Links, rechts, 20-mal", 0));
            d.Add(new MenuItem(Micro, "Fidget, Stift oder Ring drehen", "Einfach drauflos", 0));
            d.Add(new MenuItem(Micro, "Bauch anspannen und lösen", "5-mal", 0));
            return d;
        }

        // ---------------- Auswahl ----------------

        static double CategoryWeight(string cat, Reason reason, DateTime now, int activeMin)
        {
            double w = 1.0;
            switch (reason)
            {
                case Reason.Meeting:
                    if (cat == "Bewegung") w *= 3.0;
                    else if (cat == "Gönn dir") w *= 2.0;
                    else if (cat == "Papierkram") w *= 0.3;
                    else if (cat == "Kopf sortieren") w *= 0.5;
                    break;
                case Reason.Distraction:
                    if (cat == "Aufräumen" || cat == "Papierkram") w *= 2.0;
                    else if (cat == "Bewegung" || cat == "Putzen") w *= 1.5;
                    else if (cat == "Gönn dir") w *= 0.5;
                    break;
                case Reason.Interval:
                    if (cat == "Bewegung" && activeMin >= 60) w *= 1.5;
                    break;
            }
            if (now.Hour >= 20 || now.Hour < 7)
            {
                if (cat == "Putzen") w *= 0.4;
                if (cat == "Papierkram") w *= 0.5;
            }
            return w;
        }

        List<MenuItem> Pool(bool micro)
        {
            List<MenuItem> pool = new List<MenuItem>();
            foreach (MenuItem it in Items)
                if (it.Enabled && it.IsMicro == micro) pool.Add(it);
            if (pool.Count == 0)
                foreach (MenuItem it in Defaults())
                    if (it.IsMicro == micro) pool.Add(it);
            return pool;
        }

        double Weight(MenuItem it, Reason reason, History h, DateTime now, int activeMin)
        {
            double w = CategoryWeight(it.Category, reason, now, activeMin);
            if (h != null)
            {
                DateTime t;
                if (h.LastStarted.TryGetValue(it.Key, out t) && (now - t).TotalHours < 20) w *= 0.25;
                if (h.LastOffered.TryGetValue(it.Key, out t) && (now - t).TotalHours < 3) w *= 0.4;
            }
            return w;
        }

        public MenuItem Pick(Random r, Reason reason, History h, MenuItem avoid, bool micro, DateTime now, int activeMin)
        {
            List<MenuItem> pool = Pool(micro);
            if (avoid != null && pool.Count > 1) pool.RemoveAll(delegate(MenuItem x) { return x.Key == avoid.Key; });
            double sum = 0;
            double[] w = new double[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                w[i] = Weight(pool[i], reason, h, now, activeMin);
                sum += w[i];
            }
            double x2 = r.NextDouble() * sum;
            for (int i = 0; i < pool.Count; i++)
            {
                x2 -= w[i];
                if (x2 <= 0) return pool[i];
            }
            return pool[pool.Count - 1];
        }

        /// <summary>Wenige Alternativen aus möglichst verschiedenen Kategorien – keine lange Liste.</summary>
        public List<MenuItem> Alternatives(Random r, Reason reason, History h, MenuItem current, int n, DateTime now)
        {
            List<MenuItem> result = new List<MenuItem>();
            List<string> cats = new List<string>();
            if (current != null) cats.Add(current.Category);
            bool micro = current != null && current.IsMicro;
            for (int tries = 0; tries < 60 && result.Count < n; tries++)
            {
                MenuItem it = Pick(r, reason, h, current, micro, now, 0);
                bool dup = false;
                foreach (MenuItem x in result) if (x.Key == it.Key) dup = true;
                if (dup) continue;
                if (cats.Contains(it.Category) && tries < 40) continue;
                cats.Add(it.Category);
                result.Add(it);
            }
            return result;
        }

        public List<MenuItem> Decoys(Random r, int n, bool micro)
        {
            List<MenuItem> pool = Pool(micro);
            List<MenuItem> res = new List<MenuItem>();
            for (int i = 0; i < n && pool.Count > 0; i++) res.Add(pool[r.Next(pool.Count)]);
            return res;
        }
    }

    class HistEntry
    {
        public DateTime At;
        public string Reason = "";
        public string Category = "";
        public string Task = "";
        public string Outcome = "";
        public int Seconds;
    }

    /// <summary>Verlauf in verlauf.csv. Gezählt werden Anläufe – Serien, die reißen können, gibt es bewusst nicht.</summary>
    class History
    {
        public readonly List<HistEntry> Entries = new List<HistEntry>();
        public readonly Dictionary<string, DateTime> LastStarted = new Dictionary<string, DateTime>();
        public readonly Dictionary<string, DateTime> LastOffered = new Dictionary<string, DateTime>();
        public int TotalStarts;

        public static string FilePath
        {
            get { return Paths.Data("verlauf.csv"); }
        }

        public static History Load()
        {
            History h = new History();
            try
            {
                if (!File.Exists(FilePath)) return h;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string[] p = line.Split(';');
                    if (p.Length < 7 || p[0] == "Datum") continue;
                    DateTime at;
                    if (!DateTime.TryParseExact(p[0] + " " + p[1], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out at)) continue;
                    HistEntry e = new HistEntry();
                    e.At = at;
                    e.Reason = p[2];
                    e.Category = p[3];
                    e.Task = p[4];
                    e.Outcome = p[5];
                    int.TryParse(p[6], out e.Seconds);
                    h.Remember(e);
                }
            }
            catch (Exception ex)
            {
                Log.Error("Verlauf lesen", ex);
            }
            return h;
        }

        void Remember(HistEntry e)
        {
            Entries.Add(e);
            string key = (e.Category + "|" + e.Task).ToLowerInvariant();
            if (e.Outcome == "gestartet")
            {
                TotalStarts++;
                LastStarted[key] = e.At;
            }
            else if (e.Outcome == "angeboten")
            {
                LastOffered[key] = e.At;
            }
        }

        public static string ReasonName(Reason r)
        {
            switch (r)
            {
                case Reason.Interval: return "Intervall";
                case Reason.Meeting: return "Meeting-Ende";
                case Reason.Distraction: return "Ablenkung";
                case Reason.Restless: return "Unruhe";
                case Reason.Manual: return "selbst";
                default: return r.ToString();
            }
        }

        public void Add(Reason reason, MenuItem item, string outcome, int seconds)
        {
            HistEntry e = new HistEntry();
            e.At = DateTime.Now;
            e.Reason = ReasonName(reason);
            e.Category = item == null ? "" : Clean(item.Category);
            e.Task = item == null ? "" : Clean(item.Text);
            e.Outcome = outcome;
            e.Seconds = seconds;
            Remember(e);
            try
            {
                bool header = !File.Exists(FilePath);
                StringBuilder b = new StringBuilder();
                if (header) b.AppendLine("Datum;Uhrzeit;Anlass;Kategorie;Idee;Ergebnis;Sekunden");
                b.AppendLine(e.At.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ";" + e.At.ToString("HH:mm:ss", CultureInfo.InvariantCulture)
                    + ";" + e.Reason + ";" + e.Category + ";" + e.Task + ";" + e.Outcome + ";" + e.Seconds);
                File.AppendAllText(FilePath, b.ToString(), header ? new UTF8Encoding(true) : new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Error("Verlauf schreiben", ex);
            }
        }

        static string Clean(string s)
        {
            return (s ?? "").Replace(';', ',').Replace('\r', ' ').Replace('\n', ' ');
        }

        public int StartsSince(DateTime since)
        {
            int n = 0;
            foreach (HistEntry e in Entries) if (e.Outcome == "gestartet" && e.At >= since) n++;
            return n;
        }

        public int MinutesTotal()
        {
            int s = 0;
            foreach (HistEntry e in Entries)
                if (e.Outcome == "geschafft" || e.Outcome == "verlängert" || e.Outcome == "ohne Uhr" || e.Outcome == "abgebrochen") s += e.Seconds;
            return s / 60;
        }

        public Dictionary<string, int> StartsByCategory()
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            foreach (HistEntry e in Entries)
            {
                if (e.Outcome != "gestartet") continue;
                int n;
                d.TryGetValue(e.Category, out n);
                d[e.Category] = n + 1;
            }
            return d;
        }
    }
}
