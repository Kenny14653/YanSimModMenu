// Alternate Timeline Mode, part 1: the story engine (no Unity here, so it can be tested on its own).
//
// A timeline is a script in a small text format (see TIMELINES.md for the full reference):
//
//   timeline secret_revealed
//   var suspicion 0                      numbers the story keeps
//   char Osana 11                        speakers, with their student ID (portrait / in-game student)
//   doc page "The page Osana found"      a document the player can read in the Journal
//     ...text...
//   enddoc
//   ending partners normal "Partners in Crime" grade B
//     summary: ...
//     future: ...
//   endending
//   event lunch                          a story event
//     when day == 1 && hour >= 12.9 && near < 4 && !flag.met
//     once
//     Osana: Is this yours?             a line of dialogue
//     choice "It's mine." -> honest     a choice (optionally: choice "..." if <condition> -> label)
//     :honest                           a label
//     set trust += 5                    change a number (=, +=, -=)
//     flag honest                       set / clear a flag (unflag)
//     doc page                          unlock a document
//     objective Talk to Osana at lunch. the current objective
//     if suspicion >= 50 -> angry       conditional jump
//     goto done / ending partners / end
//     do tail 40                        ask the game to do something (the game decides what that means)
//     toast Osana is watching you.      a short on-screen message
//   endevent

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using YanSimModMenu.Endless;

namespace YanSimModMenu.Story
{
    // ======================================================================
    //  Expressions:  numbers, names (day, hour, flag.met, fired.intro ...), ! && || == != < <= > >= + - ( )
    // ======================================================================
    public abstract class Expr
    {
        public abstract double Eval(Func<string, double> get);
        public bool True(Func<string, double> get) { return Eval(get) != 0; }

        public static Expr Parse(string s)
        {
            List<string> t = Tokenize(s);
            int i = 0;
            Expr e = Or(t, ref i);
            if (i != t.Count) throw new FormatException("Unexpected '" + t[i] + "' in: " + s);
            return e;
        }

        static List<string> Tokenize(string s)
        {
            List<string> t = new List<string>();
            int i = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (char.IsDigit(c) || (c == '.' && i + 1 < s.Length && char.IsDigit(s[i + 1])))
                {
                    int st = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
                    t.Add(s.Substring(st, i - st)); continue;
                }
                if (char.IsLetter(c) || c == '_')
                {
                    int st = i; while (i < s.Length && (char.IsLetterOrDigit(s[i]) || s[i] == '_' || s[i] == '.' || s[i] == '-')) i++;
                    t.Add(s.Substring(st, i - st)); continue;
                }
                string two = i + 1 < s.Length ? s.Substring(i, 2) : "";
                if (two == "&&" || two == "||" || two == "==" || two == "!=" || two == "<=" || two == ">=") { t.Add(two); i += 2; continue; }
                if ("!<>()+-".IndexOf(c) >= 0) { t.Add(c.ToString()); i++; continue; }
                throw new FormatException("Unexpected character '" + c + "' in: " + s);
            }
            return t;
        }

        static string Peek(List<string> t, int i) { return i < t.Count ? t[i] : ""; }

        static Expr Or(List<string> t, ref int i)
        {
            Expr a = And(t, ref i);
            while (Peek(t, i) == "||") { i++; Expr b = And(t, ref i); a = new Bin("||", a, b); }
            return a;
        }
        static Expr And(List<string> t, ref int i)
        {
            Expr a = Cmp(t, ref i);
            while (Peek(t, i) == "&&") { i++; Expr b = Cmp(t, ref i); a = new Bin("&&", a, b); }
            return a;
        }
        static Expr Cmp(List<string> t, ref int i)
        {
            Expr a = Sum(t, ref i);
            string op = Peek(t, i);
            if (op == "==" || op == "!=" || op == "<" || op == "<=" || op == ">" || op == ">=") { i++; Expr b = Sum(t, ref i); a = new Bin(op, a, b); }
            return a;
        }
        static Expr Sum(List<string> t, ref int i)
        {
            Expr a = Unary(t, ref i);
            while (Peek(t, i) == "+" || Peek(t, i) == "-") { string op = t[i++]; Expr b = Unary(t, ref i); a = new Bin(op, a, b); }
            return a;
        }
        static Expr Unary(List<string> t, ref int i)
        {
            string p = Peek(t, i);
            if (p == "!") { i++; return new Not(Unary(t, ref i)); }
            if (p == "-") { i++; return new Bin("-", new Num(0), Unary(t, ref i)); }
            if (p == "(") { i++; Expr e = Or(t, ref i); if (Peek(t, i) != ")") throw new FormatException("Missing )"); i++; return e; }
            if (p.Length == 0) throw new FormatException("Expression ends too early");
            i++;
            double d;
            if (double.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return new Num(d);
            if (p == "true") return new Num(1);
            if (p == "false") return new Num(0);
            return new Var(p);
        }

        class Num : Expr { readonly double v; public Num(double v) { this.v = v; } public override double Eval(Func<string, double> g) { return v; } }
        class Var : Expr { public readonly string Name; public Var(string n) { Name = n; } public override double Eval(Func<string, double> g) { return g(Name); } }
        class Not : Expr { readonly Expr a; public Not(Expr a) { this.a = a; } public override double Eval(Func<string, double> g) { return a.Eval(g) == 0 ? 1 : 0; } }
        class Bin : Expr
        {
            readonly string op; readonly Expr a, b;
            public Bin(string op, Expr a, Expr b) { this.op = op; this.a = a; this.b = b; }
            public override double Eval(Func<string, double> g)
            {
                switch (op)
                {
                    case "&&": return a.Eval(g) != 0 && b.Eval(g) != 0 ? 1 : 0;
                    case "||": return a.Eval(g) != 0 || b.Eval(g) != 0 ? 1 : 0;
                    case "==": return Math.Abs(a.Eval(g) - b.Eval(g)) < 1e-9 ? 1 : 0;
                    case "!=": return Math.Abs(a.Eval(g) - b.Eval(g)) >= 1e-9 ? 1 : 0;
                    case "<": return a.Eval(g) < b.Eval(g) ? 1 : 0;
                    case "<=": return a.Eval(g) <= b.Eval(g) ? 1 : 0;
                    case ">": return a.Eval(g) > b.Eval(g) ? 1 : 0;
                    case ">=": return a.Eval(g) >= b.Eval(g) ? 1 : 0;
                    case "+": return a.Eval(g) + b.Eval(g);
                    default: return a.Eval(g) - b.Eval(g);
                }
            }
        }
    }

    // ======================================================================
    //  The parsed script
    // ======================================================================
    public enum Op { Line, Choice, Label, Goto, Set, Flag, Unflag, Doc, Objective, If, Ending, End, Do, Toast }

    public class Step
    {
        public Op Op;
        public string A, B, C;       // meaning depends on Op (speaker/text, label, var/op/value ...)
        public Expr Cond;
        public int Line;
    }

    public class StoryEvent
    {
        public string Id;
        public Expr When;
        public string WhenText = "";
        public bool Once = true;
        public int Priority;
        public List<Step> Steps = new List<Step>();
        public Dictionary<string, int> Labels = new Dictionary<string, int>();
    }

    public class Ending
    {
        public string Id, Category, Title, Grade = "B";
        public string Summary = "", Future = "";
    }

    public class Document { public string Id, Title, Text = ""; }

    public class Script
    {
        public string Id = "";
        public Dictionary<string, double> Vars = new Dictionary<string, double>();
        public HashSet<string> GameFlags = new HashSet<string>();
        public Dictionary<string, int> Chars = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public List<StoryEvent> Events = new List<StoryEvent>();
        public Dictionary<string, Document> Docs = new Dictionary<string, Document>();
        public Dictionary<string, Ending> Endings = new Dictionary<string, Ending>();
        public List<string> DocOrder = new List<string>();

        public StoryEvent Event(string id) { return Events.FirstOrDefault(e => e.Id == id); }

        public static Script Parse(string text)
        {
            Script s = new Script();
            string[] lines = text.Replace("\r", "").Split('\n');
            StoryEvent ev = null; Document doc = null; Ending end = null;
            for (int n = 0; n < lines.Length; n++)
            {
                string raw = lines[n];
                string l = raw.Trim();
                int ln = n + 1;
                try
                {
                    if (doc != null)
                    {
                        if (l == "enddoc") { doc.Text = doc.Text.TrimEnd(); doc = null; }
                        else doc.Text += (doc.Text.Length > 0 ? "\n" : "") + l;
                        continue;
                    }
                    if (end != null)
                    {
                        if (l == "endending") { end = null; continue; }
                        if (l.StartsWith("summary:")) end.Summary += (end.Summary.Length > 0 ? " " : "") + l.Substring(8).Trim();
                        else if (l.StartsWith("future:")) end.Future += (end.Future.Length > 0 ? " " : "") + l.Substring(7).Trim();
                        else if (l.Length > 0 && !l.StartsWith("#")) throw new FormatException("Inside an ending, lines start with summary: or future:");
                        continue;
                    }
                    if (l.Length == 0 || l.StartsWith("#")) continue;
                    string word = l.Split(' ')[0];
                    string rest = l.Length > word.Length ? l.Substring(word.Length).Trim() : "";
                    if (ev == null)
                    {
                        switch (word)
                        {
                            case "timeline": s.Id = rest; break;
                            case "gameflag": s.GameFlags.Add(rest); break;   // a flag the game code sets (e.g. broke_deal)
                            case "var": { string[] p = rest.Split(' '); s.Vars[p[0]] = p.Length > 1 ? double.Parse(p[1], CultureInfo.InvariantCulture) : 0; break; }
                            case "char": { int k = rest.LastIndexOf(' '); s.Chars[rest.Substring(0, k).Trim()] = int.Parse(rest.Substring(k + 1), CultureInfo.InvariantCulture); break; }
                            case "doc": { string id = rest.Split(' ')[0]; doc = new Document { Id = id, Title = Quoted(rest.Substring(id.Length)) }; s.Docs[id] = doc; s.DocOrder.Add(id); break; }
                            case "ending":
                            {
                                string[] p = rest.Split(new[] { ' ' }, 3);
                                end = new Ending { Id = p[0], Category = p[1] };
                                string tail = p[2];
                                end.Title = Quoted(tail);
                                int g = tail.LastIndexOf(" grade ");
                                if (g >= 0) end.Grade = tail.Substring(g + 7).Trim();
                                s.Endings[end.Id] = end;
                                break;
                            }
                            case "event": ev = new StoryEvent { Id = rest }; s.Events.Add(ev); break;
                            default: throw new FormatException("Unknown command '" + word + "'");
                        }
                        continue;
                    }
                    // inside an event
                    switch (word)
                    {
                        case "endevent": ev = null; continue;
                        case "when": ev.When = Expr.Parse(rest); ev.WhenText = rest; continue;
                        case "once": ev.Once = true; continue;
                        case "repeat": ev.Once = false; continue;
                        case "priority": ev.Priority = int.Parse(rest, CultureInfo.InvariantCulture); continue;
                    }
                    Step st = new Step { Line = ln };
                    if (l.StartsWith(":")) { st.Op = Op.Label; st.A = l.Substring(1).Trim(); ev.Labels[st.A] = ev.Steps.Count; }
                    else if (word == "choice")
                    {
                        st.Op = Op.Choice;
                        st.A = Quoted(rest);
                        string after = rest.Substring(rest.LastIndexOf('"') + 1).Trim();
                        int arrow = after.IndexOf("->");
                        if (arrow < 0) throw new FormatException("A choice needs -> label");
                        string cond = after.Substring(0, arrow).Trim();
                        if (cond.StartsWith("if ")) st.Cond = Expr.Parse(cond.Substring(3));
                        st.B = after.Substring(arrow + 2).Trim();
                    }
                    else if (word == "goto") { st.Op = Op.Goto; st.A = rest; }
                    else if (word == "set")
                    {
                        string[] p = rest.Split(new[] { ' ' }, 3);
                        st.Op = Op.Set; st.A = p[0]; st.B = p[1]; st.Cond = Expr.Parse(p[2]);
                        if (st.B != "=" && st.B != "+=" && st.B != "-=") throw new FormatException("set needs =, += or -=");
                    }
                    else if (word == "flag") { st.Op = Op.Flag; st.A = rest; }
                    else if (word == "unflag") { st.Op = Op.Unflag; st.A = rest; }
                    else if (word == "doc") { st.Op = Op.Doc; st.A = rest; }
                    else if (word == "objective") { st.Op = Op.Objective; st.A = rest; }
                    else if (word == "if")
                    {
                        int arrow = rest.LastIndexOf("->");
                        if (arrow < 0) throw new FormatException("if needs -> label");
                        st.Op = Op.If; st.Cond = Expr.Parse(rest.Substring(0, arrow)); st.A = rest.Substring(arrow + 2).Trim();
                    }
                    else if (word == "ending") { st.Op = Op.Ending; st.A = rest; }
                    else if (word == "end") st.Op = Op.End;
                    else if (word == "do") { st.Op = Op.Do; string[] p = rest.Split(new[] { ' ' }, 2); st.A = p[0]; st.B = p.Length > 1 ? p[1] : ""; }
                    else if (word == "toast") { st.Op = Op.Toast; st.A = rest; }
                    else
                    {
                        int colon = l.IndexOf(':');
                        if (colon <= 0) throw new FormatException("Not a command or a line of dialogue");
                        st.Op = Op.Line; st.A = l.Substring(0, colon).Trim(); st.B = l.Substring(colon + 1).Trim();
                    }
                    ev.Steps.Add(st);
                }
                catch (Exception e) { throw new FormatException("Story line " + ln + ": " + e.Message + "\n  " + raw); }
            }
            if (ev != null) throw new FormatException("Event " + ev.Id + " has no endevent");
            if (doc != null) throw new FormatException("Document " + doc.Id + " has no enddoc");
            return s;
        }

        static string Quoted(string s)
        {
            int a = s.IndexOf('"'), b = s.IndexOf('"', a + 1);
            if (a < 0 || b < 0) throw new FormatException("Expected text in quotes");
            return s.Substring(a + 1, b - a - 1);
        }

        // Everything a script refers to must exist.
        public List<string> Check(IEnumerable<string> engineNames)
        {
            List<string> bad = new List<string>();
            HashSet<string> speakers = new HashSet<string>(Chars.Keys, StringComparer.OrdinalIgnoreCase) { "narr", "Ayano" };
            HashSet<string> flags = new HashSet<string>(Events.SelectMany(e => e.Steps).Where(x => x.Op == Op.Flag).Select(x => x.A).Concat(GameFlags));
            foreach (StoryEvent e in Events)
            {
                if (e.When == null) bad.Add(e.Id + ": no when");
                if (Events.Count(x => x.Id == e.Id) > 1) bad.Add(e.Id + ": two events with this id");
                foreach (Step st in e.Steps)
                {
                    string where = e.Id + " line " + st.Line + ": ";
                    if (st.Op == Op.Line && !speakers.Contains(st.A)) bad.Add(where + "unknown speaker " + st.A);
                    if ((st.Op == Op.Choice ? st.B : (st.Op == Op.Goto || st.Op == Op.If ? st.A : null)) is string lab && !e.Labels.ContainsKey(lab)) bad.Add(where + "no label " + lab);
                    if (st.Op == Op.Doc && !Docs.ContainsKey(st.A)) bad.Add(where + "no document " + st.A);
                    if (st.Op == Op.Ending && !Endings.ContainsKey(st.A)) bad.Add(where + "no ending " + st.A);
                }
                // the last step of an event must not fall through into nothing while choices are pending
                if (e.Steps.Count > 0 && e.Steps.Last().Op == Op.Choice) bad.Add(e.Id + ": ends with a choice");
            }
            // every name used in a condition must be something
            HashSet<string> known = new HashSet<string>(Vars.Keys.Concat(engineNames));
            foreach (StoryEvent e in Events)
                foreach (string name in Names(e.WhenText).Concat(e.Steps.Where(x => x.Op == Op.Set).Select(x => x.A)))
                    if (!known.Contains(name) && !name.StartsWith("flag.") && !name.StartsWith("fired.") && !name.StartsWith("doc.") && !name.StartsWith("choice."))
                        bad.Add(e.Id + ": unknown name " + name);
            foreach (StoryEvent e in Events)
                foreach (string name in Names(e.WhenText).Where(n => n.StartsWith("flag.")))
                    if (!flags.Contains(name.Substring(5))) bad.Add(e.Id + ": flag never set: " + name);
            return bad;
        }

        static IEnumerable<string> Names(string expr)
        {
            foreach (string w in expr.Split(new[] { ' ', '(', ')', '!', '&', '|', '<', '>', '=', '+', '-' }, StringSplitOptions.RemoveEmptyEntries))
                if (char.IsLetter(w[0]) && w != "true" && w != "false") yield return w;
        }
    }

    // ======================================================================
    //  The player's progress in one timeline (saved as JSON)
    // ======================================================================
    public class StoryState
    {
        public Dictionary<string, double> Vars = new Dictionary<string, double>();
        public HashSet<string> Flags = new HashSet<string>(), Fired = new HashSet<string>(), Docs = new HashSet<string>();
        public List<JObj> Decisions = new List<JObj>();      // {day, hour, event, choice}
        public string Objective = "", Ending = "";
        public int Profile = -1;
        public string Started = "", Updated = "";

        public JObj ToJson()
        {
            JObj o = new JObj();
            o["Format"] = "YanSimTimelineSave"; o["Version"] = 1L;
            o["Profile"] = (long)Profile; o["Started"] = Started; o["Updated"] = Updated;
            JObj v = new JObj(); foreach (KeyValuePair<string, double> kv in Vars) v[kv.Key] = kv.Value; o["Vars"] = v;
            o["Flags"] = Flags.Cast<object>().ToList(); o["Fired"] = Fired.Cast<object>().ToList(); o["Docs"] = Docs.Cast<object>().ToList();
            o["Decisions"] = Decisions.Cast<object>().ToList();
            o["Objective"] = Objective; o["Ending"] = Ending;
            return o;
        }

        public static StoryState FromJson(JObj o, Script s)
        {
            StoryState st = New(s);
            if (o == null) return st;
            st.Profile = o.Int("Profile", -1); st.Started = o.Str("Started"); st.Updated = o.Str("Updated");
            JObj v = o.Obj("Vars");
            if (v != null) foreach (KeyValuePair<string, object> kv in v) st.Vars[kv.Key] = Json.ToNum(kv.Value);
            foreach (string k in new[] { "Flags", "Fired", "Docs" })
            {
                HashSet<string> set = k == "Flags" ? st.Flags : (k == "Fired" ? st.Fired : st.Docs);
                if (o.Arr(k) != null) foreach (object x in o.Arr(k)) set.Add(Json.Str(x));
            }
            if (o.Arr("Decisions") != null) st.Decisions = o.Arr("Decisions").OfType<JObj>().ToList();
            st.Objective = o.Str("Objective"); st.Ending = o.Str("Ending");
            return st;
        }

        public static StoryState New(Script s)
        {
            StoryState st = new StoryState { Started = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) };
            foreach (KeyValuePair<string, double> kv in s.Vars) st.Vars[kv.Key] = kv.Value;
            return st;
        }
    }

    // ======================================================================
    //  Running a script: which event fires, and stepping through it
    // ======================================================================
    public interface IStoryHost
    {
        double World(string name, out bool known);   // day, hour, near, ... from the game
        void Do(string action, string arg);          // "do tail 40" etc.
        void Toast(string text);
    }

    public class Runner
    {
        public readonly Script Script;
        public readonly StoryState State;
        readonly IStoryHost host;
        public StoryEvent Current;
        int pc;
        public Step ShownLine;                      // the line on screen
        public List<Step> ShownChoices = new List<Step>();
        public string EndingReached;

        public Runner(Script s, StoryState st, IStoryHost host) { Script = s; State = st; this.host = host; }

        public static readonly string[] EngineNames = { "day", "week", "hour", "near", "sees", "alive", "murders", "deaths_today", "reputation", "bloody", "armed", "insane", "carrying", "senpai_near", "rival_witnessed", "playing", "in_event" };

        public double Get(string name)
        {
            double v;
            if (name.StartsWith("flag.")) return State.Flags.Contains(name.Substring(5)) ? 1 : 0;
            if (name.StartsWith("fired.")) return State.Fired.Contains(name.Substring(6)) ? 1 : 0;
            if (name.StartsWith("doc.")) return State.Docs.Contains(name.Substring(4)) ? 1 : 0;
            if (name.StartsWith("choice.")) return State.Decisions.Any(d => d.Str("Label") == name.Substring(7)) ? 1 : 0;
            if (State.Vars.TryGetValue(name, out v)) return v;
            bool known;
            v = host.World(name, out known);
            return known ? v : 0;
        }

        public bool Busy { get { return Current != null; } }

        // The first event (highest priority, then script order) whose condition holds.
        public StoryEvent Due()
        {
            if (State.Ending.Length > 0) return null;
            StoryEvent best = null;
            foreach (StoryEvent e in Script.Events)
            {
                if (e.Once && State.Fired.Contains(e.Id)) continue;
                bool ok;
                try { ok = e.When.True(Get); } catch (Exception) { ok = false; }
                if (!ok) continue;
                if (best == null || e.Priority > best.Priority) best = e;
            }
            return best;
        }

        public void Start(StoryEvent e)
        {
            Current = e;
            pc = 0;
            State.Fired.Add(e.Id);
            Run();
        }

        // Runs commands until a line or a set of choices needs the player, or the event ends.
        void Run()
        {
            ShownLine = null;
            ShownChoices.Clear();
            int guard = 0;
            while (Current != null)
            {
                if (++guard > 10000) { host.Toast("Story loop stopped in " + Current.Id); Current = null; return; }
                if (pc >= Current.Steps.Count) { Current = null; return; }
                Step st = Current.Steps[pc];
                switch (st.Op)
                {
                    case Op.Line:
                        ShownLine = st; pc++; return;
                    case Op.Choice:
                        while (pc < Current.Steps.Count && Current.Steps[pc].Op == Op.Choice)
                        {
                            Step c = Current.Steps[pc++];
                            bool ok = true;
                            try { if (c.Cond != null) ok = c.Cond.True(Get); } catch (Exception) { ok = false; }
                            if (ok) ShownChoices.Add(c);
                        }
                        if (ShownChoices.Count > 0) return;
                        break;   // no choice is available: carry on
                    case Op.Label: pc++; break;
                    case Op.Goto: pc = Current.Labels[st.A]; break;
                    case Op.If: pc = st.Cond.True(Get) ? Current.Labels[st.A] : pc + 1; break;
                    case Op.Set:
                    {
                        double val = st.Cond.Eval(Get), cur = Get(st.A);
                        State.Vars[st.A] = st.B == "=" ? val : (st.B == "+=" ? cur + val : cur - val);
                        pc++; break;
                    }
                    case Op.Flag: State.Flags.Add(st.A); pc++; break;
                    case Op.Unflag: State.Flags.Remove(st.A); pc++; break;
                    case Op.Doc: if (State.Docs.Add(st.A)) host.Toast("New document: " + Script.Docs[st.A].Title); pc++; break;
                    case Op.Objective: State.Objective = st.A; host.Toast("Objective: " + st.A); pc++; break;
                    case Op.Toast: host.Toast(st.A); pc++; break;
                    case Op.Do: host.Do(st.A, st.B); pc++; break;
                    case Op.Ending: State.Ending = st.A; EndingReached = st.A; Current = null; return;
                    case Op.End: Current = null; return;
                }
            }
        }

        public void Next() { if (ShownChoices.Count == 0 && Current != null) Run(); else if (Current == null) ShownLine = null; }

        public void Choose(int i, double day, double hour)
        {
            if (i < 0 || i >= ShownChoices.Count) return;
            Step c = ShownChoices[i];
            JObj d = new JObj();
            d["Day"] = (long)day; d["Hour"] = Math.Round(hour, 2); d["Event"] = Current.Id; d["Choice"] = c.A; d["Label"] = c.B;
            State.Decisions.Add(d);
            pc = Current.Labels[c.B];
            Run();
        }

        // Grade for an ending: its own grade, one lower if suspicion ended high.
        public static string Grade(Ending e, StoryState st)
        {
            string[] g = { "S", "A", "B", "C", "D" };
            int i = Array.IndexOf(g, e.Grade);
            if (i < 0) i = 2;
            double s;
            if (st.Vars.TryGetValue("suspicion", out s) && s >= 75 && i < 4 && e.Category != "true") i++;
            return g[i];
        }
    }
}
