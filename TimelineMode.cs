// Alternate Timeline Mode, part 3: the game side. The timeline select screen, binding a story to a
// 202X save profile, reading the game world for the story's conditions, Osana's suspicion and tailing,
// the dialogue box, the journal, the HUD and the ending screen.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;
using YanSimModMenu.Endless;
using YanSimModMenu.Story;

namespace YanSimModMenu
{
    public class TimelineMode : IStoryHost
    {
        const int OsanaId = 11, TaroId = 1;
        readonly ManualLogSource log;
        readonly string dir;
        readonly ConfigEntry<KeyCode> cfgKey, cfgJournalKey;
        readonly ConfigEntry<string> cfgPending;
        readonly Dictionary<string, Script> scripts = new Dictionary<string, Script>();

        // the story being played (null when none)
        TimelineInfo info;
        Script script;
        Run run;
        Runner runner;

        public static TimelineMode Create(ConfigFile config, ManualLogSource log)
        {
            try { return new TimelineMode(config, log); }
            catch (Exception e) { log.LogError("Alternate Timelines couldn't start: " + e); return null; }
        }

        TimelineMode(ConfigFile config, ManualLogSource log)
        {
            this.log = log;
            cfgKey = config.Bind("Timelines", "WindowKey", KeyCode.F9, "Opens the Alternate Timelines screen.");
            cfgJournalKey = config.Bind("Timelines", "JournalKey", KeyCode.L, "Opens the timeline journal (documents, decisions, Osana) while a timeline is being played.");
            cfgPending = config.Bind("Timelines", "StartOnNextNewGame", "", "Set from the Alternate Timelines screen: the timeline that starts on the next new 202X game.");
            dir = Path.Combine(Paths.ConfigPath, "AlternateTimelines");
            Directory.CreateDirectory(dir);
            foreach (TimelineInfo t in Timelines.All.Where(t => t.Playable))
            {
                Script s = Script.Parse(t.Script);
                List<string> bad = s.Check(Runner.EngineNames);
                foreach (string b in bad) log.LogWarning("[Timelines] " + t.Id + ": " + b);
                scripts[t.Id] = s;
            }
            SceneManager.sceneLoaded += OnSceneLoaded;
            log.LogInfo("Alternate Timelines ready (" + scripts.Count + " playable of " + Timelines.All.Count + "). Press " + cfgKey.Value + " for the timeline screen.");
        }

        // ==================================================================
        //  Saves: one file per timeline and 202X save profile, with a checkpoint at the start of each day
        // ==================================================================
        class Run
        {
            public string Timeline;
            public int Profile;
            public StoryState State;
            public int Day, BaseGone, GoneDayStart;
            public double WatchToday, DeathSusToday, Playtime;
            public JObj Checkpoints = new JObj();     // "1".."5" -> state at the start of that day
            public bool EndShown;
        }

        string RunPath(string timeline, int profile) { return Path.Combine(Path.Combine(dir, timeline), "profile_" + profile + ".json"); }

        void SaveRun()
        {
            if (run == null) return;
            try
            {
                JObj o = new JObj();
                o["Timeline"] = run.Timeline; o["Profile"] = (long)run.Profile; o["Day"] = (long)run.Day;
                o["BaseGone"] = (long)run.BaseGone; o["GoneDayStart"] = (long)run.GoneDayStart;
                o["WatchToday"] = run.WatchToday; o["DeathSusToday"] = run.DeathSusToday; o["Playtime"] = Math.Round(run.Playtime);
                o["EndShown"] = run.EndShown;
                run.State.Updated = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
                o["State"] = run.State.ToJson();
                o["Checkpoints"] = run.Checkpoints;
                string p = RunPath(run.Timeline, run.Profile);
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                Json.WriteFileAtomic(p, Json.Write(o));
            }
            catch (Exception e) { log.LogWarning("[Timelines] Couldn't save: " + e.Message); }
        }

        Run LoadRun(string timeline, int profile)
        {
            string p = RunPath(timeline, profile);
            if (!File.Exists(p) || !scripts.ContainsKey(timeline)) return null;
            JObj o = (JObj)Json.Parse(File.ReadAllText(p));
            Run r = new Run
            {
                Timeline = timeline, Profile = profile, Day = (int)o.Num("Day"), BaseGone = (int)o.Num("BaseGone"), GoneDayStart = (int)o.Num("GoneDayStart"),
                WatchToday = o.Num("WatchToday"), DeathSusToday = o.Num("DeathSusToday"), Playtime = o.Num("Playtime"),
                EndShown = o.Bool("EndShown"),
                State = StoryState.FromJson(o.Obj("State"), scripts[timeline]),
                Checkpoints = o.Obj("Checkpoints") ?? new JObj(),
            };
            return r;
        }

        // records.json: endings reached in every timeline, on any profile
        JObj records;
        JObj Records
        {
            get
            {
                if (records != null) return records;
                try { string p = Path.Combine(dir, "records.json"); records = File.Exists(p) ? (JObj)Json.Parse(File.ReadAllText(p)) : new JObj(); }
                catch (Exception) { records = new JObj(); }
                return records;
            }
        }
        JObj TimelineRecord(string id)
        {
            JObj r = Records.Obj(id);
            if (r == null) { r = new JObj(); r["Endings"] = new JObj(); Records[id] = r; }
            return r;
        }
        void Record(string timeline, Ending e, string grade)
        {
            JObj ends = TimelineRecord(timeline).Obj("Endings");
            JObj er = ends.Obj(e.Id) ?? new JObj();
            string best = er.Str("BestGrade");
            if (best.Length == 0 || "SABCD".IndexOf(grade, StringComparison.Ordinal) < "SABCD".IndexOf(best, StringComparison.Ordinal)) er["BestGrade"] = grade;
            er["Times"] = (long)er.Num("Times") + 1;
            if (er.Str("First").Length == 0) er["First"] = DateTime.Now.ToString("yyyy-MM-dd");
            ends[e.Id] = er;
            try { Json.WriteFileAtomic(Path.Combine(dir, "records.json"), Json.Write(Records)); } catch (Exception x) { log.LogWarning("[Timelines] records: " + x.Message); }
        }
        int EndingsFound(string timeline) { JObj e = TimelineRecord(timeline).Obj("Endings"); return e == null ? 0 : e.Keys.Count(); }

        // ==================================================================
        //  Which game this is: 202X story mode (not 1980s, not Custom, not Mission Mode)
        // ==================================================================
        static bool Is202X()
        {
            try { return !GameGlobals.Eighties && !GameGlobals.CustomMode && !MissionModeGlobals.MissionMode; }
            catch (Exception) { return false; }
        }

        YandereScript yan;
        StudentManagerScript sm;
        string note = "";

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                yan = null; sm = null; tailing = null;
                CloseDialogue();
                // Friday's school day ended (Ayano went home) without the story's last scene
                if ((scene.name == "HomeScene" || scene.name == "CalendarScene") && run != null && run.State.Ending.Length == 0 && run.Day == 5 && run.State.Fired.Contains("opening"))
                {
                    FinishWithout("Friday is over");
                    return;
                }
                if (scene.name != "SchoolScene") return;
                if (!Is202X()) { Unbind(); return; }
                int profile = GameGlobals.Profile, week = DateGlobals.Week, day = (int)DateGlobals.Weekday;
                yan = UnityEngine.Object.FindObjectOfType<YandereScript>();
                sm = yan != null ? yan.StudentManager : UnityEngine.Object.FindObjectOfType<StudentManagerScript>();
                ReadGlobals(week, day);

                // A new game was started for a timeline: Monday of week 1.
                string pending = cfgPending.Value;
                if (pending.Length > 0 && scripts.ContainsKey(pending) && week == 1 && day == 1 && DayStartsFresh())
                {
                    Begin(pending, profile);
                    cfgPending.Value = "";
                    return;
                }

                // Otherwise: carry on with this profile's timeline, if it has one.
                run = null; script = null; runner = null; info = null;
                foreach (string id in scripts.Keys)
                {
                    Run r = LoadRun(id, profile);
                    if (r == null) continue;
                    Bind(r);
                    break;
                }
                if (run == null) return;
                if (run.State.Ending.Length > 0) return;            // finished: the game goes on as normal
                if (week != 1 || day < 1 || day > 5)
                {
                    // the week ended without the story's final scene
                    FinishWithout(week != 1 ? "the week is over" : "the weekend");
                    return;
                }
                StartDay(day);
            }
            catch (Exception e) { log.LogError("[Timelines] Scene load: " + e); }
        }

        // Only Monday morning of a fresh game counts as a new game (the clock hasn't run).
        bool DayStartsFresh()
        {
            try { return sm == null || sm.Clock == null || sm.Clock.HourTime < 7.5f; } catch (Exception) { return true; }
        }

        void Begin(string id, int profile)
        {
            Run r = new Run { Timeline = id, Profile = profile, State = StoryState.New(scripts[id]), Day = 0 };
            r.State.Profile = profile;
            r.State.Started = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
            string old = RunPath(id, profile);
            if (File.Exists(old)) { try { File.Copy(old, old + ".previous", true); } catch (Exception) { } }
            Bind(r);
            r.BaseGone = Gone(true);
            StartDay(1);
            Toast(info.Name + " begins.");
            log.LogInfo("[Timelines] \"" + info.Name + "\" started on profile " + profile + ".");
        }

        void Bind(Run r)
        {
            run = r;
            info = Timelines.Get(r.Timeline);
            script = scripts[r.Timeline];
            runner = new Runner(script, r.State, this);
        }

        void Unbind() { run = null; runner = null; script = null; info = null; }

        // Start of a school day. Loading an earlier day (or the same day again) goes back to that day's checkpoint.
        void StartDay(int day)
        {
            string key = day.ToString();
            if (run.Checkpoints.Has(key) && day <= run.Day)
            {
                JObj cp = run.Checkpoints.Obj(key);
                run.State = StoryState.FromJson(cp.Obj("State"), script);
                run.WatchToday = 0; run.DeathSusToday = 0;
                runner = new Runner(script, run.State, this);
                // later checkpoints belong to a future that didn't happen
                foreach (string k in run.Checkpoints.Keys.ToList()) if (int.Parse(k) > day) run.Checkpoints.Remove(k);
                if (day < run.Day) Toast("The timeline went back to " + DayName(day) + " with your save.");
            }
            else
            {
                run.WatchToday = 0; run.DeathSusToday = 0;
                // talk at school: a bad reputation makes her more sure
                if (day > 1 && Reputation() < -33) AddSuspicion(5, "rumors");
                JObj cp = new JObj();
                cp["State"] = run.State.ToJson();
                run.Checkpoints[key] = cp;
            }
            run.Day = day;
            run.GoneDayStart = Gone(true);
            SaveRun();
        }

        static string DayName(int d) { string[] n = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" }; return d >= 0 && d < 7 ? n[d] : "day " + d; }

        void FinishWithout(string why)
        {
            string id = OsanaAlive() ? "doubts" : "silenced";
            if (!run.State.Fired.Contains("mon_talk")) id = "doubts";
            run.State.Ending = id;
            log.LogInfo("[Timelines] The story ended without its final scene (" + why + "): " + id);
            ShowEnding(id);
        }

        // ==================================================================
        //  The world, as the story sees it
        // ==================================================================
        StudentScript Student(int id)
        {
            try { return sm != null && sm.Students != null && id < sm.Students.Length ? sm.Students[id] : null; } catch (Exception) { return null; }
        }

        // The game keeps its records in PlayerPrefs (the registry on Windows), which is slow to read.
        // They only change between days, so they are read once when the school day loads.
        int curDay, curWeek;
        readonly HashSet<int> goneAtLoad = new HashSet<int>();

        void ReadGlobals(int week, int day)
        {
            curWeek = week; curDay = day;
            goneAtLoad.Clear();
            for (int id = 2; id < 100; id++)
                if (StudentGlobals.GetStudentDead(id) || StudentGlobals.GetStudentKidnapped(id) || StudentGlobals.GetStudentMissing(id)) goneAtLoad.Add(id);
            goneCheck = 0f;
        }

        bool OsanaAlive()
        {
            if (goneAtLoad.Contains(OsanaId)) return false;
            StudentScript o = Student(OsanaId);
            return o == null || o.Alive;
        }

        float goneCheck; int goneCache;
        // Students who are dead, kidnapped or missing: the game's records from the start of the day,
        // plus this scene's students who have died since.
        int Gone(bool now)
        {
            if (!now && Time.unscaledTime < goneCheck) return goneCache;
            goneCheck = Time.unscaledTime + 1f;
            int n = goneAtLoad.Count;
            try
            {
                if (sm != null && sm.Students != null)
                    for (int id = 2; id < 100 && id < sm.Students.Length; id++)
                    {
                        StudentScript s = sm.Students[id];
                        if (s != null && !s.Alive && !goneAtLoad.Contains(id)) n++;
                    }
            }
            catch (Exception) { }
            goneCache = n;
            return n;
        }

        float Reputation() { try { return sm != null && sm.Reputation != null ? sm.Reputation.Reputation : 0f; } catch (Exception) { return 0f; } }

        bool InClass()
        {
            try { int p = sm.Clock.Period; return p == 2 || p == 4; } catch (Exception) { return false; }
        }

        bool Playing
        {
            get
            {
                return run != null && yan != null && sm != null && Time.timeScale > 0f && yan.CanMove && !yan.Attacking && !dialogueOpen && endingShown == null && !journalOpen;
            }
        }

        bool seesCache; float seesCheck;
        bool Sees()
        {
            if (Time.unscaledTime < seesCheck) return seesCache;
            seesCheck = Time.unscaledTime + 0.25f;
            StudentScript o = Student(OsanaId);
            seesCache = false;
            try { if (o != null && o.Alive && yan != null && !InClass()) seesCache = o.CanSeeObject(yan.gameObject); } catch (Exception) { }
            return seesCache;
        }

        static float Dist(Component a, Component b) { return a != null && b != null ? Vector3.Distance(a.transform.position, b.transform.position) : 999f; }

        public double World(string name, out bool known)
        {
            known = true;
            try
            {
                StudentScript o = Student(OsanaId);
                switch (name)
                {
                    case "day": return curDay;
                    case "week": return curWeek;
                    case "hour": return sm != null && sm.Clock != null ? sm.Clock.HourTime : 0;
                    case "near": return InClass() || o == null || !o.Alive ? 999 : Dist(o, yan);
                    case "sees": return Sees() ? 1 : 0;
                    case "alive": return OsanaAlive() ? 1 : 0;
                    case "murders": return Math.Max(0, Gone(false) - run.BaseGone);
                    case "deaths_today": return Math.Max(0, Gone(false) - run.GoneDayStart);
                    case "reputation": return Reputation();
                    case "bloody": return yan != null && yan.Bloodiness > 0f ? 1 : 0;
                    case "armed": return yan != null && yan.Armed ? 1 : 0;
                    case "insane": return yan != null && yan.Sanity < 33.334f ? 1 : 0;
                    case "carrying": return yan != null && (yan.Carrying || yan.Dragging) ? 1 : 0;
                    case "senpai_near": { StudentScript t = Student(TaroId); return t == null || !t.Alive ? 999 : Dist(t, yan); }
                    case "rival_witnessed": return o != null && o.WitnessedMurder ? 1 : 0;
                    case "playing": return Playing ? 1 : 0;
                    case "in_event": return o != null && o.InEvent ? 1 : 0;
                }
            }
            catch (Exception) { return 0; }
            known = false;
            return 0;
        }

        // ==================================================================
        //  Story actions
        // ==================================================================
        StudentScript tailing;
        float tailUntil, keepAwayTime;
        bool keepAway;

        public void Do(string action, string arg)
        {
            switch (action)
            {
                case "tail":
                {
                    float secs = 40f;
                    float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out secs);
                    StartTail(secs);
                    break;
                }
                case "keep_away": keepAway = true; keepAwayTime = 0f; break;
                default: log.LogWarning("[Timelines] Unknown story action: " + action); break;
            }
        }

        // Osana follows Ayano the way a student does when Ayano asks them to follow her (the game's own
        // follower state, set up as TalkingScript does it), and stops with the game's StopFollowing().
        void StartTail(float secs)
        {
            StudentScript o = Student(OsanaId);
            if (o == null || !o.Alive || yan == null) return;
            if (o.Following || o.InEvent || o.Alarmed || o.Fleeing || o.Meeting || !o.Routine || yan.Follower != null || yan.Followers > 0)
            {
                log.LogInfo("[Timelines] Osana can't follow right now (busy, or Ayano already has a follower).");
                return;
            }
            try
            {
                o.Pathfinding.target = yan.transform;
                o.FollowCountdown.Sprite.fillAmount = 1f;
                o.FollowCountdown.Speed = 1f / 35f;
                o.FollowCountdown.gameObject.SetActive(true);
                yan.Follower = o;
                yan.Followers++;
                o.Following = true;
                o.Hurry = false;
                tailing = o;
                tailUntil = Time.time + secs;
                tailEvidenceAt = 0f;
            }
            catch (Exception e) { log.LogWarning("[Timelines] Tail: " + e.Message); tailing = null; }
        }

        void StopTail()
        {
            StudentScript o = tailing;
            tailing = null;
            try { if (o != null && o.Following && o.Alive && yan != null && yan.Follower == o) o.StopFollowing(); } catch (Exception e) { log.LogWarning("[Timelines] Stop tail: " + e.Message); }
        }

        float tailEvidenceAt;

        void AddSuspicion(double n, string why)
        {
            double s;
            run.State.Vars.TryGetValue("suspicion", out s);
            run.State.Vars["suspicion"] = Math.Max(0, Math.Min(100, s + n));
        }

        double Suspicion { get { double s; return run != null && run.State.Vars.TryGetValue("suspicion", out s) ? s : 0; } }

        // What Osana notices on her own, every frame while playing.
        void Watch(float dt)
        {
            StudentScript o = Student(OsanaId);
            if (o == null || !o.Alive || !run.State.Fired.Contains("opening")) return;
            if (Sees() && run.WatchToday < 40)
            {
                double rate = 0;
                if (yan.Bloodiness > 0f) rate += 6;
                if (yan.Armed) rate += 3;
                if (yan.Carrying || yan.Dragging) rate += 8;
                if (yan.Sanity < 33.334f) rate += 2;
                if (rate > 0)
                {
                    double add = Math.Min(rate * dt, 40 - run.WatchToday);
                    run.WatchToday += add;
                    double before = Suspicion;
                    AddSuspicion(add, "saw");
                    if (Tier(before) != Tier(Suspicion)) Toast("Osana: " + TierName(Suspicion));
                    // while she is following you, what she sees is evidence
                    if (tailing != null && Time.time > tailEvidenceAt)
                    {
                        tailEvidenceAt = Time.time + 20f;
                        double ev; run.State.Vars.TryGetValue("evidence", out ev);
                        run.State.Vars["evidence"] = ev + 1;
                        Toast("Osana saw something. (Evidence " + (ev + 1) + ")");
                    }
                }
            }
            // new deaths today make her uneasy
            int today = Gone(false) - run.GoneDayStart;
            double want = Math.Min(15, today * 5);
            if (want > run.DeathSusToday) { AddSuspicion(want - run.DeathSusToday, "deaths"); run.DeathSusToday = want; }
        }

        static int Tier(double s) { return s >= 100 ? 4 : s >= 75 ? 3 : s >= 50 ? 2 : s >= 25 ? 1 : 0; }
        static string TierName(double s)
        {
            switch (Tier(s)) { case 4: return "certain"; case 3: return "closing in"; case 2: return "investigating"; case 1: return "suspicious"; default: return "uneasy"; }
        }

        // ==================================================================
        //  Update
        // ==================================================================
        bool selectOpen, journalOpen, dialogueOpen;
        float prevScale = 1f, saveAt, dueCheck;

        public void Update()
        {
            if (Input.GetKeyDown(cfgKey.Value)) { selectOpen = !selectOpen; if (selectOpen) ShowCursor(); }
            if (run == null || SceneManager.GetActiveScene().name != "SchoolScene") return;
            if (endingShown != null) return;
            if (Input.GetKeyDown(cfgJournalKey.Value) && !dialogueOpen) { journalOpen = !journalOpen; if (journalOpen) ShowCursor(); }
            if (run.State.Ending.Length > 0) return;
            try { UpdateStory(); }
            catch (Exception e) { log.LogError("[Timelines] " + e); CloseDialogue(); }
        }

        void UpdateStory()
        {
            if (yan == null) { yan = UnityEngine.Object.FindObjectOfType<YandereScript>(); if (yan != null) sm = yan.StudentManager; if (yan == null) return; }
            float dt = Time.deltaTime;
            if (Time.timeScale > 0f && !dialogueOpen) run.Playtime += Time.unscaledDeltaTime;

            if (dialogueOpen)
            {
                for (int i = 0; i < Math.Min(9, runner.ShownChoices.Count); i++)
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { Choose(i); return; }
                if (runner.ShownChoices.Count == 0 && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))) Advance();
                return;
            }

            if (tailing != null && (Time.time > tailUntil || InClass() || !tailing.Alive || !tailing.Following)) StopTail();
            if (keepAway && run.State.Flags.Contains("blackmail") && Playing)
            {
                StudentScript t = Student(TaroId);
                if (t != null && Dist(t, yan) < 5f) keepAwayTime += dt;
                if (keepAwayTime > 20f && !run.State.Flags.Contains("broke_deal")) run.State.Flags.Add("broke_deal");
            }
            if (Playing) Watch(dt);

            if (Playing && Time.unscaledTime >= dueCheck)
            {
                dueCheck = Time.unscaledTime + 0.2f;
                StoryEvent e = runner.Due();
                if (e != null)
                {
                    log.LogInfo("[Timelines] Event: " + e.Id);
                    runner.Start(e);
                    AfterStep();
                }
            }
            if (Time.unscaledTime > saveAt) { saveAt = Time.unscaledTime + 30f; SaveRun(); }
        }

        void Advance() { runner.Next(); AfterStep(); }
        void Choose(int i)
        {
            runner.Choose(i, World("day", out bool k1), World("hour", out bool k2));
            AfterStep();
        }

        // After the story moved: show the line, or close the box; an ending opens the ending screen.
        void AfterStep()
        {
            if (runner.ShownLine != null || runner.ShownChoices.Count > 0) { OpenDialogue(); return; }
            CloseDialogue();
            SaveRun();
            if (runner.EndingReached != null) { string id = runner.EndingReached; runner.EndingReached = null; ShowEnding(id); }
        }

        void OpenDialogue()
        {
            if (!dialogueOpen) { prevScale = Time.timeScale > 0f ? Time.timeScale : 1f; dialogueOpen = true; }
            Time.timeScale = 0f;
            ShowCursor();
        }

        void CloseDialogue()
        {
            if (!dialogueOpen) return;
            dialogueOpen = false;
            if (Time.timeScale == 0f) Time.timeScale = prevScale;
        }

        static void ShowCursor() { Cursor.visible = true; Cursor.lockState = CursorLockMode.None; }

        readonly List<KeyValuePair<string, float>> toasts = new List<KeyValuePair<string, float>>();
        public void Toast(string text)
        {
            toasts.Add(new KeyValuePair<string, float>(text, Time.unscaledTime + 5f));
            if (toasts.Count > 4) toasts.RemoveAt(0);
            log.LogInfo("[Timelines] " + text);
        }

        // ==================================================================
        //  Endings
        // ==================================================================
        Ending endingShown;
        string endingGrade = "";
        float endingScale = 1f;

        void ShowEnding(string id)
        {
            Ending e;
            if (!script.Endings.TryGetValue(id, out e)) { log.LogWarning("[Timelines] No ending " + id); return; }
            StopTail();
            CloseDialogue();
            run.State.Ending = id;
            endingGrade = Runner.Grade(e, run.State);
            if (!run.EndShown) { Record(run.Timeline, e, endingGrade); run.EndShown = true; }
            SaveRun();
            endingShown = e;
            journalOpen = false;
            endingScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            ShowCursor();
            log.LogInfo("[Timelines] Ending: " + e.Title + " (" + e.Category + ", grade " + endingGrade + ")");
        }

        // ==================================================================
        //  Drawing
        // ==================================================================
        GUIStyle box, name, text, small, big, hud;
        readonly Dictionary<int, Texture2D> portraits = new Dictionary<int, Texture2D>();
        Texture2D dark;

        void Styles()
        {
            if (box != null) return;
            dark = new Texture2D(1, 1); dark.SetPixel(0, 0, new Color(0.05f, 0.02f, 0.06f, 0.92f)); dark.Apply();
            box = new GUIStyle(GUI.skin.box) { normal = { background = dark } };
            name = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, richText = true, normal = { textColor = new Color(1f, 0.55f, 0.75f) } };
            text = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, richText = true, normal = { textColor = Color.white } };
            small = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true, normal = { textColor = new Color(0.9f, 0.9f, 0.9f) } };
            big = new GUIStyle(GUI.skin.label) { fontSize = 40, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, richText = true, normal = { textColor = new Color(1f, 0.4f, 0.6f) } };
            hud = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true };
        }

        Texture2D Portrait(int id)
        {
            Texture2D t;
            if (portraits.TryGetValue(id, out t)) return t;
            t = null;
            try
            {
                // Ayano's portrait is YanderePortrait.png (the game writes it with her current look);
                // Portraits/Student_0.png is not Ayano.
                string p = id < 0 ? Path.Combine(Application.streamingAssetsPath, "YanderePortrait.png")
                                  : Path.Combine(Path.Combine(Application.streamingAssetsPath, "Portraits"), "Student_" + id + ".png");
                if (File.Exists(p))
                {
                    // ImageConversion.LoadImage(Texture2D, byte[], bool), found by reflection (its span overload can't be compiled against here)
                    t = new Texture2D(2, 2);
                    System.Reflection.MethodInfo load = typeof(ImageConversion).GetMethod("LoadImage", new[] { typeof(Texture2D), typeof(byte[]), typeof(bool) });
                    if (load == null || !(bool)load.Invoke(null, new object[] { t, File.ReadAllBytes(p), false })) t = null;
                }
            }
            catch (Exception) { t = null; }
            portraits[id] = t;
            return t;
        }

        public bool WindowOpen { get { return selectOpen || journalOpen || dialogueOpen || endingShown != null; } }

        public void OnGUI()
        {
            Styles();
            string sc = SceneManager.GetActiveScene().name;
            if (!selectOpen && (sc == "NewTitleScene" || sc == "TitleScene"))
                if (GUI.Button(new Rect(Screen.width - 190, 50, 180, 34), "ALTERNATE TIMELINES (" + cfgKey.Value + ")")) { selectOpen = true; ShowCursor(); }

            if (run != null && endingShown != null) { DrawEnding(); return; }
            if (run != null && sc == "SchoolScene")
            {
                if (run.State.Ending.Length == 0 && !dialogueOpen) DrawHud();
                if (dialogueOpen) DrawDialogue();
                if (journalOpen) journalRect = GUI.Window(0x7A1E, journalRect, DrawJournal, "TIMELINE JOURNAL  -  " + info.Name);
            }
            DrawToasts();
            if (selectOpen) selectRect = GUI.Window(0x7A1D, selectRect, DrawSelect, "ALTERNATE TIMELINES");
        }

        void DrawToasts()
        {
            toasts.RemoveAll(t => t.Value < Time.unscaledTime);
            for (int i = 0; i < toasts.Count; i++)
            {
                Rect r = new Rect(Screen.width / 2f - 300, 70 + i * 34, 600, 30);
                GUI.Box(r, "", box);
                GUI.Label(new Rect(r.x + 10, r.y + 4, r.width - 20, 24), toasts[i].Key, small);
            }
        }

        void DrawHud()
        {
            double s = Suspicion, ev, trust;
            run.State.Vars.TryGetValue("evidence", out ev);
            run.State.Vars.TryGetValue("trust", out trust);
            Rect r = new Rect(10, 10, 430, run.State.Objective.Length > 0 ? 96 : 58);
            GUI.Box(r, "", box);
            GUI.Label(new Rect(20, 14, 410, 22), "<b>" + info.Name.ToUpper() + "</b>   " + DayName(curDay) + (tailing != null ? "   <color=#ff6688>Osana is following you</color>" : ""), hud);
            Color c = s >= 75 ? new Color(1f, 0.2f, 0.25f) : s >= 50 ? new Color(1f, 0.55f, 0.2f) : s >= 25 ? new Color(1f, 0.85f, 0.3f) : new Color(0.5f, 0.9f, 0.6f);
            GUI.Label(new Rect(20, 36, 120, 22), "Suspicion", hud);
            GUI.DrawTexture(new Rect(100, 41, 200, 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, new Color(0.25f, 0.25f, 0.25f, 1f), 0, 0);
            GUI.DrawTexture(new Rect(100, 41, (float)(2 * s), 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, false, 0, c, 0, 0);
            GUI.Label(new Rect(308, 36, 140, 22), (int)s + "  " + TierName(s), hud);
            if (run.State.Objective.Length > 0) GUI.Label(new Rect(20, 58, 410, 44), "<color=#ffd0e0>" + run.State.Objective + "</color>", hud);
            GUI.Label(new Rect(10, r.yMax + 2, 430, 20), "<size=12>" + cfgJournalKey.Value + ": journal   Evidence " + ev + "   Trust " + trust + "</size>", hud);
        }

        void DrawDialogue()
        {
            float w = Mathf.Min(1100, Screen.width - 40), h = 230;
            Rect r = new Rect((Screen.width - w) / 2, Screen.height - h - 20, w, h);
            GUI.Box(r, "", box);
            Step line = runner.ShownLine;
            float x = r.x + 20;
            if (line != null && line.A != "narr")
            {
                int id; Texture2D p = null;
                if (line.A == "Ayano") p = Portrait(-1);
                else if (script.Chars.TryGetValue(line.A, out id)) p = Portrait(id);
                if (p != null) { GUI.DrawTexture(new Rect(x, r.y + 20, 150, 190), p, ScaleMode.ScaleToFit); x += 170; }
            }
            float tw = r.xMax - x - 20;
            if (line != null)
            {
                if (line.A != "narr") GUI.Label(new Rect(x, r.y + 14, tw, 30), line.A, name);
                GUI.Label(new Rect(x, r.y + (line.A == "narr" ? 20 : 48), tw, 110), line.A == "narr" ? "<i>" + line.B + "</i>" : line.B, text);
            }
            if (runner.ShownChoices.Count > 0)
            {
                float cy = line != null ? r.y + 120 : r.y + 20;
                float ch = Math.Min(36, (r.yMax - cy - 10) / runner.ShownChoices.Count);
                if (line == null) { GUI.Label(new Rect(x, r.y + 14, tw, 30), "Ayano", name); cy = r.y + 50; ch = Math.Min(30, (r.yMax - cy - 10) / runner.ShownChoices.Count); }
                for (int i = 0; i < runner.ShownChoices.Count; i++)
                    if (GUI.Button(new Rect(x, cy + i * ch, tw, ch - 4), (i + 1) + ".  " + runner.ShownChoices[i].A)) { Choose(i); return; }
            }
            else if (GUI.Button(new Rect(r.xMax - 140, r.yMax - 44, 120, 32), "Next (Enter)")) Advance();
        }

        Rect journalRect = new Rect(100, 80, 720, 560), selectRect = new Rect(60, 40, 980, 640);
        Vector2 jscroll, sscroll, dscroll;
        int jtab; string openDoc = "";

        void DrawJournal(int wid)
        {
            GUI.skin.label.richText = true;
            GUILayout.BeginHorizontal();
            string[] tabs = { "Documents", "Decisions", "Osana", "Endings" };
            for (int i = 0; i < tabs.Length; i++) if (GUILayout.Toggle(jtab == i, tabs[i], "Button")) jtab = i;
            if (GUILayout.Button("Save now", GUILayout.Width(90))) { SaveRun(); Toast("Timeline saved."); }
            if (GUILayout.Button("X", GUILayout.Width(28))) journalOpen = false;
            GUILayout.EndHorizontal();
            jscroll = GUILayout.BeginScrollView(jscroll);
            StoryState st = run.State;
            switch (jtab)
            {
                case 0:
                    GUILayout.Label(st.Docs.Count + " of " + script.Docs.Count + " documents found.");
                    foreach (string d in script.DocOrder)
                    {
                        if (!st.Docs.Contains(d)) { GUILayout.Label("<color=grey>???</color>"); continue; }
                        if (GUILayout.Button((openDoc == d ? "v " : "> ") + script.Docs[d].Title, GUILayout.ExpandWidth(false))) openDoc = openDoc == d ? "" : d;
                        if (openDoc == d) GUILayout.Label(script.Docs[d].Text, small);
                    }
                    break;
                case 1:
                    if (st.Decisions.Count == 0) GUILayout.Label("No decisions yet.");
                    foreach (JObj d in st.Decisions)
                        GUILayout.Label("<b>" + DayName((int)d.Num("Day")) + " " + Clock(d.Num("Hour")) + "</b>   " + d.Str("Choice"), small);
                    break;
                case 2:
                {
                    double v;
                    st.Vars.TryGetValue("suspicion", out v); GUILayout.Label("Suspicion: " + (int)v + " (" + TierName(v) + ")");
                    st.Vars.TryGetValue("trust", out v); GUILayout.Label("Trust: " + v + (v >= 40 ? " - she is starting to like you" : v >= 15 ? " - wary, but listening" : v < 0 ? " - she is afraid of you" : ""));
                    st.Vars.TryGetValue("evidence", out v); GUILayout.Label("Evidence she has: " + v);
                    st.Vars.TryGetValue("lies", out v); GUILayout.Label("Lies she caught or will catch: " + v);
                    GUILayout.Label("Osana is " + (OsanaAlive() ? "alive" : "<color=#ff6666>gone</color>") + ".");
                    GUILayout.Space(8);
                    GUILayout.Label("She grows suspicious when she can see you while you are bloody, armed, carrying something or visibly unhinged (up to 40 a day), when students disappear, and when your reputation is bad. What you say to her changes it too.", small);
                    break;
                }
                default: DrawEndingList(info); break;
            }
            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0, 0, 10000, 22));
        }

        static string Clock(double h) { int hh = (int)h, mm = (int)Math.Round((h - hh) * 60); if (mm == 60) { hh++; mm = 0; } return (hh > 12 ? hh - 12 : hh) + ":" + mm.ToString("00") + (hh >= 12 ? " PM" : " AM"); }

        void DrawEndingList(TimelineInfo t)
        {
            Script s; scripts.TryGetValue(t.Id, out s);
            JObj found = TimelineRecord(t.Id).Obj("Endings");
            GUILayout.Label("Endings found: " + EndingsFound(t.Id) + " / " + t.EndingTitles.Length);
            if (s != null)
                foreach (string cat in new[] { "normal", "secret", "true" })
                {
                    List<Ending> list = s.Endings.Values.Where(e => e.Category == cat).ToList();
                    if (list.Count == 0) continue;
                    GUILayout.Label("<b>" + char.ToUpper(cat[0]) + cat.Substring(1) + " endings</b>");
                    foreach (Ending e in list)
                    {
                        JObj r = found.Obj(e.Id);
                        GUILayout.Label(r != null ? "   " + e.Title + "   <color=#ffcc66>" + r.Str("BestGrade") + "</color>   (reached " + r.Num("Times") + "x, first " + r.Str("First") + ")" : "   <color=grey>???</color>", small);
                    }
                }
            else foreach (string e in t.EndingTitles) GUILayout.Label("   " + e + "  <color=grey>(planned)</color>", small);
        }

        void DrawEnding()
        {
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), dark);
            Ending e = endingShown;
            float w = Mathf.Min(900, Screen.width - 60), x = (Screen.width - w) / 2, y = Screen.height * 0.08f;
            string cat = e.Category == "true" ? "TRUE ENDING" : e.Category == "secret" ? "SECRET ENDING" : "ENDING";
            GUI.Label(new Rect(x, y, w, 30), "<color=#aaaaaa>" + info.Name.ToUpper() + "  -  " + cat + "</color>", new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 18 });
            GUI.Label(new Rect(x, y + 36, w, 60), e.Title, big);
            GUI.Label(new Rect(x, y + 100, w, 40), "Grade  <b><color=#ffcc66>" + endingGrade + "</color></b>", new GUIStyle(text) { alignment = TextAnchor.MiddleCenter, fontSize = 28 });
            GUI.Label(new Rect(x, y + 160, w, 150), e.Summary, text);
            GUI.Label(new Rect(x, y + 310, w, 30), "<b>What happens next</b>", name);
            GUI.Label(new Rect(x, y + 344, w, 110), "<i>" + e.Future + "</i>", text);
            double sus = Suspicion, tr; run.State.Vars.TryGetValue("trust", out tr);
            GUI.Label(new Rect(x, y + 460, w, 60), "Decisions: " + run.State.Decisions.Count + "    Documents: " + run.State.Docs.Count + "/" + script.Docs.Count +
                "    Final suspicion: " + (int)sus + "    Trust: " + tr + "    Endings found: " + EndingsFound(run.Timeline) + "/" + script.Endings.Count, new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 16 });
            if (GUI.Button(new Rect(Screen.width / 2f - 260, y + 530, 250, 44), "Return to the title screen"))
            {
                endingShown = null; Time.timeScale = 1f;
                SceneManager.LoadScene("NewTitleScene");
            }
            if (GUI.Button(new Rect(Screen.width / 2f + 10, y + 530, 250, 44), "Keep playing (story over)"))
            {
                endingShown = null; Time.timeScale = endingScale;
            }
        }

        // ------------------------------------------------------------------ select screen
        int sel;
        string confirmDelete = "";

        void DrawSelect(int wid)
        {
            GUI.skin.label.richText = true;
            GUI.skin.button.richText = true;
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>What if...?</b>  Pick a timeline. Each one keeps its own saves and endings.");
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", GUILayout.Width(28))) selectOpen = false;
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();

            // the list
            sscroll = GUILayout.BeginScrollView(sscroll, GUILayout.Width(300));
            for (int i = 0; i < Timelines.All.Count; i++)
            {
                TimelineInfo t = Timelines.All[i];
                string tag = t.Playable ? "<color=#88ff99>Playable</color>  " + EndingsFound(t.Id) + "/" + t.EndingTitles.Length + " endings" : "<color=#bbbbbb>Planned - not playable yet</color>";
                if (GUILayout.Toggle(sel == i, "<b>" + t.Name + "</b>\n<size=11>" + tag + "</size>", "Button", GUILayout.Height(48))) { if (sel != i) { sel = i; dscroll = Vector2.zero; confirmDelete = ""; } }
            }
            GUILayout.EndScrollView();

            // the details
            TimelineInfo s = Timelines.All[sel];
            dscroll = GUILayout.BeginScrollView(dscroll);
            GUILayout.Label("<size=22><b>" + s.Name + "</b></size>");
            GUILayout.Label("<i>" + s.Question + "</i>   <color=#aaaaaa>" + s.Setting + "</color>");
            GUILayout.Label(s.Description, small);
            GUILayout.Label("<color=#ffd0e0>" + s.Preview + "</color>", small);
            GUILayout.Label("<b>Characters:</b> " + s.Characters, small);
            GUILayout.Label("<b>Different from canon:</b> " + s.Differences, small);
            GUILayout.Label("<b>Difficulty:</b> " + s.Difficulty + "     <b>Length:</b> " + s.Playtime, small);
            GUILayout.Label("<b>Features:</b> " + s.Features, small);
            GUILayout.Space(6);
            DrawEndingList(s);
            GUILayout.Space(8);
            if (!s.Playable)
                GUILayout.Label("<color=#ffcc66>This timeline is planned but not written yet, so it can't be started in this version.</color>");
            else
                DrawPlayable(s);
            GUILayout.EndScrollView();
            GUILayout.EndHorizontal();
            GUI.DragWindow(new Rect(0, 0, 10000, 22));
        }

        void DrawPlayable(TimelineInfo s)
        {
            bool pending = cfgPending.Value == s.Id;
            GUILayout.Label("<b>Play</b>", name);
            if (pending)
            {
                GUILayout.Label("<color=#88ff99>Ready.</color> Start a NEW 202X game (story mode, any save slot). The timeline begins on Monday morning and is saved with that slot. Loading another slot plays that slot normally.", small);
                if (GUILayout.Button("Cancel", GUILayout.Width(120))) cfgPending.Value = "";
            }
            else if (GUILayout.Button("Start on my next new game", GUILayout.Width(260)))
            {
                cfgPending.Value = s.Id;
                Toast("\"" + s.Name + "\" will start when you begin a new 202X game.");
            }
            GUILayout.Space(6);
            GUILayout.Label("<b>Saves</b>", name);
            string tdir = Path.Combine(dir, s.Id);
            string[] files = Directory.Exists(tdir) ? Directory.GetFiles(tdir, "profile_*.json") : new string[0];
            if (files.Length == 0) GUILayout.Label("None yet.", small);
            foreach (string f in files.OrderBy(x => x))
            {
                int prof;
                if (!int.TryParse(Path.GetFileNameWithoutExtension(f).Substring(8), out prof)) continue;
                Run r;
                try { r = LoadRun(s.Id, prof); } catch (Exception) { GUILayout.Label("Save slot " + prof + ": unreadable", small); continue; }
                if (r == null) continue;
                Ending e;
                string status = r.State.Ending.Length > 0 && scripts[s.Id].Endings.TryGetValue(r.State.Ending, out e) ? "finished: <b>" + e.Title + "</b>" : "in progress, " + DayName(r.Day);
                GUILayout.BeginHorizontal();
                GUILayout.Label("Save slot " + prof + ": " + status + "   (" + r.State.Decisions.Count + " decisions, " + (int)(r.Playtime / 60) + " min, " + r.State.Updated + ")", small);
                string key = s.Id + "/" + prof;
                if (confirmDelete == key)
                {
                    if (GUILayout.Button("Really delete", GUILayout.Width(110))) { try { File.Delete(f); } catch (Exception x) { Toast(x.Message); } if (run != null && run.Profile == prof) Unbind(); confirmDelete = ""; }
                    if (GUILayout.Button("Keep", GUILayout.Width(60))) confirmDelete = "";
                }
                else if (GUILayout.Button("Delete", GUILayout.Width(70))) confirmDelete = key;
                GUILayout.EndHorizontal();
            }
            GUILayout.Label("To continue a timeline, load its save slot in the game as usual. Loading an earlier day rewinds the story to that day.", small);
        }
    }
}
