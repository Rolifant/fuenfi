using System;
using System.Collections.Generic;

namespace Fuenfi
{
    enum Reason { Interval, Meeting, Distraction, Restless, Manual, Welcome }

    /// <summary>Momentaufnahme des PC-Zustands, einmal pro Sekunde.</summary>
    class Snapshot
    {
        public double IdleSec;
        public string App = "";
        public string Title = "";
        public long Window;
        public bool Busy;
        public string BusyWhy = "";
        public bool MicActive;
        public List<string> MicApps = new List<string>();   // Kurznamen der Apps, die das Mikrofon gerade nutzen
    }

    interface IContextSource
    {
        Snapshot Read(DateTime now);
    }

    class NudgeRequest
    {
        public Reason Reason;
        public int ActiveMin;
        public string App = "";
        public int AppMin;
        public int Switches;
        public int MeetingMin;
        public string Breakpoint = "";
        public DateTime At;
    }

    /// <summary>
    /// Entscheidet, wann Fünfi anstupst. Reine Logik ohne Windows-Aufrufe (testbar).
    /// Grundidee: aktive PC-Zeit zählen (wie Workrave), bei Fälligkeit auf einen
    /// natürlichen Übergang warten (Iqbal &amp; Bailey: Hinweise an Übergängen stören weniger),
    /// dazu drei Situations-Auslöser: Meeting-Ende, Ablenkung, Unruhe.
    /// </summary>
    class Engine
    {
        public Settings S;
        readonly Random rnd;

        public double ActiveSec;
        public double TargetSec;
        public DateTime LastNudge = DateTime.MinValue;
        public int TodayCount;
        public DateTime Today = DateTime.MinValue;
        public DateTime PausedUntil = DateTime.MinValue;
        public bool UiBusy;
        public bool Waiting;
        public string LastBreakpointWhy = "";

        DateTime waitSince, waitDeadline;
        DateTime lastBreakpoint = DateTime.MinValue;
        DateTime lastTick = DateTime.MinValue;

        string curApp = "";
        long curWin;
        DateTime appSince = DateTime.MinValue;
        readonly List<DateTime> switches = new List<DateTime>();
        DateTime restlessCooldown = DateTime.MinValue;

        double micOnSec, micOffSec;
        DateTime meetingDueAt = DateTime.MinValue;
        int meetingMin;

        double distractSec, distractGap;
        string distractWord = "";
        DateTime distractCooldown = DateTime.MinValue;

        public event Action<NudgeRequest> Due;

        public Engine(Settings s, Random r)
        {
            S = s;
            rnd = r;
            NewTarget(1.0);
        }

        public void NewTarget(double factor)
        {
            double j = S.JitterPct / 100.0;
            double f = 1.0 + (rnd.NextDouble() * 2.0 - 1.0) * j;
            TargetSec = ActiveSec + Math.Max(3.0, S.IntervalMin * f * factor) * 60.0;
        }

        public bool IsQuiet(DateTime now)
        {
            if (!S.QuietOn || S.QuietFromMin == S.QuietToMin) return false;
            int m = now.Hour * 60 + now.Minute;
            if (S.QuietFromMin < S.QuietToMin) return m >= S.QuietFromMin && m < S.QuietToMin;
            return m >= S.QuietFromMin || m < S.QuietToMin;
        }

        public void Tick(DateTime now, Snapshot s)
        {
            double dt = lastTick == DateTime.MinValue ? 1.0 : (now - lastTick).TotalSeconds;
            lastTick = now;
            if (dt < 0) dt = 0;
            if (now.Date != Today)
            {
                Today = now.Date;
                TodayCount = 0;
            }
            if (dt > 90)
            {
                // Standby, Ruhezustand oder Uhrzeitsprung
                if (dt >= S.NaturalBreakMin * 60.0) NaturalBreak();
                dt = 1.0;
            }

            // 1. Aktive Zeit
            if (s.IdleSec >= S.NaturalBreakMin * 60.0)
            {
                if (ActiveSec > 0 || Waiting) NaturalBreak();
            }
            else if (s.IdleSec < 60)
            {
                ActiveSec += dt;
            }

            // 2. Vordergrund-Fenster: Übergänge und Fensterwechsel
            string app = s.App ?? "";
            if (app != curApp || s.Window != curWin)
            {
                bool procChange = app != curApp;
                if (procChange && curApp.Length > 0 && (now - appSince).TotalSeconds >= 45)
                    Breakpoint(now, "App-Wechsel");
                if (curApp.Length > 0 || curWin != 0) switches.Add(now);
                if (procChange) appSince = now;
                curApp = app;
                curWin = s.Window;
            }
            if (s.IdleSec >= 15 && s.IdleSec < 60) Breakpoint(now, "Denkpause");
            switches.RemoveAll(delegate(DateTime x) { return (now - x).TotalSeconds > 120; });

            // 3. Mikrofon: Meeting/Telefonat vorbei?
            bool micRaw = MicRelevant(s);
            if (micRaw)
            {
                micOnSec += dt;
                micOffSec = 0;
            }
            else if (micOnSec > 0)
            {
                micOffSec += dt;
                if (micOffSec >= 20)
                {
                    if (S.MeetingOn && micOnSec >= S.MeetingMinMin * 60.0 && micOnSec <= MicMaxCallSec)
                    {
                        meetingDueAt = now;
                        meetingMin = (int)Math.Round(micOnSec / 60.0);
                    }
                    micOnSec = 0;
                    micOffSec = 0;
                }
            }

            // 4. Ablenkung (Stichwörter im Fenstertitel)
            string word = MatchDistraction(s);
            if (word != null)
            {
                distractSec += dt;
                distractGap = 0;
                distractWord = word;
            }
            else
            {
                distractGap += dt;
                if (distractGap > 30) distractSec = 0;
            }

            // 5. Intervall fällig -> auf guten Moment warten
            if (!Waiting && ActiveSec >= TargetSec)
            {
                Waiting = true;
                waitSince = now;
                waitDeadline = now.AddMinutes(S.GraceMin);
            }

            Decide(now, s);
        }

        /// <summary>Länger als 4 Stunden am Stück „Mikrofon an“ ist kein Call, sondern eine App, die es dauerhaft offen hält.</summary>
        public const double MicMaxCallSec = 4 * 3600.0;

        public bool MicCall
        {
            // Auch in den 20 Sekunden Nachlauf nach dem Gespräch noch „im Call“ (Aussetzer abfangen)
            get { return micOnSec > 0 && micOnSec <= MicMaxCallSec; }
        }

        /// <summary>Mikrofon-Nutzung ohne die Dauernutzer aus den Einstellungen (etwa OBS).</summary>
        public bool MicRelevant(Snapshot s)
        {
            if (s.MicApps == null || s.MicApps.Count == 0) return s.MicActive;
            List<string> ignore = Settings.SplitList(S.MicIgnore);
            foreach (string a in s.MicApps)
                if (!ignore.Contains(a)) return true;
            return false;
        }

        void NaturalBreak()
        {
            ActiveSec = 0;
            Waiting = false;
            distractSec = 0;
            NewTarget(1.0);
        }

        void Breakpoint(DateTime now, string why)
        {
            lastBreakpoint = now;
            LastBreakpointWhy = why;
        }

        string MatchDistraction(Snapshot s)
        {
            if (!S.DistractionOn) return null;
            string title = (s.Title ?? "").ToLowerInvariant();
            string app = (s.App ?? "").ToLowerInvariant();
            if (app == "fuenfi") return null;
            foreach (string w in Settings.SplitList(S.DistractionWords))
            {
                if (title.Contains(w) || app == w) return w;
            }
            return null;
        }

        public bool Allowed(DateTime now, Snapshot s)
        {
            if (UiBusy) return false;
            if (now < PausedUntil) return false;
            if (IsQuiet(now)) return false;
            if (S.PauseFullscreen && s.Busy) return false;
            if (S.PauseMic && MicCall) return false;
            if (s.IdleSec >= 30) return false;   // niemand da, der es sehen würde
            if (Settings.SplitList(S.ExcludedApps).Contains((s.App ?? "").ToLowerInvariant())) return false;
            if (TodayCount >= S.MaxPerDay) return false;
            if (LastNudge != DateTime.MinValue && (now - LastNudge).TotalMinutes < S.MinGapMin) return false;
            return true;
        }

        void Decide(DateTime now, Snapshot s)
        {
            if (meetingDueAt != DateTime.MinValue && (now - meetingDueAt).TotalMinutes > 10)
                meetingDueAt = DateTime.MinValue;

            if (!Allowed(now, s)) return;

            if (meetingDueAt != DateTime.MinValue && (now - meetingDueAt).TotalSeconds < 20) return;   // Meeting-Anstupser hat Vorrang
            if (meetingDueAt != DateTime.MinValue)
            {
                NudgeRequest r = Make(Reason.Meeting, now);
                r.MeetingMin = meetingMin;
                meetingDueAt = DateTime.MinValue;
                Fire(r, now);
                return;
            }
            if (S.RestlessOn && switches.Count >= S.RestlessSwitches && now >= restlessCooldown)
            {
                NudgeRequest r = Make(Reason.Restless, now);
                r.Switches = switches.Count;
                switches.Clear();
                restlessCooldown = now.AddMinutes(30);
                Fire(r, now);
                return;
            }
            if (S.DistractionOn && distractSec >= S.DistractionMin * 60.0 && now >= distractCooldown)
            {
                NudgeRequest r = Make(Reason.Distraction, now);
                r.App = Pretty(distractWord);
                r.AppMin = (int)(distractSec / 60.0);
                distractSec = 0;
                distractCooldown = now.AddMinutes(45);
                Fire(r, now);
                return;
            }
            if (Waiting && (lastBreakpoint >= waitSince || now >= waitDeadline))
            {
                NudgeRequest r = Make(Reason.Interval, now);
                r.Breakpoint = lastBreakpoint >= waitSince ? LastBreakpointWhy : "Zeit";
                Fire(r, now);
            }
        }

        NudgeRequest Make(Reason reason, DateTime now)
        {
            NudgeRequest r = new NudgeRequest();
            r.Reason = reason;
            r.At = now;
            r.ActiveMin = (int)(ActiveSec / 60.0);
            return r;
        }

        void Fire(NudgeRequest r, DateTime now)
        {
            LastNudge = now;
            TodayCount++;
            Waiting = false;
            ActiveSec = 0;
            NewTarget(1.0);
            if (Due != null) Due(r);
        }

        // ---- Rückmeldungen aus der Oberfläche ----

        public void Snooze(DateTime now, int minutes)
        {
            Waiting = false;
            TargetSec = ActiveSec + minutes * 60.0;
            // Mindestabstand so setzen, dass er genau mit dem Schlummern endet
            LastNudge = now.AddMinutes(minutes - S.MinGapMin);
        }

        public void Ignored()
        {
            Waiting = false;
            TargetSec = ActiveSec + Math.Max(15.0, S.IntervalMin * 0.5) * 60.0;
        }

        public void PauseFor(DateTime now, int minutes)
        {
            PausedUntil = now.AddMinutes(minutes);
            Waiting = false;
        }

        public void PauseUntilTomorrow(DateTime now)
        {
            int to = S.QuietOn ? S.QuietToMin : 6 * 60;
            DateTime t = now.Date.AddMinutes(to);
            if (t <= now) t = t.AddDays(1);
            PausedUntil = t;
            Waiting = false;
        }

        public void Resume()
        {
            PausedUntil = DateTime.MinValue;
        }

        public void SessionDone(DateTime now)
        {
            ActiveSec = 0;
            Waiting = false;
            LastNudge = now;
            NewTarget(1.0);
        }

        public string Status(DateTime now)
        {
            if (now < PausedUntil)
                return "Pause bis " + (PausedUntil.Date == now.Date ? PausedUntil.ToString("HH:mm") : "morgen " + PausedUntil.ToString("HH:mm"));
            if (IsQuiet(now)) return "Ruhezeit bis " + TextUtil.Hm(S.QuietToMin);
            if (TodayCount >= S.MaxPerDay) return "Für heute genug angestupst";
            if (Waiting) return "Wartet auf einen guten Moment";
            int min = (int)Math.Ceiling(Math.Max(0, TargetSec - ActiveSec) / 60.0);
            return "Nächste Idee in ca. " + min + " Min. PC-Zeit";
        }

        public static string Pretty(string w)
        {
            switch (w)
            {
                case "youtube": return "YouTube";
                case "reddit": return "Reddit";
                case "instagram": return "Instagram";
                case "facebook": return "Facebook";
                case "tiktok": return "TikTok";
                case "netflix": return "Netflix";
                case "twitch": return "Twitch";
                case "9gag": return "9GAG";
                case "prime video": return "Prime Video";
                case "disney+": return "Disney+";
            }
            if (string.IsNullOrEmpty(w)) return "";
            return char.ToUpperInvariant(w[0]) + w.Substring(1);
        }
    }
}
