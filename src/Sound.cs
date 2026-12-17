using System;
using System.IO;
using System.Media;
using System.Reflection;

namespace Fuenfi
{
    /// <summary>Sanfte, selbst erzeugte Klänge (keine Audiodateien nötig).</summary>
    static class Sound
    {
        static byte[] chime, start, tick, pop;
        static SoundPlayer current;
        public static bool Enabled = true;

        public static void Chime() { Play(ref chime, delegate { return Bell(new double[] { 659.25, 987.77, 1318.5 }, new double[] { 0, 0.22, 0.44 }, 2.2, 0.30); }); }
        public static void Start() { Play(ref start, delegate { return Bell(new double[] { 523.25, 783.99 }, new double[] { 0, 0.12 }, 0.9, 0.22); }); }
        public static void Tick() { Play(ref tick, delegate { return Bell(new double[] { 880 }, new double[] { 0 }, 0.7, 0.22); }); }
        public static void Pop() { Play(ref pop, delegate { return Bell(new double[] { 1046.5, 1318.5 }, new double[] { 0, 0.07 }, 0.45, 0.10); }); }

        delegate byte[] Maker();

        static void Play(ref byte[] cache, Maker make)
        {
            if (!Enabled || !Native.IsWindows) return;
            try
            {
                if (cache == null) cache = make();
                SoundPlayer p = new SoundPlayer(new MemoryStream(cache));
                p.Play();
                current = p;   // Referenz halten, solange abgespielt wird
            }
            catch (Exception ex)
            {
                Log.Error("Ton", ex);
            }
        }

        /// <summary>Glockenähnlicher Ton: Grundton plus Obertöne mit exponentiellem Abklingen.</summary>
        public static byte[] Bell(double[] freqs, double[] offsets, double seconds, double volume)
        {
            const int rate = 44100;
            int n = (int)(rate * seconds);
            double[] buf = new double[n];
            for (int k = 0; k < freqs.Length; k++)
            {
                int o = (int)(offsets[k] * rate);
                double f = freqs[k];
                for (int i = o; i < n; i++)
                {
                    double t = (i - o) / (double)rate;
                    double env = Math.Exp(-t * 3.2) * Math.Min(1.0, t / 0.006);
                    double v = Math.Sin(2 * Math.PI * f * t) + 0.35 * Math.Sin(2 * Math.PI * f * 2.0 * t) * Math.Exp(-t * 4)
                             + 0.12 * Math.Sin(2 * Math.PI * f * 3.01 * t) * Math.Exp(-t * 6);
                    buf[i] += v * env;
                }
            }
            double max = 0;
            foreach (double v in buf) max = Math.Max(max, Math.Abs(v));
            double scale = max > 0 ? volume / max : 0;
            int fade = Math.Min(n, rate / 20);
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(ms))
            {
                w.Write(new char[] { 'R', 'I', 'F', 'F' });
                w.Write(36 + n * 2);
                w.Write(new char[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(rate);
                w.Write(rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(new char[] { 'd', 'a', 't', 'a' });
                w.Write(n * 2);
                for (int i = 0; i < n; i++)
                {
                    double v = buf[i] * scale;
                    if (i > n - fade) v *= (n - i) / (double)fade;
                    w.Write((short)Math.Max(-32767, Math.Min(32767, v * 32767)));
                }
                w.Flush();
                return ms.ToArray();
            }
        }
    }

    /// <summary>Sprachansagen über die Windows-Sprachausgabe (SAPI), nur mit deutscher Stimme.</summary>
    static class Voice
    {
        static object sp;
        static bool tried;
        public static bool Enabled = true;

        public static bool Available
        {
            get
            {
                if (!tried) Init();
                return sp != null;
            }
        }

        public static void Say(string text)
        {
            if (!Enabled || !Native.IsWindows || string.IsNullOrEmpty(text)) return;
            try
            {
                if (!tried) Init();
                if (sp == null) return;
                // 1 = asynchron, 2 = Vorheriges abbrechen
                sp.GetType().InvokeMember("Speak", BindingFlags.InvokeMethod, null, sp, new object[] { text, 3 });
            }
            catch (Exception ex)
            {
                Log.Error("Sprachausgabe", ex);
            }
        }

        static void Init()
        {
            tried = true;
            if (!Native.IsWindows) return;
            try
            {
                Type t = Type.GetTypeFromProgID("SAPI.SpVoice");
                if (t == null) return;
                object v = Activator.CreateInstance(t);
                object voices = t.InvokeMember("GetVoices", BindingFlags.InvokeMethod, null, v, new object[] { "Language=407", "" });
                int count = (int)voices.GetType().InvokeMember("Count", BindingFlags.GetProperty, null, voices, null);
                if (count == 0)
                {
                    Log.Info("Keine deutsche Windows-Stimme gefunden – Sprachansagen bleiben stumm.");
                    return;
                }
                object token = voices.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, voices, new object[] { 0 });
                try
                {
                    t.InvokeMember("Voice", BindingFlags.PutRefDispProperty, null, v, new object[] { token });
                }
                catch
                {
                    t.InvokeMember("Voice", BindingFlags.SetProperty, null, v, new object[] { token });
                }
                try { t.InvokeMember("Rate", BindingFlags.SetProperty, null, v, new object[] { 1 }); } catch { }
                sp = v;
            }
            catch (Exception ex)
            {
                Log.Error("Sprachausgabe einrichten", ex);
                sp = null;
            }
        }
    }
}
