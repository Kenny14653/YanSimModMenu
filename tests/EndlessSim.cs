using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq;
using YanSimModMenu.Endless;
class FakeGame : IGameState
{
    public Dictionary<int, StudentStatus> St = new Dictionary<int, StudentStatus>();
    public int Elim, Spec, Police; public List<int> Resets = new List<int>();
    public int RivalEliminationID { get { return Elim; } } public int SpecificEliminationID { get { return Spec; } } public int PoliceVisits { get { return Police; } }
    public StudentStatus Status(int id) { StudentStatus s; return St.TryGetValue(id, out s) ? s : StudentStatus.None; }
    public void ResetStudent(int id) { St.Remove(id); Resets.Add(id); }
}
static class Sim
{
    static int Main(string[] a)
    {
        string root = a[0], json = a[1], cm = a[2]; int weeks = int.Parse(a[3]);
        var store = new CampaignStore(root); var eng = new Engine(store, json, cm);
        int fixes = 0; eng.Log = s => { if (s.StartsWith("Fixed") || s.Contains("couldn't be fixed")) fixes++; Console.WriteLine("LOG " + s); };
        var st = new EndlessSettings();
        var c = eng.Create("Test campaign", st, 1234);
        var g = new FakeGame(); var r = new Random(5);
        var sw = Stopwatch.StartNew(); long maxMem = 0; int slot = c.Slot; var slotsSeen = new List<int>();
        var pools = Gen.MakePools(store.LoadSchool(c.Id, "baseline"));
        int problems = 0;
        for (int w = 1; w < weeks; w++)
        {
            c = store.LoadCampaign(c.Id);           // like a game restart every week
            c.WeekConfirmed = true;
            int rid = 10 + c.Slot;
            // the rival is dealt with somehow
            int[] outcomes = { 1, 4, 5, 6, 7, 3, 11 };
            g.Elim = outcomes[r.Next(outcomes.Length)]; g.Spec = r.Next(1, 23); g.Police += r.Next(2);
            if (g.Elim == 1) g.St[rid] = StudentStatus.Dead; else if (g.Elim == 5) g.St[rid] = StudentStatus.Expelled; else if (g.Elim == 11) g.St[rid] = StudentStatus.Kidnapped | StudentStatus.Prisoner;
            // and a few other students die or get expelled
            for (int k = 0; k < r.Next(4); k++) g.St[r.Next(2, 90)] = r.Next(2) == 0 ? StudentStatus.Dead : StudentStatus.Expelled;
            int next = Gen.NextSlot(c.Slot);
            var res = eng.Advance(c, g, next);
            slotsSeen.Add(c.Slot);
            // check what the game would read
            var game = School.LoadGame(json);
            var bad = Gen.Validate(game, store.LoadSchool(c.Id, "baseline"), 10 + c.Slot, pools);
            if (bad.Count > 0) { problems++; Console.WriteLine("week " + c.Week + " problems: " + string.Join(",", bad.Take(5))); }
            if (game.Student(10 + c.Slot).Str("Name") != c.CurrentRival.Str("Name")) { problems++; Console.WriteLine("rival name mismatch week " + c.Week); }
            if (!g.Resets.Contains(10 + c.Slot)) { problems++; Console.WriteLine("rival id not reset week " + c.Week); }
            g.Resets.Clear();
            maxMem = Math.Max(maxMem, GC.GetTotalMemory(false));
            if (c.Week % 100 == 0 || c.Week <= 12) Console.WriteLine("week " + c.ShownWeek + " slot " + c.Slot + "  " + c.CurrentRival.Str("Name") + " | " + c.CurrentRival.Str("Personality") + " | " + c.CurrentRival.Str("DifficultyName") + " " + c.CurrentRival.Str("Special") + " | watchers " + c.CurrentRival.Arr("Watchers").Count + " | " + sw.ElapsedMilliseconds + " ms");
        }
        c = store.LoadCampaign(c.Id);
        Console.WriteLine("weeks " + c.ShownWeek + " completed " + c.WeeksCompleted + " stats " + Json.Write(c.Stats).Replace("\n", " "));
        Console.WriteLine("slot sequence start: " + string.Join(",", slotsSeen.Take(22)));
        Console.WriteLine("history files " + store.HistoryWeeks(c.Id).Count + ", backups " + store.BackupWeeks(c.Id).Count + ", campaign.json " + new FileInfo(Path.Combine(store.Dir(c.Id), "campaign.json")).Length + " bytes, population.json " + new FileInfo(Path.Combine(store.Dir(c.Id), "population.json")).Length);
        Console.WriteLine("used names " + c.UsedNames.Count + " unique " + c.UsedNames.Distinct(StringComparer.OrdinalIgnoreCase).Count() + ", returning rivals " + store.HistoryWeeks(c.Id).Select(w => store.ReadHistory(c.Id, w)).Count(h => h.Str("Special") == "Returning"));
        Console.WriteLine("time " + sw.ElapsedMilliseconds + " ms, max managed memory " + maxMem / 1024 / 1024 + " MB, problems " + problems + ", fixes " + fixes);
        var h250 = store.ReadHistory(c.Id, 250); Console.WriteLine("history 250: " + h250.Str("Name") + " " + h250.Str("Outcome") + " " + h250.Str("Method") + " | " + h250.Str("Info"));
        // crash re-entry: write current again; idempotent
        string before = File.ReadAllText(Path.Combine(json, "Custom.json"));
        eng.WriteCurrent(c, g);
        Console.WriteLine("rewrite same week identical: " + (before == File.ReadAllText(Path.Combine(json, "Custom.json"))));
        // export/import/duplicate/restore
        string ex = store.Export(c.Id); var imp = store.Import(ex); var dup = store.Duplicate(c.Id, "Copy");
        Console.WriteLine("export " + new FileInfo(ex).Length / 1024 + " KB, imported history " + store.HistoryWeeks(imp.Id).Count + ", dup week " + dup.ShownWeek);
        int bw = store.BackupWeeks(c.Id).Last(); store.RestoreBackup(c.Id, bw); Console.WriteLine("restored to week " + store.LoadCampaign(c.Id).Week + " (backup " + bw + ")");
        Console.WriteLine("cutscene: " + File.ReadAllText(Path.Combine(cm, "Cutscenes/" + c.Slot + "/Script.txt")));
        Console.WriteLine("diary: " + File.ReadAllText(Path.Combine(cm, "Diaries/Diary" + c.Slot + ".txt")).Replace("\n", " | "));
        return problems;
    }
}
