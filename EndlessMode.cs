// Endless Mode, part 3: the game side. Hooks the week transition, tells the generator what happened,
// resets the game's records for a recycled student ID, and draws the Endless Mode window.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using YanSimModMenu.Endless;

namespace YanSimModMenu
{
    public class EndlessMode : IGameState
    {
        static EndlessMode inst;
        readonly ManualLogSource log;
        readonly CampaignStore store;
        readonly Engine engine;
        readonly ConfigEntry<string> cfgActive;
        readonly ConfigEntry<KeyCode> cfgKey;
        readonly ConfigEntry<bool> cfgHud;
        Campaign active;
        string message = "", warning = "";
        float playtimeSave;

        public static EndlessMode Create(ConfigFile config, Harmony harmony, ManualLogSource log)
        {
            try { inst = new EndlessMode(config, harmony, log); }
            catch (Exception e) { log.LogError("Endless Mode couldn't start: " + e); }
            return inst;
        }

        EndlessMode(ConfigFile config, Harmony harmony, ManualLogSource log)
        {
            this.log = log;
            cfgActive = config.Bind("Endless", "ActiveCampaign", "", "The Endless Mode campaign being played (set from the Endless Mode window).");
            cfgKey = config.Bind("Endless", "WindowKey", KeyCode.F8, "Opens the Endless Mode window.");
            cfgHud = config.Bind("Endless", "ShowWeekOnScreen", true, "Shows the Endless week and rival in the corner during Endless Mode.");
            store = new CampaignStore(Path.Combine(Paths.ConfigPath, "EndlessMode"));
            store.Log = s => log.LogInfo("[Endless] " + s);
            engine = new Engine(store, Path.Combine(Application.streamingAssetsPath, "JSON"), Path.Combine(Application.streamingAssetsPath, "CustomMode"));
            engine.Log = s => log.LogInfo("[Endless] " + s);
            Gen.Log = s => log.LogInfo("[Endless] " + s);
            if (cfgActive.Value.Length > 0)
            {
                try { active = store.LoadCampaign(cfgActive.Value); }
                catch (Exception e) { log.LogWarning("[Endless] Active campaign couldn't be loaded: " + e.Message); cfgActive.Value = ""; }
            }
            harmony.Patch(AccessTools.Method(typeof(EightiesCutsceneScript), "Start"), prefix: new HarmonyMethod(typeof(EndlessMode).GetMethod("CutscenePrefix")));
            SceneManager.sceneLoaded += OnSceneLoaded;
            log.LogInfo("Endless Mode ready" + (active != null ? ": campaign \"" + active.Name + "\", week " + active.ShownWeek : "") + ". Press " + cfgKey.Value + " for its window.");
        }

        // Endless Mode only acts in 1980s Custom Mode, on the profile its campaign was started on.
        bool Running
        {
            get
            {
                if (active == null) return false;
                try { return GameGlobals.CustomMode && (active.Profile < 0 || active.Profile == GameGlobals.Profile); }
                catch (Exception) { return false; }
            }
        }

        // ==================================================================
        //  The week transition. After Friday, the game shows the next rival's intro cutscene
        //  (EightiesCutsceneID = next week) and then saves that week. After week 10 that would be
        //  the ending (11); Endless Mode sends it to slot 2 instead and makes the next rival.
        // ==================================================================
        public static void CutscenePrefix()
        {
            if (inst == null) return;
            try { inst.OnCutscene(); }
            catch (Exception e) { inst.log.LogError("[Endless] Week transition failed: " + e); inst.warning = "The week transition failed (see LogOutput.log). The campaign wasn't advanced."; }
        }

        void OnCutscene()
        {
            if (!Running) return;
            int id = GameGlobals.EightiesCutsceneID;
            if (id == 1)
            {
                // A new 1980s Custom Mode game is starting: this is the campaign's game, if it hasn't got one yet.
                if (active.Week == 1 && active.Profile < 0)
                {
                    active.Profile = GameGlobals.Profile;
                    store.SaveCampaign(active);
                    log.LogInfo("[Endless] Campaign \"" + active.Name + "\" is played on profile " + active.Profile + ".");
                }
                return;
            }
            if (id < 2 || id > 11) return;
            if (active.Profile < 0)
            {
                warning = "The Endless campaign isn't attached to a game yet: start a NEW 1980s Custom Mode game for it. This game was left alone.";
                return;
            }
            if (id == 11)
            {
                GameGlobals.EightiesCutsceneID = 2;
                id = 2;
                log.LogInfo("[Endless] Week 10 is over: going on to slot 2 instead of the ending.");
            }
            if (id == Gen.NextSlot(active.Slot))
            {
                Gen.WeekResult wr = engine.Advance(active, this, id);
                string done = wr.Finished != null ? wr.Finished.Str("Name") + ": " + wr.Finished.Str("Outcome") + (wr.Finished.Str("Method").Length > 0 ? " (" + wr.Finished.Str("Method") + ")" : "") : "";
                message = "Week " + active.ShownWeek + ": " + active.CurrentRival.Str("Name") + " (" + active.CurrentRival.Str("Personality") + ", " + active.CurrentRival.Str("DifficultyName") + ")" + (done.Length > 0 ? ". Last week: " + done : "");
                log.LogInfo("[Endless] " + message + (active.LastNote.Length > 0 ? " | " + active.LastNote : ""));
                warning = "";
            }
            else if (id == active.Slot)
            {
                // The game came back to the same transition (a crash, or quitting during the cutscene): write the same week again.
                engine.WriteCurrent(active, this);
                log.LogInfo("[Endless] Same week again (week " + active.ShownWeek + "); its files were written again.");
            }
            else
            {
                warning = "The game is going to week " + id + ", but the campaign expected " + Gen.NextSlot(active.Slot) + ". It wasn't advanced. Did you load a different save? See the Campaign tab.";
                log.LogWarning("[Endless] " + warning);
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Running) return;
            try
            {
                if (scene.name != "SchoolScene") return;
                int week = DateGlobals.Week;
                if (active.Profile < 0)
                {
                    // Not attached yet: only a brand-new game (week 1) can become the campaign's game.
                    if (week == 1 && active.Week == 1 && active.Slot == 1) { active.Profile = GameGlobals.Profile; store.SaveCampaign(active); }
                    else { warning = "This Custom Mode game was started before the Endless campaign. Start a NEW game to play the campaign."; return; }
                }
                if (week == active.Slot)
                {
                    if (!active.WeekConfirmed) { active.WeekConfirmed = true; store.SaveCampaign(active); }
                    warning = "";
                }
                else if (active.Week > 1 && week == PrevSlot(active.Slot))
                    warning = "This save is from the week before (week " + (active.ShownWeek - 1) + "), but the campaign is on week " + active.ShownWeek + ". Roll the campaign back on the Campaign tab, or load your newer save.";
                else
                    warning = "This game is in week " + week + " of the school year, but the campaign expects slot " + active.Slot + ". Endless Mode won't change anything until they match.";
            }
            catch (Exception e) { log.LogWarning("[Endless] " + e.Message); }
        }

        static int PrevSlot(int slot) { return slot <= 2 ? 10 : slot - 1; }

        // ==================================================================
        //  IGameState: what the game recorded
        // ==================================================================
        public int RivalEliminationID { get { return GameGlobals.RivalEliminationID; } }
        public int SpecificEliminationID { get { return GameGlobals.SpecificEliminationID; } }
        public int PoliceVisits { get { return PlayerGlobals.PoliceVisits; } }

        static int[] PrisonerIds()
        {
            return new[] { StudentGlobals.Prisoner1, StudentGlobals.Prisoner2, StudentGlobals.Prisoner3, StudentGlobals.Prisoner4, StudentGlobals.Prisoner5,
                           StudentGlobals.Prisoner6, StudentGlobals.Prisoner7, StudentGlobals.Prisoner8, StudentGlobals.Prisoner9, StudentGlobals.Prisoner10 };
        }

        public StudentStatus Status(int id)
        {
            StudentStatus s = StudentStatus.None;
            if (StudentGlobals.GetStudentDead(id)) s |= StudentStatus.Dead;
            if (StudentGlobals.GetStudentDying(id)) s |= StudentStatus.Dying;
            if (StudentGlobals.GetStudentKidnapped(id)) s |= StudentStatus.Kidnapped;
            if (StudentGlobals.GetStudentExpelled(id)) s |= StudentStatus.Expelled;
            if (StudentGlobals.GetStudentArrested(id)) s |= StudentStatus.Arrested;
            if (StudentGlobals.GetStudentMissing(id)) s |= StudentStatus.Missing;
            if (PrisonerIds().Contains(id)) s |= StudentStatus.Prisoner;
            return s;
        }

        // A recycled student ID starts clean: alive, not expelled, not in the basement, no reputation,
        // no learned likes, not a friend, no task done, not on the memorial.
        public void ResetStudent(int id)
        {
            StudentGlobals.SetStudentDead(id, false); StudentGlobals.SetStudentDying(id, false);
            StudentGlobals.SetStudentKidnapped(id, false); StudentGlobals.SetStudentExpelled(id, false);
            StudentGlobals.SetStudentArrested(id, false); StudentGlobals.SetStudentMissing(id, false);
            StudentGlobals.SetStudentRansomed(id, false); StudentGlobals.SetStudentBroken(id, false);
            StudentGlobals.SetStudentExposed(id, false); StudentGlobals.SetStudentReplaced(id, false);
            StudentGlobals.SetStudentPhoneStolen(id, false); StudentGlobals.SetStudentPhotographed(id, false);
            StudentGlobals.SetStudentGrudge(id, false);
            StudentGlobals.SetStudentReputation(id, 0); StudentGlobals.SetStudentFriendship(id, 0);
            StudentGlobals.SetStudentSanity(id, 100); StudentGlobals.SetStudentHealth(id, 100);
            PlayerGlobals.SetStudentFriend(id, false); PlayerGlobals.SetStudentPantyShot(id, false); PlayerGlobals.SetStudentSentHome(id, false);
            for (int t = 1; t <= 25; t++) { ConversationGlobals.SetTopicLearnedByStudent(t, id, false); ConversationGlobals.SetTopicDiscussedWithStudent(t, id, false); }
            TaskGlobals.SetTaskStatus(id, 0);
            if (StudentGlobals.StudentSlave == id) StudentGlobals.StudentSlave = 0;
            if (StudentGlobals.FragileSlave == id) StudentGlobals.FragileSlave = 0;
            if (StudentGlobals.FragileTarget == id) StudentGlobals.FragileTarget = 0;

            // Out of the basement.
            int[] pr = PrisonerIds();
            if (pr.Contains(id))
            {
                List<int> keep = pr.Where(x => x != 0 && x != id).ToList();
                while (keep.Count < 10) keep.Add(0);
                StudentGlobals.Prisoner1 = keep[0]; StudentGlobals.Prisoner2 = keep[1]; StudentGlobals.Prisoner3 = keep[2]; StudentGlobals.Prisoner4 = keep[3]; StudentGlobals.Prisoner5 = keep[4];
                StudentGlobals.Prisoner6 = keep[5]; StudentGlobals.Prisoner7 = keep[6]; StudentGlobals.Prisoner8 = keep[7]; StudentGlobals.Prisoner9 = keep[8]; StudentGlobals.Prisoner10 = keep[9];
                StudentGlobals.Prisoners = Math.Max(0, StudentGlobals.Prisoners - 1);
                if (StudentGlobals.PrisonerChosen == id) StudentGlobals.PrisonerChosen = 0;
                log.LogInfo("[Endless] Student " + id + " was a prisoner and has been released (the ID is being reused).");
            }
            // Off the memorial.
            int[] mem = { StudentGlobals.MemorialStudent1, StudentGlobals.MemorialStudent2, StudentGlobals.MemorialStudent3, StudentGlobals.MemorialStudent4, StudentGlobals.MemorialStudent5,
                          StudentGlobals.MemorialStudent6, StudentGlobals.MemorialStudent7, StudentGlobals.MemorialStudent8, StudentGlobals.MemorialStudent9 };
            if (mem.Contains(id))
            {
                List<int> keep = mem.Where(x => x != 0 && x != id).ToList();
                while (keep.Count < 9) keep.Add(0);
                StudentGlobals.MemorialStudent1 = keep[0]; StudentGlobals.MemorialStudent2 = keep[1]; StudentGlobals.MemorialStudent3 = keep[2]; StudentGlobals.MemorialStudent4 = keep[3];
                StudentGlobals.MemorialStudent5 = keep[4]; StudentGlobals.MemorialStudent6 = keep[5]; StudentGlobals.MemorialStudent7 = keep[6]; StudentGlobals.MemorialStudent8 = keep[7];
                StudentGlobals.MemorialStudent9 = keep[8];
                StudentGlobals.MemorialStudents = keep.Count(x => x != 0);
            }
        }

        // ==================================================================
        //  Update: window key, playtime
        // ==================================================================
        bool open;
        Rect win = new Rect(80, 60, 760, 560);
        int tab;
        Vector2 scroll;
        static readonly string[] Tabs = { "Campaign", "New", "Rival", "History", "Students", "Stats", "Help" };

        public bool WindowOpen { get { return open; } }

        public void Update()
        {
            if (Input.GetKeyDown(cfgKey.Value)) Toggle();
            if (Running && Time.timeScale > 0f)
            {
                string sc = SceneManager.GetActiveScene().name;
                if (sc != "NewTitleScene" && sc != "TitleScene")
                {
                    playtime += Time.unscaledDeltaTime;
                    if (Time.unscaledTime > playtimeSave)
                    {
                        playtimeSave = Time.unscaledTime + 60f;
                        if (playtime >= 1f) { active.AddStat("PlaytimeSeconds", (int)playtime); playtime -= (int)playtime; try { store.SaveCampaign(active); } catch (Exception) { } }
                    }
                }
            }
        }
        float playtime;

        void Toggle()
        {
            open = !open;
            if (open) { Cursor.visible = true; Cursor.lockState = CursorLockMode.None; RefreshList(); }
        }

        // ==================================================================
        //  Window
        // ==================================================================
        List<Campaign> campaigns = new List<Campaign>();
        void RefreshList() { try { campaigns = store.List(); } catch (Exception e) { message = e.Message; } }

        public void OnGUI()
        {
            string sc = SceneManager.GetActiveScene().name;
            if (!open && (sc == "NewTitleScene" || sc == "TitleScene" || sc == "CustomModeScene"))
                if (GUI.Button(new Rect(ModMenuPlugin.GuiW - 190, 10, 180, 34), "ENDLESS MODE (" + cfgKey.Value + ")")) Toggle();
            if (!open && Running && cfgHud.Value && active.CurrentRival != null && sc == "SchoolScene")
            {
                string t = "ENDLESS  Week " + active.ShownWeek + "  |  " + active.CurrentRival.Str("Name") + "  |  " + active.CurrentRival.Str("DifficultyName") +
                           (active.CurrentRival.Str("Special").Length > 0 ? "  |  " + active.CurrentRival.Str("Special") : "");
                GUIStyle hud = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 14 };
                GUI.Label(new Rect(10, ModMenuPlugin.GuiH - 28, 900, 24), t, hud);
                if (warning.Length > 0) GUI.Label(new Rect(10, ModMenuPlugin.GuiH - 52, 1400, 24), "<color=yellow>" + warning + "</color>", hud);
            }
            if (!open) return;
            bool rich = GUI.skin.label.richText;
            GUI.skin.label.richText = true;
            GUI.skin.button.richText = true;
            win = GUI.Window(0x3E1D, win, DrawWindow, "ENDLESS MODE");
            GUI.skin.label.richText = rich;
        }

        Campaign selected;
        string newName = "Endless Campaign", presetName = "", confirm = "";
        EndlessSettings newSettings = new EndlessSettings();
        int historyPage, studentPage;
        JObj historyDetail;

        void DrawWindow(int wid)
        {
            GUILayout.BeginHorizontal();
            for (int i = 0; i < Tabs.Length; i++) if (GUILayout.Toggle(tab == i, Tabs[i], "Button")) { if (tab != i) { tab = i; scroll = Vector2.zero; confirm = ""; } }
            if (GUILayout.Button("X", GUILayout.Width(28))) open = false;
            GUILayout.EndHorizontal();
            if (warning.Length > 0) GUILayout.Label("<color=yellow>" + warning + "</color>");
            if (message.Length > 0) GUILayout.Label(message);
            scroll = GUILayout.BeginScrollView(scroll);
            try
            {
                switch (tab)
                {
                    case 0: DrawCampaigns(); break;
                    case 1: DrawNew(); break;
                    case 2: DrawRival(active != null ? active.CurrentRival : null, true); break;
                    case 3: DrawHistory(); break;
                    case 4: DrawStudents(); break;
                    case 5: DrawStats(); break;
                    default: DrawHelp(); break;
                }
            }
            catch (Exception e) { GUILayout.Label("Error: " + e.Message); }
            GUILayout.EndScrollView();
            GUI.DragWindow(new Rect(0, 0, 10000, 22));
        }

        void DrawCampaigns()
        {
            if (active != null)
            {
                GUILayout.Label("<b>Playing: " + active.Name + "</b>   Week " + active.ShownWeek + "   Rival: " + (active.CurrentRival != null ? active.CurrentRival.Str("Name") + " (" + active.CurrentRival.Str("DifficultyName") + ")" : "-") +
                                "   Resolved: " + active.Stat("RivalsResolved") + "   Progress: Endless");
                GUILayout.Label(Running ? "Endless Mode is on for this game." :
                    active.Profile < 0 ? "Next: in the game open 1980s Mode > Custom Mode, press Load, then start a NEW game on an empty profile. The campaign attaches to that profile." :
                    "This campaign belongs to profile " + active.Profile + ". Load that profile's 1980s Custom Mode game to play it.");
                if (active.Week > 1)
                {
                    List<int> b = store.BackupWeeks(active.Id);
                    if (b.Count > 0 && GUILayout.Button("Roll back to the start of week " + (b.Last() + active.Settings.StartWeek - 1) + " (use after loading an older save)", GUILayout.Width(520)))
                        Confirm("rollback", () =>
                        {
                            store.RestoreBackup(active.Id, b.Last());
                            active = store.LoadCampaign(active.Id);
                            engine.WriteCurrent(active, this);
                            message = "Campaign rolled back to week " + active.ShownWeek + ". If you're in the school, go back to the title screen and load your save again.";
                            warning = "";
                        });
                }
                if (GUILayout.Button("Stop playing this campaign (keeps it saved)", GUILayout.Width(320))) { active = null; cfgActive.Value = ""; message = "No campaign is active; the game plays normally."; }
                GUILayout.Space(8);
            }
            GUILayout.Label("<b>Campaigns</b>  (each has its own students, rivals, history and statistics)");
            foreach (Campaign c in campaigns)
            {
                GUILayout.BeginHorizontal();
                bool sel = GUILayout.Toggle(selected != null && selected.Id == c.Id, "", GUILayout.Width(20));
                if (sel && (selected == null || selected.Id != c.Id)) { selected = c; confirm = ""; }
                GUILayout.Label(c.Name + (active != null && active.Id == c.Id ? "  (playing)" : ""), GUILayout.Width(260));
                GUILayout.Label("Week " + c.ShownWeek + ", " + c.WeeksCompleted + " done, " + Campaign.Rank(c.WeeksCompleted), GUILayout.Width(260));
                GUILayout.Label(c.Profile >= 0 ? "profile " + c.Profile : "no profile yet");
                GUILayout.EndHorizontal();
            }
            if (campaigns.Count == 0) GUILayout.Label("No campaigns yet: make one on the New tab.");
            if (selected != null)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Play / continue")) Activate(selected);
                if (GUILayout.Button("Duplicate")) { Campaign d = store.Duplicate(selected.Id, selected.Name + " (copy)"); RefreshList(); message = "Copied as \"" + d.Name + "\" (it will attach to a new profile)."; }
                if (GUILayout.Button("Export")) { string f = store.Export(selected.Id); message = "Exported to " + f; }
                if (GUILayout.Button("Delete")) Confirm("delete" + selected.Id, () =>
                {
                    if (active != null && active.Id == selected.Id) { engine.RestoreOriginalFiles(active.Id); active = null; cfgActive.Value = ""; }
                    store.Delete(selected.Id); selected = null; RefreshList(); message = "Campaign deleted.";
                });
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(6);
            GUILayout.Label("Import: put a .yendless file in " + store.ExportsDir);
            if (Directory.Exists(store.ExportsDir))
                foreach (string f in Directory.GetFiles(store.ExportsDir, "*.yendless"))
                    if (GUILayout.Button("Import " + Path.GetFileName(f), GUILayout.Width(500))) { Campaign c = store.Import(f); RefreshList(); message = "Imported as \"" + c.Name + "\"."; }
            if (confirm.Length > 0) GUILayout.Label("<color=yellow>Press the same button again to confirm.</color>");
        }

        void Confirm(string key, Action a)
        {
            if (confirm == key) { confirm = ""; a(); return; }
            confirm = key;
        }

        void Activate(Campaign c)
        {
            active = store.LoadCampaign(c.Id);
            cfgActive.Value = active.Id;
            engine.WriteCurrent(active, Running ? (IGameState)this : null);
            message = "Playing \"" + active.Name + "\", week " + active.ShownWeek + ". Its students and rival are now in the game's Custom Mode files.";
            warning = "";
        }

        void DrawNew()
        {
            GUILayout.Label("A new campaign starts from the school in your current Custom Mode files (Custom.json): genders, clubs, classes and schedules come from there.");
            GUILayout.BeginHorizontal(); GUILayout.Label("Name", GUILayout.Width(120)); newName = GUILayout.TextField(newName, 40, GUILayout.Width(260)); GUILayout.EndHorizontal();
            SettingsEditor(newSettings);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Preset", GUILayout.Width(120));
            presetName = GUILayout.TextField(presetName, 30, GUILayout.Width(160));
            if (GUILayout.Button("Save preset", GUILayout.Width(100)) && presetName.Trim().Length > 0) { store.SavePreset(presetName.Trim(), newSettings); message = "Preset saved."; }
            GUILayout.EndHorizontal();
            foreach (string p in store.Presets())
                if (GUILayout.Button("Load preset: " + p, GUILayout.Width(300))) { newSettings = store.LoadPreset(p); presetName = p; }
            GUILayout.Space(8);
            if (GUILayout.Button("<b>Start new Endless campaign</b>", GUILayout.Height(34)))
            {
                Campaign c = engine.Create(newName.Trim().Length > 0 ? newName.Trim() : "Endless Campaign", newSettings, UnityEngine.Random.Range(1, int.MaxValue));
                RefreshList();
                Activate(c);
                tab = 0;
                message = "Campaign made. Now in the game: 1980s Mode > Custom Mode > Load, then start a NEW game on an empty profile.";
            }
        }

        void SettingsEditor(EndlessSettings s)
        {
            GUILayout.Label("<b>Campaign</b>");
            s.StartWeek = IntRow("Starting week number", s.StartWeek, 1, 1000, 1);
            s.StartDifficulty = Choice("Starting difficulty", s.StartDifficulty, Gen.DifficultyNames);
            s.Scaling = Choice("Difficulty scaling", s.Scaling, new[] { "Slow", "Normal", "Fast" });
            s.SpecialFrequency = Choice("Special rivals", s.SpecialFrequency, new[] { "Never", "Rare", "Uncommon", "Common" });
            s.TransfersPerWeek = IntRow("Transfer students per week (max)", s.TransfersPerWeek, 0, 10, 1);
            GUILayout.Label("<b>Gameplay</b>");
            s.RivalProtection = GUILayout.Toggle(s.RivalProtection, " Rival protection (students who watch her)");
            s.SpecialRivals = GUILayout.Toggle(s.SpecialRivals, " Special rivals (Legendary, Mystery, Celebrity, Detective, Bodyguard, Secret)");
            s.ReturningRivals = GUILayout.Toggle(s.ReturningRivals, " Returning rivals (earlier rivals you didn't kill come back)");
            s.DynamicRelationships = GUILayout.Toggle(s.DynamicRelationships, " Relationships change every week");
            s.PopulationChanges = GUILayout.Toggle(s.PopulationChanges, " Transfer students replace students who are gone");
            s.CanonMethod = GUILayout.Toggle(s.CanonMethod, " Pick each week's elimination method (calendar / canon-eliminations rule)");
            s.WriteCutscene = GUILayout.Toggle(s.WriteCutscene, " Write each week's intro narration and the rival's diary");
            GUILayout.Label("<b>Randomize</b>");
            s.NewSchoolAtStart = GUILayout.Toggle(s.NewSchoolAtStart, " New identities for the whole school when the campaign starts");
            s.RandomNames = GUILayout.Toggle(s.RandomNames, " Names"); s.RandomLooks = GUILayout.Toggle(s.RandomLooks, " Looks");
            s.NaturalHairOnly = GUILayout.Toggle(s.NaturalHairOnly, " Natural hair colors only");
            s.RandomPersonas = GUILayout.Toggle(s.RandomPersonas, " Personas"); s.RandomCrushes = GUILayout.Toggle(s.RandomCrushes, " Crushes");
            s.RandomRelationships = GUILayout.Toggle(s.RandomRelationships, " Friendships"); s.RandomArchetypes = GUILayout.Toggle(s.RandomArchetypes, " Rival personalities");
            s.RandomDifficulty = GUILayout.Toggle(s.RandomDifficulty, " Random difficulty each week (off: always the starting difficulty)");
            GUILayout.Label("Clubs are never randomized: each rival's routine and events belong to her slot, and changing clubs breaks routines.");
        }

        int IntRow(string label, int v, int min, int max, int step)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(240));
            if (GUILayout.Button("-", GUILayout.Width(26))) v = Math.Max(min, v - step);
            GUILayout.Label(v.ToString(), GUILayout.Width(50));
            if (GUILayout.Button("+", GUILayout.Width(26))) v = Math.Min(max, v + step);
            GUILayout.EndHorizontal();
            return v;
        }

        int Choice(string label, int v, string[] names)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(240));
            for (int i = 0; i < names.Length; i++) if (GUILayout.Toggle(v == i, names[i], "Button")) v = i;
            GUILayout.EndHorizontal();
            return v;
        }

        void DrawRival(JObj r, bool current)
        {
            if (r == null) { GUILayout.Label("No rival yet."); return; }
            GUILayout.Label("<b>" + r.Str("Name") + "</b>   week " + r.Int("ShownWeek") + "  (school week " + r.Int("Slot") + ", student " + r.Int("StudentID") + ")");
            Row("Personality", r.Str("Personality") + (r.Str("Special").Length > 0 ? "   <b>" + r.Str("Special") + " rival</b>" : "") +
                (r.Has("ReturningFromShownWeek") ? " (first seen in week " + r.Int("ReturningFromShownWeek") + ")" : ""));
            Row("Difficulty", r.Str("DifficultyName") + " (" + r.Str("DifficultyStyle") + ")");
            Row("Persona / strength", r.Str("Persona") + ", strength " + Json.Str(r["Strength"]));
            Row("Look", r.Str("LookText"));
            Row("Likes", string.Join(", ", (r.Arr("Likes") ?? new List<object>()).Select(Json.Str).ToArray()));
            Row("Dislikes", string.Join(", ", (r.Arr("Dislikes") ?? new List<object>()).Select(Json.Str).ToArray()));
            Row("Friends", string.Join(", ", (r.Arr("Friends") ?? new List<object>()).Select(Json.Str).ToArray()));
            Row("Watchers", string.Join(", ", (r.Arr("Watchers") ?? new List<object>()).Select(Json.Str).ToArray()));
            Row("Suitor", r.Str("Suitor") + (r.Str("SuitorNote").Length > 0 ? " - " + r.Str("SuitorNote") : ""));
            Row("This week's method", r.Str("CanonMethod"));
            Row("Student Info", r.Str("Info"));
            if (!current) Row("Outcome", r.Str("Outcome") + (r.Str("Method").Length > 0 ? " (" + r.Str("Method") + ")" : ""));
        }

        void Row(string label, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            GUILayout.BeginHorizontal();
            GUILayout.Label("<b>" + label + "</b>", GUILayout.Width(150));
            GUILayout.Label(text, GUILayout.MaxWidth(560));
            GUILayout.EndHorizontal();
        }

        void DrawHistory()
        {
            if (active == null) { GUILayout.Label("Pick a campaign first (Campaign tab)."); return; }
            if (historyDetail != null)
            {
                if (GUILayout.Button("Back to the list", GUILayout.Width(160))) historyDetail = null;
                else DrawRival(historyDetail, false);
                return;
            }
            List<int> weeks = store.HistoryWeeks(active.Id);
            weeks.Reverse();
            const int per = 15;
            int pages = Math.Max(1, (weeks.Count + per - 1) / per);
            historyPage = Math.Max(0, Math.Min(historyPage, pages - 1));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(30))) historyPage--;
            GUILayout.Label("Page " + (historyPage + 1) + " of " + pages + "  (" + weeks.Count + " rivals)", GUILayout.Width(220));
            if (GUILayout.Button(">", GUILayout.Width(30))) historyPage++;
            GUILayout.EndHorizontal();
            // Only this page's files are read.
            foreach (int w in weeks.Skip(historyPage * per).Take(per))
            {
                JObj h = store.ReadHistory(active.Id, w);
                if (h == null) continue;
                if (GUILayout.Button("Week " + h.Int("ShownWeek") + "   " + h.Str("Name") + "   " + h.Str("Personality") + "   " + h.Str("DifficultyName") +
                                     (h.Str("Special").Length > 0 ? "   [" + h.Str("Special") + "]" : "") + "   -> " + h.Str("Outcome"), GUI.skin.label)) historyDetail = h;
            }
        }

        void DrawStudents()
        {
            if (active == null) { GUILayout.Label("Pick a campaign first (Campaign tab)."); return; }
            School pop = popCache != null && popCacheWeek == active.Week && popCacheId == active.Id ? popCache : (popCache = store.LoadSchool(active.Id, "population"));
            popCacheWeek = active.Week; popCacheId = active.Id;
            const int per = 20;
            int pages = Math.Max(1, (pop.Count + per - 1) / per);
            studentPage = Math.Max(0, Math.Min(studentPage, pages - 1));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("<", GUILayout.Width(30))) studentPage--;
            GUILayout.Label("Page " + (studentPage + 1) + " of " + pages, GUILayout.Width(120));
            if (GUILayout.Button(">", GUILayout.Width(30))) studentPage++;
            GUILayout.EndHorizontal();
            List<object> rel = pop.Misc != null ? pop.Misc.Arr("EndlessRelations") ?? new List<object>() : new List<object>();
            for (int id = studentPage * per; id < Math.Min(pop.Count, (studentPage + 1) * per); id++)
            {
                JObj s = pop.Student(id);
                if (s == null || id == 0) continue;
                string st = Running ? Status(id).ToString() : "";
                int f = Gen.FriendOf(rel, id), cr = s.Int("Crush");
                GUILayout.Label(id + "  <b>" + s.Str("Name") + "</b>" + (Gen.IsRivalId(id) ? "  (rival slot " + (id - 10) + ")" : "") +
                    (st.Length > 0 && st != "None" ? "  <color=red>" + st + "</color>" : "") +
                    (cr > 0 && pop.Student(cr) != null ? "  | crush: " + pop.Student(cr).Str("Name") : "") +
                    (f > 0 && pop.Student(f) != null ? "  | friend: " + pop.Student(f).Str("Name") : ""));
            }
        }
        School popCache; int popCacheWeek; string popCacheId;

        void DrawStats()
        {
            JObj g = store.Global();
            if (active != null)
            {
                Campaign c = active;
                int secs = c.Stat("PlaytimeSeconds");
                Row("Campaign", c.Name);
                Row("Current week", c.ShownWeek.ToString());
                Row("Weeks completed", c.WeeksCompleted.ToString());
                Row("Rivals encountered", c.Stat("RivalsEncountered").ToString());
                Row("Rivals resolved", c.Stat("RivalsResolved").ToString());
                Row("Students generated", c.Stat("StudentsGenerated").ToString());
                Row("Matchmade", c.Stat("Matchmade").ToString());
                Row("Befriended", c.Stat("Befriended").ToString());
                Row("Rejected", c.Stat("Rejected").ToString());
                Row("Expelled", c.Stat("Expelled").ToString());
                Row("Eliminated", c.Stat("Eliminated").ToString());
                Row("Police investigations", c.Stat("Investigations").ToString());
                Row("Special rivals met", c.Stat("SpecialRivals").ToString());
                Row("Current difficulty", c.CurrentRival != null ? c.CurrentRival.Str("DifficultyName") : "-");
                Row("Playtime", (secs / 3600) + "h " + (secs / 60 % 60) + "m");
                Row("Rank", Campaign.Rank(c.WeeksCompleted));
            }
            GUILayout.Space(6);
            Row("Longest campaign", g.Int("LongestCampaign") + " weeks" + (g.Str("LongestCampaignName").Length > 0 ? " (" + g.Str("LongestCampaignName") + ")" : ""));
            Row("All Endless weeks", g.Int("TotalWeeks").ToString());
        }

        void DrawHelp()
        {
            GUILayout.Label(
                "<b>How Endless Mode works</b>\n" +
                "It runs on top of 1980s Custom Mode. The game has ten rival weeks; after week 10 it would end, but Endless Mode sends it back to school week 2 and keeps counting (week 11, 12, ... 500 ...). " +
                "Every week the rival's student number gets a brand-new girl: name, look, personality, likes, friends, difficulty and Student Info. Her routine and the week's events are that school week's own, so they always work.\n\n" +
                "<b>Start</b>: New tab > Start new Endless campaign. Then in the game: 1980s Mode > Custom Mode > Load, and start a NEW game on an empty profile.\n" +
                "<b>Continue</b>: Campaign tab > Play / continue, then load that profile's game.\n" +
                "<b>Saves</b>: the campaign is saved every week in BepInEx/config/EndlessMode; the last 12 weeks are backed up. If you load an older game save, use Roll back.\n" +
                "<b>Not supported</b>: a native main-menu button (use this window), new event cutscenes (each week uses its school week's events), and portraits of new rivals (the Student Info picture updates only when Custom Mode retakes portraits).");
        }
    }
}
