using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace Fuenfi
{
    /// <summary>Eine wählbare Stimme: neuronal über Piper (lokal) oder eine Windows-Stimme (SAPI).</summary>
    class VoiceInfo
    {
        public string Id = "";        // "piper:de_DE-thorsten-medium", "piper:de_DE-thorsten_emotional-medium#0", "sapi:Microsoft Hedda Desktop"
        public string Name = "";
        public bool Neural;
        public string Model = "";     // Pfad der .onnx-Datei
        public int Speaker = -1;

        public override string ToString()
        {
            return Name;
        }
    }

    /// <summary>
    /// Sprachausgabe. Bevorzugt neuronale Piper-Stimmen aus dem Ordner „Stimmen“ neben Fuenfi.exe
    /// (Stimmen\piper\piper.exe und Stimmen\*.onnx), sonst die deutsche Windows-Stimme (SAPI).
    /// Piper läuft als Hintergrundprozess, erzeugte Sätze werden zwischengespeichert, Abspielen über MCI
    /// (überlagert die Klänge, statt sie abzuschneiden).
    /// </summary>
    static class Voice
    {
        public static bool Enabled = true;
        static string selectedId = "";
        static int rate;                       // −2 … +2
        static VoiceInfo active;
        static bool resolved;
        static SynchronizationContext ui;

        // ---------------- Liste der Stimmen ----------------

        public static string VoicesDir
        {
            get { return Path.Combine(Paths.AppDir, "Stimmen"); }
        }

        public static string PiperExe
        {
            get { return Path.Combine(Path.Combine(VoicesDir, "piper"), "piper.exe"); }
        }

        public static bool PiperInstalled
        {
            get { return Native.IsWindows && File.Exists(PiperExe); }
        }

        static readonly string[][] Friendly =
        {
            new[] { "de_DE-thorsten-high", "Thorsten – beste Qualität (neuronal)" },
            new[] { "de_DE-thorsten-medium", "Thorsten (neuronal)" },
            new[] { "de_DE-thorsten-low", "Thorsten – schnell (neuronal)" },
            new[] { "de_DE-kerstin-low", "Kerstin (neuronal)" },
            new[] { "de_DE-ramona-low", "Ramona (neuronal)" },
            new[] { "de_DE-eva_k-x_low", "Eva (neuronal)" },
            new[] { "de_DE-karlsson-low", "Karlsson (neuronal)" },
            new[] { "de_DE-pavoque-low", "Pavoque (neuronal)" }
        };

        // Thorsten emotional: nur die freundlichen Varianten anbieten
        static readonly string[][] Emotions =
        {
            new[] { "amused", "gut gelaunt" },
            new[] { "neutral", "neutral" },
            new[] { "surprised", "überrascht" },
            new[] { "sleepy", "müde" },
            new[] { "whisper", "flüsternd" }
        };

        static string FriendlyName(string stem)
        {
            foreach (string[] f in Friendly) if (f[0] == stem) return f[1];
            return stem + " (neuronal)";
        }

        public static List<VoiceInfo> List()
        {
            List<VoiceInfo> r = new List<VoiceInfo>();
            if (PiperInstalled)
            {
                try
                {
                    string[] models = Directory.GetFiles(VoicesDir, "*.onnx");
                    Array.Sort(models, StringComparer.OrdinalIgnoreCase);
                    foreach (string m in models)
                    {
                        if (!File.Exists(m + ".json")) continue;
                        string stem = Path.GetFileNameWithoutExtension(m);
                        Dictionary<string, int> speakers = Speakers(m + ".json");
                        if (speakers.Count > 1)
                        {
                            string baseName = stem.IndexOf("thorsten_emotional", StringComparison.OrdinalIgnoreCase) >= 0 ? "Thorsten" : stem;
                            bool any = false;
                            foreach (string[] e in Emotions)
                            {
                                int id;
                                if (!speakers.TryGetValue(e[0], out id)) continue;
                                any = true;
                                r.Add(Piper(stem + "#" + id, baseName + ", " + e[1] + " (neuronal)", m, id));
                            }
                            if (!any)
                                foreach (KeyValuePair<string, int> kv in speakers)
                                    r.Add(Piper(stem + "#" + kv.Value, stem + " " + kv.Key + " (neuronal)", m, kv.Value));
                        }
                        else
                        {
                            r.Add(Piper(stem, FriendlyName(stem), m, -1));
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("Stimmen auflisten", ex);
                }
                // beste zuerst: Thorsten mittel (schnell und gut), dann der Rest in Dateireihenfolge
                r.Sort(delegate(VoiceInfo a, VoiceInfo b) { return Rank(a).CompareTo(Rank(b)); });
            }
            foreach (VoiceInfo v in SapiVoices()) r.Add(v);
            return r;
        }

        static int Rank(VoiceInfo v)
        {
            string[] order = { "piper:de_DE-thorsten-medium", "piper:de_DE-thorsten-high", "piper:de_DE-thorsten_emotional" };
            for (int i = 0; i < order.Length; i++) if (v.Id.StartsWith(order[i], StringComparison.OrdinalIgnoreCase)) return i;
            return order.Length;
        }

        static VoiceInfo Piper(string key, string name, string model, int speaker)
        {
            VoiceInfo v = new VoiceInfo();
            v.Id = "piper:" + key;
            v.Name = name;
            v.Neural = true;
            v.Model = model;
            v.Speaker = speaker;
            return v;
        }

        static readonly Regex SpeakerMapRx = new Regex("\"speaker_id_map\"\\s*:\\s*\\{([^}]*)\\}");
        static readonly Regex PairRx = new Regex("\"([^\"]+)\"\\s*:\\s*(\\d+)");

        static Dictionary<string, int> Speakers(string json)
        {
            Dictionary<string, int> d = new Dictionary<string, int>();
            try
            {
                Match m = SpeakerMapRx.Match(File.ReadAllText(json, Encoding.UTF8));
                if (m.Success)
                    foreach (Match p in PairRx.Matches(m.Groups[1].Value)) d[p.Groups[1].Value] = int.Parse(p.Groups[2].Value);
            }
            catch { }
            return d;
        }

        // ---------------- Einstellungen ----------------

        /// <summary>Stimme und Tempo übernehmen (aus Einstellungen). Leere Id = automatisch.</summary>
        public static void Configure(string voiceId, int speechRate)
        {
            if (ui == null) ui = SynchronizationContext.Current;
            selectedId = voiceId ?? "";
            rate = Math.Max(-2, Math.Min(2, speechRate));
            active = Native.IsWindows ? Resolve(selectedId) : null;
            resolved = true;
            sapiReady = false;
            Log.Info("Stimme: " + (active == null ? "keine" : active.Name) + (rate != 0 ? ", Tempo " + rate : ""));
        }

        static VoiceInfo Resolve(string id)
        {
            List<VoiceInfo> all = List();
            if (id.Length > 0)
                foreach (VoiceInfo v in all) if (v.Id == id) return v;
            if (id.StartsWith("sapi:"))
                foreach (VoiceInfo v in all) if (!v.Neural) return v;
            // automatisch: erste neuronale, sonst erste deutsche Windows-Stimme, sonst irgendeine
            foreach (VoiceInfo v in all) if (v.Neural) return v;
            foreach (VoiceInfo v in all) if (v.Id.IndexOf("German", StringComparison.OrdinalIgnoreCase) >= 0 || v.Id.IndexOf("Deutsch", StringComparison.OrdinalIgnoreCase) >= 0) return v;
            return all.Count > 0 ? all[0] : null;
        }

        public static VoiceInfo Active
        {
            get
            {
                if (active == null && !resolved && Native.IsWindows)
                {
                    resolved = true;
                    active = Resolve(selectedId);
                }
                return active;
            }
        }

        public static bool Available
        {
            get { return Active != null; }
        }

        // ---------------- Sprechen ----------------

        public static void Say(string text)
        {
            if (!Enabled || !Native.IsWindows || string.IsNullOrEmpty(text)) return;
            if (ui == null) ui = SynchronizationContext.Current;
            VoiceInfo v = Active;
            if (v == null) return;
            if (v.Neural) PiperSay(v, Normalize(text), true, rate);
            else SapiSay(v, text, rate);
        }

        /// <summary>
        /// Kurze Ansage im Takt („runter“, „3“): spielt nur, wenn sie sofort bereitsteht (zwischengespeichert
        /// oder Windows-Stimme). Sonst false – der Aufrufer tickt stattdessen –, und die Ansage wird für das nächste Mal erzeugt.
        /// </summary>
        public static bool Cue(string text)
        {
            if (!Enabled || !Native.IsWindows || string.IsNullOrEmpty(text)) return false;
            if (ui == null) ui = SynchronizationContext.Current;
            VoiceInfo v = Active;
            if (v == null) return false;
            if (!v.Neural)
            {
                SapiSay(v, text, rate);
                return true;
            }
            string norm = Normalize(text);
            if (norm.Length == 0 || failures >= 3) return false;
            string file = CacheFile(v, rate, norm);
            string full = Path.Combine(CacheDir, file);
            if (File.Exists(full))
            {
                int my = Interlocked.Increment(ref seq);
                pendingPlay = false;
                PlayFile(full, my);
                return true;
            }
            Enqueue(new Job { Voice = v, Text = norm, File = file, Play = false, Rate = rate }, false);
            return false;
        }

        /// <summary>Spricht gerade etwas oder steht eine Ansage unmittelbar bevor?</summary>
        public static bool Busy
        {
            get
            {
                if (!Enabled || !Native.IsWindows) return false;
                if (pendingPlay) return true;
                if ((DateTime.Now - postedAt).TotalMilliseconds < 400) return true;
                if (open)
                {
                    StringBuilder sb = new StringBuilder(32);
                    try
                    {
                        if (mciSendString("status fuenfistimme mode", sb, sb.Capacity, IntPtr.Zero) == 0 && sb.ToString().StartsWith("play", StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    catch { }
                }
                if (sp != null)
                {
                    try
                    {
                        object st = sp.GetType().InvokeMember("Status", BindingFlags.GetProperty, null, sp, null);
                        int running = (int)st.GetType().InvokeMember("RunningState", BindingFlags.GetProperty, null, st, null);
                        if (running == 2) return true;
                    }
                    catch { }
                }
                return false;
            }
        }

        static volatile bool pendingPlay;
        static DateTime postedAt = DateTime.MinValue;

        /// <summary>Zum Probehören in den Einstellungen: diese Stimme, dieses Tempo, auch wenn Ansagen aus sind.</summary>
        public static void Preview(VoiceInfo v, int speechRate, string text)
        {
            if (v == null || !Native.IsWindows) return;
            if (ui == null) ui = SynchronizationContext.Current;
            int r = Math.Max(-2, Math.Min(2, speechRate));
            if (v.Neural) PiperSay(v, Normalize(text), true, r);
            else SapiSay(v, text, r);
        }

        /// <summary>Sätze vorab erzeugen (etwa alle Schritte einer Session), damit sie ohne Pause kommen.</summary>
        public static void Prefetch(IEnumerable<string> texts)
        {
            if (!Enabled || !Native.IsWindows) return;
            VoiceInfo v = Active;
            if (v == null || !v.Neural) return;
            foreach (string t in texts)
                if (!string.IsNullOrEmpty(t)) PiperSay(v, Normalize(t), false, rate);
        }

        /// <summary>Für neuronale Stimmen: Abkürzungen und Zeichen, die Piper schlecht ausspricht.</summary>
        static string Normalize(string t)
        {
            string s = TextUtil.Speakable(t);
            s = s.Replace(" à ", " je ").Replace("→", " bis ").Replace("–", ",").Replace("…", ".");
            s = Regex.Replace(s, @"(\d+)\s*s\b", "$1 Sekunden");
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            // Ohne Satzende spricht Piper das letzte Wort nicht aus („runter“ → „runt“)
            if (s.Length > 0 && ".!?…".IndexOf(s[s.Length - 1]) < 0) s += ".";
            if (s.Length > 0 && char.IsLower(s[0])) s = char.ToUpper(s[0]) + s.Substring(1);
            return s;
        }

        // ---------------- SAPI (Windows-Stimmen) ----------------

        static object sp;
        static bool sapiReady;

        static List<VoiceInfo> SapiVoices()
        {
            List<VoiceInfo> r = new List<VoiceInfo>();
            if (!Native.IsWindows) return r;
            try
            {
                Type t = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (t == null) return r;
                object v = Activator.CreateInstance(t);
                object voices = t.InvokeMember("GetVoices", BindingFlags.InvokeMethod, null, v, new object[] { "", "" });
                int count = (int)voices.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, voices, null);
                List<VoiceInfo> german = new List<VoiceInfo>(), other = new List<VoiceInfo>();
                for (int i = 0; i < count; i++)
                {
                    object token = voices.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, voices, new object[] { i });
                    string desc = (string)token.GetType().InvokeMember("GetDescription", BindingFlags.InvokeMethod, null, token, new object[] { 0 });
                    string lang = "";
                    try { lang = (string)token.GetType().InvokeMember("GetAttribute", BindingFlags.InvokeMethod, null, token, new object[] { "Language" }); } catch { }
                    VoiceInfo vi = new VoiceInfo();
                    vi.Id = "sapi:" + desc;
                    vi.Name = desc + " (Windows)";
                    bool de = (lang ?? "").ToLowerInvariant().Contains("407") || desc.IndexOf("German", StringComparison.OrdinalIgnoreCase) >= 0 || desc.IndexOf("Deutsch", StringComparison.OrdinalIgnoreCase) >= 0;
                    (de ? german : other).Add(vi);
                }
                r.AddRange(german);
                r.AddRange(other);
            }
            catch (Exception ex)
            {
                Log.Error("Windows-Stimmen auflisten", ex);
            }
            return r;
        }

        static void SapiSay(VoiceInfo vi, string text, int rate)
        {
            StopPlayback();
            try
            {
                Type t = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (t == null) return;
                if (sp == null) sp = Activator.CreateInstance(t);
                if (!sapiReady || lastSapi != vi.Id + "|" + rate)
                {
                    object voices = t.InvokeMember("GetVoices", BindingFlags.InvokeMethod, null, sp, new object[] { "", "" });
                    int count = (int)voices.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, voices, null);
                    for (int i = 0; i < count; i++)
                    {
                        object token = voices.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, voices, new object[] { i });
                        string desc = (string)token.GetType().InvokeMember("GetDescription", BindingFlags.InvokeMethod, null, token, new object[] { 0 });
                        if ("sapi:" + desc != vi.Id) continue;
                        try { t.InvokeMember("Voice", BindingFlags.PutRefDispProperty, null, sp, new object[] { token }); }
                        catch { t.InvokeMember("Voice", BindingFlags.SetProperty, null, sp, new object[] { token }); }
                        break;
                    }
                    try { t.InvokeMember("Rate", BindingFlags.SetProperty, null, sp, new object[] { 1 + rate * 2 }); } catch { }
                    sapiReady = true;
                    lastSapi = vi.Id + "|" + rate;
                }
                // 1 = asynchron, 2 = Vorheriges abbrechen
                t.InvokeMember("Speak", BindingFlags.InvokeMethod, null, sp, new object[] { text, 3 });
            }
            catch (Exception ex)
            {
                Log.Error("Sprachausgabe", ex);
            }
        }

        static string lastSapi = "";

        static void StopSapi()
        {
            if (sp == null) return;
            try { sp.GetType().InvokeMember("Speak", BindingFlags.InvokeMethod, null, sp, new object[] { "", 3 }); } catch { }
        }

        // ---------------- Piper (neuronal, lokal) ----------------

        class Job
        {
            public VoiceInfo Voice;
            public string Text, File;
            public bool Play;
            public int Seq;
            public int Rate;
        }

        static readonly object gate = new object();
        static readonly LinkedList<Job> queue = new LinkedList<Job>();
        static Thread worker;
        static int seq;
        static Process proc;
        static string procKey = "";
        static int failures;
        static bool loggedReady;

        static double LengthScale(int r)
        {
            return Math.Round(1.0 - 0.08 * r, 2);   // +2 → 0,84 (schneller), −2 → 1,16 (langsamer)
        }

        static string CacheDir
        {
            get { return Path.Combine(Paths.DataDir, "stimme-cache"); }
        }

        static string CacheFile(VoiceInfo v, int r, string text)
        {
            using (SHA1 sha = SHA1.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes("v2|" + v.Id + "|" + LengthScale(r) + "|" + text));
                StringBuilder b = new StringBuilder();
                for (int i = 0; i < 10; i++) b.Append(h[i].ToString("x2"));
                return b + ".wav";
            }
        }

        static void PiperSay(VoiceInfo v, string text, bool play, int r)
        {
            if (text.Length == 0) return;
            if (failures >= 3)
            {
                if (play) SapiFallback(text);
                return;
            }
            string file = CacheFile(v, r, text);
            string full = Path.Combine(CacheDir, file);
            if (play)
            {
                StopSapi();
                int my = Interlocked.Increment(ref seq);
                if (File.Exists(full))
                {
                    Touch(full);
                    pendingPlay = false;
                    PlayFile(full, my);
                    return;
                }
                pendingPlay = true;
                Enqueue(new Job { Voice = v, Text = text, File = file, Play = true, Seq = my, Rate = r }, true);
            }
            else if (!File.Exists(full))
            {
                Enqueue(new Job { Voice = v, Text = text, File = file, Play = false, Rate = r }, false);
            }
        }

        static void Enqueue(Job j, bool front)
        {
            lock (gate)
            {
                if (front)
                {
                    // nur die neueste Ansage zählt (wie SAPI „Vorheriges abbrechen“)
                    LinkedListNode<Job> n = queue.First;
                    while (n != null)
                    {
                        LinkedListNode<Job> next = n.Next;
                        if (n.Value.Play) queue.Remove(n);
                        n = next;
                    }
                    queue.AddFirst(j);
                }
                else
                {
                    foreach (Job q in queue) if (q.File == j.File) return;
                    queue.AddLast(j);
                }
                Monitor.Pulse(gate);
                if (worker == null || !worker.IsAlive)
                {
                    worker = new Thread(Work);
                    worker.IsBackground = true;
                    worker.Name = "Fünfi-Stimme";
                    worker.Priority = ThreadPriority.BelowNormal;
                    worker.Start();
                }
            }
        }

        static void Work()
        {
            while (true)
            {
                Job j;
                lock (gate)
                {
                    while (queue.Count == 0)
                    {
                        if (!Monitor.Wait(gate, 60000))
                        {
                            // eine Minute nichts zu tun: Prozess beenden, Speicher freigeben
                            StopProcess();
                            if (queue.Count == 0)
                            {
                                worker = null;
                                return;
                            }
                        }
                    }
                    j = queue.First.Value;
                    queue.RemoveFirst();
                }
                try
                {
                    string full = Path.Combine(CacheDir, j.File);
                    if (!File.Exists(full)) Synthesize(j, j.Rate);
                    if (j.Play && File.Exists(full) && j.Seq == seq) PlayFile(full, j.Seq);
                    if (j.Play && j.Seq == seq) pendingPlay = false;
                    failures = 0;
                }
                catch (Exception ex)
                {
                    failures++;
                    Log.Error("Neuronale Stimme (" + j.Voice.Name + ")", ex);
                    StopProcess();
                    if (j.Play && j.Seq == seq)
                    {
                        pendingPlay = false;
                        SapiFallback(j.Text);
                    }
                }
            }
        }

        static void Synthesize(Job j, int r)
        {
            Directory.CreateDirectory(CacheDir);
            string key = j.Voice.Model + "|" + LengthScale(r);
            if (proc == null || proc.HasExited || procKey != key)
            {
                StopProcess();
                ProcessStartInfo psi = new ProcessStartInfo(PiperExe);
                psi.Arguments = "--quiet --json-input --model \"" + j.Voice.Model + "\" --length_scale "
                    + LengthScale(r).ToString(System.Globalization.CultureInfo.InvariantCulture) + " --sentence_silence 0.25";
                psi.WorkingDirectory = CacheDir;       // Ausgabe relativ: keine Umlaut-Probleme im Pfad
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardInput = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;
                proc = new Process();
                proc.StartInfo = psi;
                proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (!string.IsNullOrEmpty(e.Data) && e.Data.IndexOf("error", StringComparison.OrdinalIgnoreCase) >= 0) Log.Info("Piper: " + e.Data); };
                proc.Start();
                proc.BeginErrorReadLine();
                try { proc.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                procKey = key;
            }
            Stopwatch watch = Stopwatch.StartNew();
            string tmp = j.File + ".tmp.wav";
            StringBuilder json = new StringBuilder("{\"text\":");
            Json(json, j.Text);
            if (j.Voice.Speaker >= 0) json.Append(",\"speaker_id\":").Append(j.Voice.Speaker);
            json.Append(",\"output_file\":");
            Json(json, tmp);
            json.Append("}\n");
            byte[] bytes = Encoding.ASCII.GetBytes(json.ToString());
            proc.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
            proc.StandardInput.BaseStream.Flush();

            // Piper meldet die fertige Datei mit einer Zeile auf stdout
            string line = null;
            Thread reader = new Thread(delegate() { try { line = proc.StandardOutput.ReadLine(); } catch { } });
            reader.IsBackground = true;
            reader.Start();
            if (!reader.Join(30000)) throw new TimeoutException("Piper antwortet nicht");
            if (line == null)
            {
                int code = 0;
                try { if (proc.WaitForExit(500)) code = proc.ExitCode; } catch { }
                if (code == -1073741515)   // 0xC0000135: DLL fehlt
                    throw new IOException("Piper startet nicht: Es fehlt die Microsoft Visual C++ Laufzeit (vc_redist.x64.exe von Microsoft installieren).");
                throw new IOException("Piper wurde beendet (Code " + code + ")");
            }
            string done = Path.Combine(CacheDir, tmp);
            string full = Path.Combine(CacheDir, j.File);
            if (!File.Exists(done)) throw new IOException("Piper hat keine Datei erzeugt");
            PadWav(done, 0.3);
            if (File.Exists(full)) File.Delete(full);
            File.Move(done, full);
            if (!loggedReady)
            {
                loggedReady = true;
                Log.Info("Neuronale Stimme bereit: " + j.Voice.Name + ", erster Satz in " + watch.ElapsedMilliseconds + " ms");
            }
            Prune();
        }

        /// <summary>
        /// Hängt Stille ans Ende einer WAV-Datei (PCM). Manche Audio-Treiber und Klangprogramme schneiden sonst
        /// das Ende kurzer Ansagen ab.
        /// </summary>
        public static void PadWav(string path, double seconds)
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length < 44 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE") return;
            int pos = 12, byteRate = 0, blockAlign = 2, dataPos = -1, dataLen = 0;
            while (pos + 8 <= b.Length)
            {
                string id = Encoding.ASCII.GetString(b, pos, 4);
                int len = BitConverter.ToInt32(b, pos + 4);
                if (id == "fmt " && pos + 24 <= b.Length)
                {
                    byteRate = BitConverter.ToInt32(b, pos + 16);
                    blockAlign = BitConverter.ToInt16(b, pos + 20);
                }
                if (id == "data")
                {
                    dataPos = pos;
                    dataLen = Math.Min(len, b.Length - pos - 8);
                    break;
                }
                pos += 8 + len + (len & 1);
            }
            if (dataPos < 0 || byteRate <= 0 || blockAlign <= 0) return;
            int pad = (int)(byteRate * seconds);
            pad -= pad % blockAlign;
            int end = dataPos + 8 + dataLen;
            byte[] o = new byte[end + pad];
            Buffer.BlockCopy(b, 0, o, 0, end);
            BitConverter.GetBytes(dataLen + pad).CopyTo(o, dataPos + 4);
            BitConverter.GetBytes(o.Length - 8).CopyTo(o, 4);
            File.WriteAllBytes(path, o);
        }

        /// <summary>JSON-Zeichenkette, nur ASCII (alles andere als \uXXXX), damit die Kodierung der Pipe keine Rolle spielt.</summary>
        static void Json(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                if (c == '"' || c == '\\') b.Append('\\').Append(c);
                else if (c < 0x20 || c > 0x7e) b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            b.Append('"');
        }

        static void StopProcess()
        {
            Process p = proc;
            proc = null;
            procKey = "";
            if (p == null) return;
            try
            {
                if (!p.HasExited)
                {
                    try { p.StandardInput.Close(); } catch { }
                    if (!p.WaitForExit(1500)) p.Kill();
                }
            }
            catch { }
            try { p.Dispose(); } catch { }
        }

        public static void Shutdown()
        {
            StopPlayback();
            lock (gate) queue.Clear();
            StopProcess();
        }

        static void SapiFallback(string text)
        {
            List<VoiceInfo> s = SapiVoices();
            if (s.Count > 0) Post(delegate { SapiSay(s[0], text, rate); });
        }

        static void Touch(string f)
        {
            try { File.SetLastWriteTime(f, DateTime.Now); } catch { }
        }

        static DateTime lastPrune = DateTime.MinValue;

        /// <summary>Zwischenspeicher klein halten: höchstens 600 Dateien, älteste zuerst weg.</summary>
        static void Prune()
        {
            if ((DateTime.Now - lastPrune).TotalHours < 6) return;
            lastPrune = DateTime.Now;
            try
            {
                FileInfo[] files = new DirectoryInfo(CacheDir).GetFiles("*.wav");
                if (files.Length <= 600) return;
                Array.Sort(files, delegate(FileInfo a, FileInfo b) { return a.LastWriteTime.CompareTo(b.LastWriteTime); });
                for (int i = 0; i < files.Length - 500; i++) try { files[i].Delete(); } catch { }
            }
            catch { }
        }

        // ---------------- Abspielen (MCI) ----------------

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string command, StringBuilder ret, int retLen, IntPtr callback);

        static bool open;

        static void Post(SendOrPostCallback d)
        {
            if (ui != null) ui.Post(d, null);
            else d(null);
        }

        static void PlayFile(string full, int mySeq)
        {
            postedAt = DateTime.Now;
            Post(delegate
            {
                if (mySeq != seq) return;
                try
                {
                    StopPlayback();
                    int rc = mciSendString("open \"" + full + "\" type waveaudio alias fuenfistimme", null, 0, IntPtr.Zero);
                    if (rc != 0)
                    {
                        Log.Info("Abspielen fehlgeschlagen (MCI " + rc + ")");
                        return;
                    }
                    open = true;
                    mciSendString("play fuenfistimme", null, 0, IntPtr.Zero);
                }
                catch (Exception ex)
                {
                    Log.Error("Abspielen", ex);
                }
            });
        }

        static void StopPlayback()
        {
            if (!open || !Native.IsWindows) return;
            try
            {
                mciSendString("stop fuenfistimme", null, 0, IntPtr.Zero);
                mciSendString("close fuenfistimme", null, 0, IntPtr.Zero);
            }
            catch { }
            open = false;
        }
    }

    /// <summary>
    /// Lädt Piper (Windows-Programm, GitHub) und die Stimme Thorsten (Hugging Face) in den Ordner „Stimmen“.
    /// Nur auf ausdrücklichen Klick in den Einstellungen; sonst greift Fünfi nie aufs Netz zu.
    /// </summary>
    static class VoiceDownload
    {
        const string PiperZip = "https://github.com/rhasspy/piper/releases/download/2023.11.14-2/piper_windows_amd64.zip";
        const string VoiceBase = "https://huggingface.co/rhasspy/piper-voices/resolve/v1.0.0/de/de_DE/thorsten/medium/de_DE-thorsten-medium";
        static bool running;

        public static void Start(Action<string> progress, Action<bool, string> done)
        {
            if (running) return;
            running = true;
            Thread t = new Thread(delegate()
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
                    string dir = Voice.VoicesDir;
                    Directory.CreateDirectory(dir);
                    if (!File.Exists(Voice.PiperExe))
                    {
                        string zip = Path.Combine(dir, "piper.zip.part");
                        Fetch(PiperZip, zip, "Lade Piper", progress);
                        progress("Entpacke Piper …");
                        using (ZipArchive za = ZipFile(zip))
                        {
                            foreach (ZipArchiveEntry e in za.Entries)
                            {
                                string target = Path.GetFullPath(Path.Combine(dir, e.FullName.Replace('/', Path.DirectorySeparatorChar)));
                                if (!target.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;
                                if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(target); continue; }
                                Directory.CreateDirectory(Path.GetDirectoryName(target));
                                using (Stream src = e.Open())
                                using (FileStream dst = File.Create(target)) src.CopyTo(dst);
                            }
                        }
                        File.Delete(zip);
                    }
                    string model = Path.Combine(dir, "de_DE-thorsten-medium.onnx");
                    if (!File.Exists(model + ".json")) Fetch(VoiceBase + ".onnx.json", model + ".json", "Lade Stimme", null);
                    if (!File.Exists(model))
                    {
                        Fetch(VoiceBase + ".onnx", model + ".part", "Lade Stimme Thorsten", progress);
                        File.Move(model + ".part", model);
                    }
                    Log.Info("Neuronale Stimme installiert: " + dir);
                    done(true, "Stimme Thorsten ist installiert");
                }
                catch (Exception ex)
                {
                    Log.Error("Stimme laden", ex);
                    done(false, "Laden fehlgeschlagen – nochmal versuchen");
                }
                finally
                {
                    running = false;
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        static ZipArchive ZipFile(string path)
        {
            return new ZipArchive(File.OpenRead(path), ZipArchiveMode.Read);
        }

        static void Fetch(string url, string file, string label, Action<string> progress)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "Fuenfi/" + AppInfo.Version;
            req.AllowAutoRedirect = true;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 60000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream src = resp.GetResponseStream())
            using (FileStream dst = File.Create(file))
            {
                long total = resp.ContentLength, got = 0;
                byte[] buf = new byte[1 << 16];
                int n, lastPct = -1;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    dst.Write(buf, 0, n);
                    got += n;
                    if (progress != null && total > 0)
                    {
                        int pct = (int)(got * 100 / total);
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            progress(label + " … " + pct + " %");
                        }
                    }
                }
            }
        }
    }
}
