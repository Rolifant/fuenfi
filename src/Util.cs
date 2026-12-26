using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Fuenfi
{
    static class AppInfo
    {
        public const string Name = "Fünfi";
        public const string Version = "1.4";
    }

    /// <summary>Datenordner: "Daten" neben der exe (portabel), sonst %APPDATA%\Fuenfi.</summary>
    static class Paths
    {
        public static string AppDir = "";
        public static string DataDir = "";

        public static void Init()
        {
            AppDir = AppDomain.CurrentDomain.BaseDirectory;
            string env = Environment.GetEnvironmentVariable("FUENFI_DATA");
            if (!string.IsNullOrEmpty(env))
            {
                DataDir = env;
                Directory.CreateDirectory(DataDir);
                return;
            }
            try
            {
                DataDir = Path.Combine(AppDir, "Daten");
                Directory.CreateDirectory(DataDir);
                string probe = Path.Combine(DataDir, ".schreibtest");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
            }
            catch
            {
                DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Fuenfi");
                Directory.CreateDirectory(DataDir);
            }
        }

        public static string Data(string name)
        {
            return Path.Combine(DataDir, name);
        }
    }

    static class Log
    {
        static readonly object Gate = new object();

        public static void Info(string msg)
        {
            Write("INFO  ", msg);
        }

        public static void Error(string msg, Exception ex)
        {
            Write("FEHLER", ex == null ? msg : msg + ": " + ex.GetType().Name + ": " + ex.Message);
        }

        static void Write(string level, string msg)
        {
            try
            {
                lock (Gate)
                {
                    if (string.IsNullOrEmpty(Paths.DataDir)) return;
                    string p = Paths.Data("protokoll.txt");
                    FileInfo fi = new FileInfo(p);
                    if (fi.Exists && fi.Length > 512 * 1024)
                    {
                        string old = Paths.Data("protokoll.alt.txt");
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(p, old);
                    }
                    File.AppendAllText(p, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                        + " " + level + " " + msg + "\r\n", Encoding.UTF8);
                }
            }
            catch
            {
            }
        }
    }

    /// <summary>Einfache INI-Datei (Schlüssel=Wert, Kommentare mit # oder ;).</summary>
    class Ini
    {
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static Ini Load(string path)
        {
            Ini ini = new Ini();
            try
            {
                if (!File.Exists(path)) return ini;
                foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";") || line.StartsWith("[")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    ini.Values[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (Exception ex)
            {
                Log.Error("INI lesen " + path, ex);
            }
            return ini;
        }

        public string Get(string key, string def)
        {
            string v;
            return Values.TryGetValue(key, out v) ? v : def;
        }

        public int GetInt(string key, int def, int min, int max)
        {
            int v;
            if (!int.TryParse(Get(key, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return def;
            if (v < min) v = min;
            if (v > max) v = max;
            return v;
        }

        public bool GetBool(string key, bool def)
        {
            string v = Get(key, "").ToLowerInvariant();
            if (v == "true" || v == "ja" || v == "1" || v == "an") return true;
            if (v == "false" || v == "nein" || v == "0" || v == "aus") return false;
            return def;
        }

        public DateTime GetTime(string key, DateTime def)
        {
            DateTime d;
            if (DateTime.TryParseExact(Get(key, ""), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            return def;
        }
    }

    static class TextUtil
    {
        public static string Hm(int minutesOfDay)
        {
            int m = ((minutesOfDay % 1440) + 1440) % 1440;
            return (m / 60).ToString("00", CultureInfo.InvariantCulture) + ":" + (m % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        public static int ParseHm(string s, int def)
        {
            if (string.IsNullOrEmpty(s)) return def;
            string[] p = s.Trim().Split(new char[] { ':', '.' });
            int h, m = 0;
            if (p.Length < 1 || !int.TryParse(p[0], out h)) return def;
            if (p.Length > 1 && !int.TryParse(p[1], out m)) return def;
            if (h < 0 || h > 23 || m < 0 || m > 59) return def;
            return h * 60 + m;
        }

        public static string Stamp(DateTime d)
        {
            return d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        }

        /// <summary>Text ohne Klammerzusätze, für Sprachausgabe.</summary>
        public static string Speakable(string s)
        {
            if (s == null) return "";
            StringBuilder sb = new StringBuilder();
            int depth = 0;
            foreach (char c in s)
            {
                if (c == '(') { depth++; continue; }
                if (c == ')') { if (depth > 0) depth--; continue; }
                if (depth == 0) sb.Append(c);
            }
            return sb.ToString().Replace("  ", " ").Trim();
        }

        /// <summary>Grobe Sprechdauer einer Ansage in Sekunden (deutsch, normales Tempo).</summary>
        public static double SpeechSeconds(string s)
        {
            return 0.8 + Speakable(s).Length / 13.0;
        }

        public static string Clip(string s, int max)
        {
            if (s == null) return "";
            return s.Length <= max ? s : s.Substring(0, Math.Max(0, max - 1)) + "…";
        }
    }
}
