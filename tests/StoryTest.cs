// Plays every playable Alternate Timeline outside the game: script check, random playthroughs, fixed routes.
using System; using System.Collections.Generic; using System.Linq; using YanSimModMenu.Story; using YanSimModMenu.Endless;

class FakeGame : IStoryHost
{
    public Dictionary<string, double> W = new Dictionary<string, double>();
    public double World(string n, out bool known) { double v; known = W.TryGetValue(n, out v); return v; }
    public void Do(string a, string b) { }
    public void Toast(string t) { }
}

static class StoryTest
{
    static int Main()
    {
        int problems = 0;
        foreach (TimelineInfo t in Timelines.All.Where(x => x.Playable))
        {
            Script s = Script.Parse(t.Script);
            foreach (string b in s.Check(Runner.EngineNames)) { Console.WriteLine("CHECK " + t.Id + ": " + b); problems++; }
            Console.WriteLine(t.Name + ": " + s.Events.Count + " events, " + s.Docs.Count + " documents, " + s.Endings.Count + " endings");

            var endings = new Dictionary<string, int>(); var rnd = new Random(1); var seen = new HashSet<string>();
            for (int run = 0; run < 1500; run++)
            {
                bool kill = rnd.Next(12) == 0, witness = rnd.Next(15) == 0; int murders = rnd.Next(3) == 0 ? rnd.Next(1, 4) : 0;
                string end = Play(s, (day, hour, g) =>
                {
                    g.W["near"] = rnd.Next(3) == 0 ? 3 : 20; g.W["sees"] = rnd.Next(2); g.W["alive"] = kill && day >= 3 ? 0 : 1;
                    g.W["murders"] = day >= 2 ? murders : 0; g.W["reputation"] = rnd.Next(-40, 20); g.W["insane"] = rnd.Next(20) == 0 ? 1 : 0;
                    g.W["rival_witnessed"] = witness && day == 4 ? 1 : 0;
                }, (st) => { if (rnd.Next(30) == 0) st.Vars["suspicion"] = Math.Min(100, st.Vars["suspicion"] + rnd.Next(5, 15)); if (st.Flags.Contains("blackmail") && rnd.Next(80) == 0) st.Flags.Add("broke_deal"); },
                   (ev, choices) => { var c = choices[rnd.Next(choices.Count)]; seen.Add(ev + ":" + c.B); return c; });
                endings[end] = endings.ContainsKey(end) ? endings[end] + 1 : 1;
            }
            foreach (var kv in endings.OrderByDescending(x => x.Value)) Console.WriteLine("  random  " + kv.Key.PadRight(14) + kv.Value);

            // fixed routes: later names in the list win when several are offered
            foreach (string plan in new[] { "honest,thanks,yes,truth,blessing,nodeal,open,confession", "honest,thanks,yes,truth,blessing,nodeal,open,friendship_end", "honest,thanks,yes,friends,blessing,open", "lie,double,threaten,agree" })
            {
                string[] pref = plan.Split(',');
                string end = Play(s, (d, h, g) => { g.W["near"] = 3; g.W["sees"] = 1; g.W["alive"] = 1; }, st => { },
                    (ev, choices) => { var c = choices.Where(x => pref.Contains(x.B)).OrderByDescending(x => Array.IndexOf(pref, x.B)).FirstOrDefault() ?? choices[0]; seen.Add(ev + ":" + c.B); return c; });
                endings[end] = endings.ContainsKey(end) ? endings[end] + 1 : 1;
                Console.WriteLine("  route   " + end.PadRight(14) + plan);
            }
            foreach (string e in s.Endings.Keys) if (!endings.ContainsKey(e)) { Console.WriteLine("  NEVER REACHED: ending " + e); problems++; }
            var all = s.Events.SelectMany(e => e.Steps.Where(x => x.Op == Op.Choice).Select(x => e.Id + ":" + x.B)).Distinct().ToList();
            foreach (string c in all) if (!seen.Contains(c)) { Console.WriteLine("  never chosen: " + c); }
        }
        Console.WriteLine(problems == 0 ? "OK" : problems + " problem(s)");
        return problems;
    }

    static string Play(Script s, Action<int, double, FakeGame> world, Action<StoryState> game, Func<string, List<Step>, Step> pick)
    {
        var g = new FakeGame(); var st = StoryState.New(s); var r = new Runner(s, st, g);
        for (int day = 1; day <= 5 && st.Ending.Length == 0; day++)
            for (double hour = 7; hour <= 18 && st.Ending.Length == 0; hour += 0.25)
            {
                g.W["playing"] = 1; g.W["day"] = day; g.W["hour"] = hour; g.W["senpai_near"] = 10; g.W["reputation"] = 0; g.W["murders"] = 0;
                world(day, hour, g); game(st);
                var e = r.Due(); if (e == null) continue;
                r.Start(e);
                for (int guard = 0; r.Busy; guard++)
                {
                    if (guard > 500) throw new Exception("stuck in " + e.Id);
                    if (r.ShownChoices.Count > 0) { var c = pick(e.Id, r.ShownChoices); r.Choose(r.ShownChoices.IndexOf(c), day, hour); } else r.Next();
                }
            }
        // round trip through the save format
        string js = Json.Write(st.ToJson());
        if (Json.Write(StoryState.FromJson((JObj)Json.Parse(js), s).ToJson()) != js) throw new Exception("save round trip changed the state");
        return st.Ending.Length > 0 ? st.Ending : "(week ended)";
    }
}
