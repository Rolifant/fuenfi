using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Fuenfi
{
    /// <summary>Ein Schritt einer angeleiteten Runde: „Titel: Anleitung (25 s)“.</summary>
    class StepInfo
    {
        public string Title = "";
        public string Text = "";
        public int Seconds;
        public int Start;
        public bool Explicit;

        /// <summary>Für die Sprachausgabe: „Nacken rechts. Kopf langsam …“</summary>
        public string Spoken
        {
            get { return Text.Length > 0 ? Title + ". " + Text : Title; }
        }
    }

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

        static readonly Regex DurationRx = new Regex(@"\(\s*(\d{1,4})\s*(s|sek\.?|sekunden)\s*\)\s*\.?\s*$", RegexOptions.IgnoreCase);

        public static StepInfo ParseStep(string raw)
        {
            StepInfo st = new StepInfo();
            string t = (raw ?? "").Trim();
            Match m = DurationRx.Match(t);
            if (m.Success)
            {
                int sec;
                if (int.TryParse(m.Groups[1].Value, out sec) && sec >= 3 && sec <= 3600)
                {
                    st.Seconds = sec;
                    st.Explicit = true;
                }
                t = t.Substring(0, m.Index).Trim();
            }
            int c = t.IndexOf(':');
            if (c > 0 && c <= 40)
            {
                st.Title = t.Substring(0, c).Trim();
                st.Text = t.Substring(c + 1).Trim();
                if (st.Text.Length > 0) st.Text = char.ToUpper(st.Text[0]) + st.Text.Substring(1);
            }
            else
            {
                st.Title = t;
            }
            return st;
        }

        /// <summary>
        /// Ablauf einer Runde. Schritte mit Sekundenangabe dauern genau so lange,
        /// die übrigen teilen sich die restliche Session-Zeit. Weniger als 2 Schritte: leere Liste.
        /// </summary>
        public List<StepInfo> StepPlan(Settings s)
        {
            List<StepInfo> plan = new List<StepInfo>();
            string[] raw = Steps;
            if (raw.Length < 2) return plan;
            int explicitSum = 0, open = 0;
            foreach (string r in raw)
            {
                StepInfo st = ParseStep(r);
                plan.Add(st);
                if (st.Explicit) explicitSum += st.Seconds;
                else open++;
            }
            if (open > 0)
            {
                int total = Math.Max(BaseSeconds(s), explicitSum + open * 10);
                int rest = total - explicitSum;
                int each = rest / open, extra = rest - each * open;
                foreach (StepInfo st in plan)
                {
                    if (st.Explicit) continue;
                    st.Seconds = each + (extra > 0 ? 1 : 0);
                    if (extra > 0) extra--;
                }
            }
            int start = 0;
            foreach (StepInfo st in plan)
            {
                st.Start = start;
                start += st.Seconds;
            }
            return plan;
        }

        public string StepTitles(string separator)
        {
            List<string> t = new List<string>();
            foreach (string r in Steps) t.Add(ParseStep(r).Title);
            return string.Join(separator, t.ToArray());
        }

        int BaseSeconds(Settings s)
        {
            if (Seconds > 0) return Seconds;
            return IsMicro ? s.MicroSec : s.SessionMin * 60;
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
            List<StepInfo> plan = StepPlan(s);
            if (plan.Count > 1)
            {
                int sum = 0;
                foreach (StepInfo st in plan) sum += st.Seconds;
                return sum;
            }
            return BaseSeconds(s);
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

        public const int Version = 2;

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
                int v = FileVersion();
                if (v < Version)
                {
                    int n = m.Upgrade();
                    m.Save();
                    Log.Info("Menü auf Version " + Version + " gebracht: " + n + " Ideen mit genauen Schrittfolgen");
                }
            }
            if (m.Items.Count == 0) m.Items = Defaults();
            return m;
        }

        static int FileVersion()
        {
            try
            {
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    if (!line.StartsWith("#")) continue;
                    int i = line.IndexOf("Menü-Version:");
                    int v;
                    if (i >= 0 && int.TryParse(line.Substring(i + 13).Trim(), out v)) return v;
                }
            }
            catch
            {
            }
            return 1;
        }

        /// <summary>Ersetzt unveränderte Standard-Ideen aus 1.0 durch die genauen Schrittfolgen. Eigene Änderungen bleiben.</summary>
        public int Upgrade()
        {
            Dictionary<string, MenuItem> neu = new Dictionary<string, MenuItem>();
            foreach (MenuItem d in Defaults()) neu[d.Key] = d;
            int n = 0;
            foreach (MenuItem it in Items)
            {
                for (int i = 0; i < OldSteps10.GetLength(0); i++)
                {
                    if (!string.Equals(OldSteps10[i, 0], it.Category + "|" + it.Text, StringComparison.OrdinalIgnoreCase)) continue;
                    MenuItem d;
                    if (it.Step == OldSteps10[i, 1] && it.Seconds == 0 && neu.TryGetValue(it.Key, out d))
                    {
                        it.Step = d.Step;
                        it.Seconds = d.Seconds;
                        n++;
                    }
                }
            }
            return n;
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
            b.AppendLine("# Menü-Version: " + Version);
            b.AppendLine("# Eine Idee pro Zeile:   Kategorie | Idee | erster Mini-Schritt oder Schrittfolge | Sekunden (optional)");
            b.AppendLine("# Ohne Sekundenangabe gilt die Session-Dauer aus den Einstellungen (Zappeln: Zappel-Dauer).");
            b.AppendLine("# Schrittfolge: Schritte mit > trennen, je Schritt  Titel: Anleitung (25 s)");
            b.AppendLine("#   Fünfi sagt jeden Schritt mit Anleitung an. Schritte ohne (… s) teilen sich die restliche Session-Zeit.");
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
            d.Add(new MenuItem("Aufräumen", "5-Dinge-Runde (Methode nach KC Davis)", "Müll: alles einsammeln, was in den Müll gehört > Geschirr: Tassen, Teller und Gläser in die Küche > Wäsche: Kleidung in den Wäschekorb oder Schrank > Dinge mit festem Platz: zurück an ihren Platz > Dinge ohne Platz: ab in eine Kiste, entscheiden später", 0));
            d.Add(new MenuItem("Aufräumen", "5-Minuten-Raumrettung: der chaotischste Raum", "Im Türrahmen anfangen, einfach das Nächstbeste", 0));
            d.Add(new MenuItem("Aufräumen", "Eine Fläche freiräumen: Tisch, Theke oder Kommode", "Abräumen: alles, was nicht dorthin gehört, auf einen Stapel > Verteilen: den Stapel wegräumen oder in eine Kiste > Wischen: die Fläche feucht abwischen", 0));
            d.Add(new MenuItem("Aufräumen", "Spülmaschine ausräumen", "Besteck: zuerst, das geht am schnellsten > Gläser und Tassen: in den Schrank > Teller und Schüsseln: stapeln und einräumen > Rest: Töpfe und Kleinteile", 0));
            d.Add(new MenuItem("Aufräumen", "Geschirr einräumen oder spülen", "Die Tassen zuerst", 0));
            d.Add(new MenuItem("Aufräumen", "Wäsche zusammenlegen", "Nur Socken paaren", 0));
            d.Add(new MenuItem("Aufräumen", "Eine Maschine Wäsche anstellen", "Sortieren: hell, dunkel, Handtücher > Befüllen: Trommel voll, aber nicht gestopft > Starten: Waschmittel rein, Programm wählen, los", 0));
            d.Add(new MenuItem("Aufräumen", "Müll, Altpapier und Leergut raus", "Müll: Beutel zuknoten, neuen einlegen > Altpapier: Kartons flach drücken > Leergut: Flaschen in eine Tasche > Raus: alles in einem Gang rausbringen", 0));
            d.Add(new MenuItem("Aufräumen", "Eine Schublade ausmisten", "Ausräumen: alles auf den Tisch > Aussortieren: Kaputtes und Überflüssiges weg > Einräumen: nur, was bleiben darf", 0));
            d.Add(new MenuItem("Aufräumen", "Kühlschrank: Abgelaufenes raus", "Oberstes Fach: Abgelaufenes raus > Mittlere Fächer: Reste prüfen > Tür und Gemüsefach: Welkes raus", 0));
            d.Add(new MenuItem("Aufräumen", "Schreibtisch: alles weg, was nicht hingehört", "Geschirr: Tassen und Gläser einsammeln > Papier: alles auf einen Stapel > Kleinkram: zurück an seinen Platz > Wischen: die Fläche kurz abwischen", 0));
            // Putzen
            d.Add(new MenuItem("Putzen", "Waschbecken und Spiegel im Bad", "Waschbecken: Reiniger drauf, mit dem Lappen schrubben > Armatur: abwischen und trocken polieren > Spiegel: einsprühen und streifenfrei wischen", 0));
            d.Add(new MenuItem("Putzen", "Arbeitsfläche und Herd abwischen", "Freiräumen: die Arbeitsfläche frei machen > Arbeitsfläche: Krümel weg, feucht abwischen > Herd: Kochfeld einsprühen und abwischen", 0));
            d.Add(new MenuItem("Putzen", "Einen Raum staubsaugen", "Boden frei: Kram vom Boden aufheben > Saugen: von der hintersten Ecke Richtung Tür", 0));
            d.Add(new MenuItem("Putzen", "Klo kurz putzen", "Einweichen: Reiniger unter den Rand geben > Außen: Deckel, Brille und Spülknopf abwischen > Schrubben: Becken mit der Bürste, dann spülen", 0));
            d.Add(new MenuItem("Putzen", "Tastatur, Maus und Bildschirm säubern", "Tastatur: umdrehen, ausklopfen, Tasten abwischen > Maus: Oberfläche und Unterseite abwischen > Bildschirm: mit trockenem Mikrofasertuch wischen", 0));
            d.Add(new MenuItem("Putzen", "Staub wischen auf Augenhöhe", "Tuch holen, ein Regal", 0));
            d.Add(new MenuItem("Putzen", "Pflanzen gießen", "Gießkanne füllen", 0));
            // Bewegung
            d.Add(new MenuItem("Bewegung", "Einmal raus: Briefkasten, Block, frische Luft", "Schuhe an", 0));
            d.Add(new MenuItem("Bewegung", "Fenster auf, 10 tiefe Atemzüge, Schultern kreisen", "Fenster auf: weit öffnen (20 s) > Atmen: 10-mal tief durch die Nase ein, langsam durch den Mund aus (150 s) > Schultern: 10-mal nach hinten kreisen, dann 10-mal nach vorn (60 s) > Strecken: Arme hoch, ganz lang machen, dann locker fallen lassen (50 s) > Fenster zu: wieder schließen (20 s)", 0));
            d.Add(new MenuItem("Bewegung", "Treppe dreimal rauf und runter", "Aufstehen", 0));
            d.Add(new MenuItem("Bewegung", "Dehnen: Nacken, Schultern, Rücken, Hüfte", "Nacken rechts: Kopf langsam zur rechten Schulter neigen, linke Schulter bleibt unten. Nur bis zum leichten Ziehen. (25 s) > Nacken links: Kopf zur linken Schulter neigen, rechte Schulter bleibt unten. (25 s) > Nacken hinten: Kinn sanft Richtung Brust, Nacken lang machen. (20 s) > Schulter rechts: rechten Arm gestreckt vor der Brust nach links ziehen, linke Hand am Oberarm. (25 s) > Schulter links: linken Arm vor der Brust nach rechts ziehen, rechte Hand am Oberarm. (25 s) > Schultern kreisen: 10-mal langsam nach hinten. (20 s) > Oberer Rücken: Hände vor der Brust verschränken, Arme nach vorn schieben, Rücken rund machen. (25 s) > Flanke rechts: Arme über den Kopf, Oberkörper nach links neigen. (25 s) > Flanke links: Arme über den Kopf, Oberkörper nach rechts neigen. (25 s) > Hüfte rechts: großer Schritt nach vorn mit links, rechtes Bein hinten gestreckt, Becken nach vorn schieben. Bei Bedarf festhalten. (30 s) > Hüfte links: großer Schritt nach vorn mit rechts, linkes Bein hinten gestreckt, Becken nach vorn schieben. (30 s) > Ausschütteln: Arme und Beine locker ausschütteln, einmal tief durchatmen. (25 s)", 0));
            d.Add(new MenuItem("Bewegung", "Kniebeugen und Wadenheben im Wechsel", "Kniebeugen 1: 10-mal, Po nach hinten, Knie über den Füßen (45 s) > Wadenheben 1: 15-mal auf die Zehenspitzen und langsam ab (35 s) > Pause: locker ausschütteln (20 s) > Kniebeugen 2: 10-mal, ruhig und gleichmäßig (45 s) > Wadenheben 2: 15-mal, oben kurz halten (35 s) > Pause: locker ausschütteln (20 s) > Kniebeugen 3: 10-mal, so tief wie es angenehm ist (45 s) > Wadenheben 3: 15-mal (35 s) > Ausklang: ein paar Schritte gehen, durchatmen (20 s)", 0));
            d.Add(new MenuItem("Bewegung", "Kurze Gassirunde", "Leine holen", 0));
            d.Add(new MenuItem("Bewegung", "Ein Lied laut und dazu bewegen", "Lieblingslied anmachen", 0));
            // Papierkram
            d.Add(new MenuItem("Papierkram", "Post öffnen und sortieren", "Öffnen: alle Umschläge auf > Sortieren: Müll, Ablage, zu erledigen > Wegbringen: Müll weg, Ablage auf den Stapel, To-dos auf den Schreibtisch", 0));
            d.Add(new MenuItem("Papierkram", "Einen Brief abheften", "Ordner aufschlagen", 0));
            d.Add(new MenuItem("Papierkram", "Eine liegengebliebene Mail beantworten (Entwurf reicht)", "Aussuchen: die Mail, die am längsten liegt > Antworten: drei Sätze reichen > Abschluss: senden oder als Entwurf speichern", 0));
            d.Add(new MenuItem("Papierkram", "Downloads-Ordner aufräumen", "Sortieren: nach Datum, Ältestes zuerst > Löschen: Installer und Doppeltes > Ablegen: Wichtiges in den passenden Ordner", 0));
            d.Add(new MenuItem("Papierkram", "Desktop entrümpeln: 10 Dateien wegsortieren", "Eine Datei verschieben", 0));
            d.Add(new MenuItem("Papierkram", "Eine Rechnung bezahlen oder vormerken", "Raussuchen: die Rechnung finden > Prüfen: Betrag und Fälligkeit > Erledigen: bezahlen oder einen Termin im Kalender eintragen", 0));
            d.Add(new MenuItem("Papierkram", "Einen überfälligen Termin vereinbaren", "Nummer oder Mail raussuchen", 0));
            // Kopf sortieren (Erklären wie für ein Kind, angelehnt an die Feynman-Methode)
            d.Add(new MenuItem("Kopf sortieren", "Erklär's Fünfi: laut sagen, woran du sitzt und was der nächste Schritt ist", "Woran sitze ich: in einem Satz laut sagen > Ziel: Wie sieht fertig aus? > Haken: die schwierigste Stelle benennen > Nächster Schritt: den kleinsten machbaren Schritt laut sagen und notieren", 0));
            d.Add(new MenuItem("Kopf sortieren", "Das schwierigste Thema von heute so erklären, dass ein Kind es versteht", "Kernsatz: Worum geht es, in einem Satz? > Erklären: so, dass ein Kind es versteht, ohne Fachwörter > Lücken: Wo bist du ins Stocken geraten? Notieren", 0));
            d.Add(new MenuItem("Kopf sortieren", "Brain-Dump: alles aufschreiben, was im Kopf herumschwirrt", "Zettel und Stift", 0));
            d.Add(new MenuItem("Kopf sortieren", "Große Aufgabe zerlegen: nur den ersten Mini-Schritt finden", "Aufschreiben: die Aufgabe oben auf einen Zettel > Zerlegen: alle Teilschritte darunter, ungeordnet > Auswählen: den kleinsten Schritt markieren, der in 5 Minuten geht", 0));
            d.Add(new MenuItem("Kopf sortieren", "Morgen vorbereiten: 3 Dinge notieren", "Das Wichtigste zuerst", 0));
            // Gönn dir
            d.Add(new MenuItem("Gönn dir", "Ein Glas Wasser trinken, kurz aus dem Fenster schauen", "Wasser: ein großes Glas holen und austrinken > Fenster: in die Ferne schauen, die Augen entspannen", 0));
            d.Add(new MenuItem("Gönn dir", "Tee oder Kaffee machen, ohne Handy", "Wasserkocher an", 0));
            d.Add(new MenuItem("Gönn dir", "Gesicht kalt waschen, Zähne putzen", "Gesicht: kalt waschen und abtrocknen > Zähne: gründlich putzen", 0));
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

        /// <summary>Mini-Schritte der Standard-Ideen aus Version 1.0 – nur diese werden beim Update ersetzt.</summary>
        static readonly string[,] OldSteps10 =
        {
            { "Aufräumen|5-Dinge-Runde (Methode nach KC Davis)", "Müll > Geschirr > Wäsche > Dinge mit festem Platz > Dinge ohne Platz (ab in eine Kiste)" },
            { "Aufräumen|Eine Fläche freiräumen: Tisch, Theke oder Kommode", "Erst alles, was nicht dorthin gehört, auf einen Stapel" },
            { "Aufräumen|Spülmaschine ausräumen", "Nur das Besteck" },
            { "Aufräumen|Eine Maschine Wäsche anstellen", "Wäschekorb zur Maschine tragen" },
            { "Aufräumen|Müll, Altpapier und Leergut raus", "Beutel zuknoten" },
            { "Aufräumen|Eine Schublade ausmisten", "Die mit dem Krimskrams" },
            { "Aufräumen|Kühlschrank: Abgelaufenes raus", "Oberstes Fach" },
            { "Aufräumen|Schreibtisch: alles weg, was nicht hingehört", "Tassen und Gläser einsammeln" },
            { "Putzen|Waschbecken und Spiegel im Bad", "Lappen nass machen" },
            { "Putzen|Arbeitsfläche und Herd abwischen", "Krümel in die Hand wischen" },
            { "Putzen|Einen Raum staubsaugen", "Sauger aus der Ecke holen" },
            { "Putzen|Klo kurz putzen", "Reiniger unter den Rand" },
            { "Putzen|Tastatur, Maus und Bildschirm säubern", "Tastatur umdrehen und ausklopfen" },
            { "Bewegung|Fenster auf, 10 tiefe Atemzüge, Schultern kreisen", "Fenster auf" },
            { "Bewegung|Dehnen: Nacken, Schultern, Rücken, Hüfte", "Arme über den Kopf strecken" },
            { "Bewegung|Kniebeugen und Wadenheben im Wechsel", "10 Kniebeugen, egal wie" },
            { "Papierkram|Post öffnen und sortieren", "Nur die Umschläge aufschneiden" },
            { "Papierkram|Eine liegengebliebene Mail beantworten (Entwurf reicht)", "Auf Antworten klicken, ein Satz" },
            { "Papierkram|Downloads-Ordner aufräumen", "Nach Datum sortieren, Ältestes zuerst" },
            { "Papierkram|Eine Rechnung bezahlen oder vormerken", "Rechnung raussuchen" },
            { "Kopf sortieren|Erklär's Fünfi: laut sagen, woran du sitzt und was der nächste Schritt ist", "Anfangen mit: „Ich versuche gerade …“" },
            { "Kopf sortieren|Das schwierigste Thema von heute so erklären, dass ein Kind es versteht", "Mit dem wichtigsten Satz anfangen" },
            { "Kopf sortieren|Große Aufgabe zerlegen: nur den ersten Mini-Schritt finden", "Aufgabe oben auf einen Zettel" },
            { "Gönn dir|Ein Glas Wasser trinken, kurz aus dem Fenster schauen", "Glas holen" },
            { "Gönn dir|Gesicht kalt waschen, Zähne putzen", "Ins Bad gehen" },
        };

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
