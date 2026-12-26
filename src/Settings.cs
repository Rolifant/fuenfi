using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Fuenfi
{
    class Settings
    {
        // Erinnerungen
        public int IntervalMin = 50;        // aktive PC-Minuten bis zum nächsten Anstupser
        public int JitterPct = 20;          // zufällige Streuung, damit es nicht vorhersehbar wird
        public int GraceMin = 10;           // so lange auf einen guten Moment warten
        public int MaxPerDay = 8;
        public int MinGapMin = 30;
        public int NaturalBreakMin = 5;     // so lange weg vom PC = Pause, Zähler beginnt neu
        public bool QuietOn = true;
        public int QuietFromMin = 21 * 60;
        public int QuietToMin = 8 * 60;

        // Session
        public int SessionMin = 5;
        public int MicroSec = 30;
        public bool SoundOn = true;
        public bool SpeechOn = true;
        public string VoiceId = "";         // leer = automatisch (neuronale Stimme, sonst Windows-Stimme)
        public int SpeechRate;              // −2 … +2
        public bool BeatVoiceOn = true;     // Takt ansagen (runter – eins …)
        public bool HotkeysOn = true;

        // Situationen
        public bool MeetingOn = true;
        public int MeetingMinMin = 10;
        public bool DistractionOn = true;
        public int DistractionMin = 12;
        public string DistractionWords = "youtube, reddit, instagram, facebook, tiktok, netflix, twitch, 9gag, prime video, disney+";
        public bool RestlessOn = true;
        public int RestlessSwitches = 20;
        public bool PauseFullscreen = true;
        public bool PauseMic = true;
        public string MicIgnore = "obs64, obs32, voicemeeter, voicemeeterpro, voicemeeter8, nvidia broadcast";
        public string ExcludedApps = "";

        public bool FirstRunDone = false;

        public static string FilePath
        {
            get { return Paths.Data("einstellungen.ini"); }
        }

        public Settings Clone()
        {
            return (Settings)MemberwiseClone();
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            Ini i = Ini.Load(FilePath);
            s.IntervalMin = i.GetInt("IntervallMinuten", s.IntervalMin, 5, 240);
            s.JitterPct = i.GetInt("StreuungProzent", s.JitterPct, 0, 60);
            s.GraceMin = i.GetInt("GutenMomentAbwartenMinuten", s.GraceMin, 0, 60);
            s.MaxPerDay = i.GetInt("HoechstensProTag", s.MaxPerDay, 1, 50);
            s.MinGapMin = i.GetInt("MindestabstandMinuten", s.MinGapMin, 5, 240);
            s.NaturalBreakMin = i.GetInt("PauseAbMinutenWeg", s.NaturalBreakMin, 2, 60);
            s.QuietOn = i.GetBool("Ruhezeit", s.QuietOn);
            s.QuietFromMin = TextUtil.ParseHm(i.Get("RuhezeitVon", ""), s.QuietFromMin);
            s.QuietToMin = TextUtil.ParseHm(i.Get("RuhezeitBis", ""), s.QuietToMin);
            s.SessionMin = i.GetInt("SessionMinuten", s.SessionMin, 1, 30);
            s.MicroSec = i.GetInt("ZappelSekunden", s.MicroSec, 10, 120);
            s.SoundOn = i.GetBool("Gong", s.SoundOn);
            s.SpeechOn = i.GetBool("Sprachansagen", s.SpeechOn);
            s.VoiceId = i.Get("Stimme", s.VoiceId).Trim();
            s.SpeechRate = i.GetInt("Sprechtempo", s.SpeechRate, -2, 2);
            s.BeatVoiceOn = i.GetBool("Taktansagen", s.BeatVoiceOn);
            s.HotkeysOn = i.GetBool("Tastenkuerzel", s.HotkeysOn);
            s.MeetingOn = i.GetBool("NachMeeting", s.MeetingOn);
            s.MeetingMinMin = i.GetInt("MeetingAbMinuten", s.MeetingMinMin, 2, 120);
            s.DistractionOn = i.GetBool("BeiAblenkung", s.DistractionOn);
            s.DistractionMin = i.GetInt("AblenkungMinuten", s.DistractionMin, 3, 120);
            s.DistractionWords = i.Get("AblenkungStichwoerter", s.DistractionWords);
            s.RestlessOn = i.GetBool("BeiUnruhe", s.RestlessOn);
            s.RestlessSwitches = i.GetInt("UnruheFensterwechsel", s.RestlessSwitches, 8, 100);
            s.PauseFullscreen = i.GetBool("StillBeiVollbild", s.PauseFullscreen);
            s.PauseMic = i.GetBool("StillBeiMikrofon", s.PauseMic);
            s.MicIgnore = i.Get("MikrofonDauernutzer", s.MicIgnore);
            s.ExcludedApps = i.Get("NieStoerenProgramme", s.ExcludedApps);
            s.FirstRunDone = i.GetBool("ErsterStartErledigt", s.FirstRunDone);
            return s;
        }

        public void Save()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("# Fünfi – Einstellungen. Am einfachsten über Rechtsklick auf Fünfi > Einstellungen ändern.");
            b.AppendLine("IntervallMinuten=" + IntervalMin);
            b.AppendLine("StreuungProzent=" + JitterPct);
            b.AppendLine("GutenMomentAbwartenMinuten=" + GraceMin);
            b.AppendLine("HoechstensProTag=" + MaxPerDay);
            b.AppendLine("MindestabstandMinuten=" + MinGapMin);
            b.AppendLine("PauseAbMinutenWeg=" + NaturalBreakMin);
            b.AppendLine("Ruhezeit=" + B(QuietOn));
            b.AppendLine("RuhezeitVon=" + TextUtil.Hm(QuietFromMin));
            b.AppendLine("RuhezeitBis=" + TextUtil.Hm(QuietToMin));
            b.AppendLine("SessionMinuten=" + SessionMin);
            b.AppendLine("ZappelSekunden=" + MicroSec);
            b.AppendLine("Gong=" + B(SoundOn));
            b.AppendLine("Sprachansagen=" + B(SpeechOn));
            b.AppendLine("Stimme=" + VoiceId);
            b.AppendLine("Sprechtempo=" + SpeechRate);
            b.AppendLine("Taktansagen=" + B(BeatVoiceOn));
            b.AppendLine("Tastenkuerzel=" + B(HotkeysOn));
            b.AppendLine("NachMeeting=" + B(MeetingOn));
            b.AppendLine("MeetingAbMinuten=" + MeetingMinMin);
            b.AppendLine("BeiAblenkung=" + B(DistractionOn));
            b.AppendLine("AblenkungMinuten=" + DistractionMin);
            b.AppendLine("AblenkungStichwoerter=" + DistractionWords);
            b.AppendLine("BeiUnruhe=" + B(RestlessOn));
            b.AppendLine("UnruheFensterwechsel=" + RestlessSwitches);
            b.AppendLine("StillBeiVollbild=" + B(PauseFullscreen));
            b.AppendLine("StillBeiMikrofon=" + B(PauseMic));
            b.AppendLine("MikrofonDauernutzer=" + MicIgnore);
            b.AppendLine("NieStoerenProgramme=" + ExcludedApps);
            b.AppendLine("ErsterStartErledigt=" + B(FirstRunDone));
            try
            {
                File.WriteAllText(FilePath, b.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex)
            {
                Log.Error("Einstellungen speichern", ex);
            }
        }

        static string B(bool v)
        {
            return v ? "ja" : "nein";
        }

        public static List<string> SplitList(string s)
        {
            List<string> r = new List<string>();
            if (string.IsNullOrEmpty(s)) return r;
            foreach (string p in s.Split(new char[] { ',', ';', '\n' }))
            {
                string t = p.Trim().ToLowerInvariant();
                if (t.EndsWith(".exe")) t = t.Substring(0, t.Length - 4);
                if (t.Length > 0 && !r.Contains(t)) r.Add(t);
            }
            return r;
        }
    }
}
