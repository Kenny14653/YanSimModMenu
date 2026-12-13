// Endless Mode, part 1: everything that doesn't touch Unity (so it can be tested outside the game).
//
// How it works (see ENDLESS.md for the full picture):
//   The game's 1980s mode (and Custom Mode on top of it) has ten rival "slots": week N's rival is
//   student 10+N, whose routine, events and cutscene belong to that number. After week 10 the game
//   ends. Endless Mode keeps its own week counter (1, 2, ... 500 ...) and, when the game is about to
//   go from week 10 to the ending, sends it back to slot 2 instead. Each new week, the slot that is
//   about to be used is "recycled": the student in it gets a brand-new generated identity (written
//   into Custom.json, which the game reads at every scene load) and the game's per-student records
//   for that ID (dead, expelled, kidnapped, reputation, learned likes...) are reset.
//   Campaign week W uses slot 1 for W = 1, then slots 2..10 over and over.
//
// Campaign files (BepInEx/config/EndlessMode/campaigns/<id>/):
//   campaign.json    settings, counters, statistics, the current rival   (small, always loaded)
//   baseline.json    the school as it was when the campaign started       (schedules, structure)
//   population.json  every student's current identity                    (~100 students)
//   history/week_000123.json   one file per finished week                (read only when viewed)
//   backups/week_000123/       campaign + population as that week started (last 12 kept)
//   original_files/            Custom Mode text/media files the campaign replaced

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace YanSimModMenu.Endless
{
    // ======================================================================
    //  A small JSON reader/writer that keeps key order and number types.
    // ======================================================================
    public class JObj : IEnumerable<KeyValuePair<string, object>>
    {
        readonly List<string> keys = new List<string>();
        readonly Dictionary<string, object> map = new Dictionary<string, object>();

        public object this[string k]
        {
            get { object v; return map.TryGetValue(k, out v) ? v : null; }
            set { if (!map.ContainsKey(k)) keys.Add(k); map[k] = value; }
        }
        public bool Has(string k) { return map.ContainsKey(k); }
        public void Remove(string k) { if (map.Remove(k)) keys.Remove(k); }
        public IEnumerable<string> Keys { get { return keys; } }
        public int Count { get { return keys.Count; } }
        public IEnumerator<KeyValuePair<string, object>> GetEnumerator() { foreach (string k in keys) yield return new KeyValuePair<string, object>(k, map[k]); }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }

        public string Str(string k, string def = "") { object v = this[k]; return v == null ? def : Json.Str(v); }
        public int Int(string k, int def = 0) { return Json.ToInt(this[k], def); }
        public double Num(string k, double def = 0) { return Json.ToNum(this[k], def); }
        public bool Bool(string k, bool def = false) { object v = this[k]; return v is bool ? (bool)v : def; }
        public JObj Obj(string k) { return this[k] as JObj; }
        public List<object> Arr(string k) { return this[k] as List<object>; }
    }

    public static class Json
    {
        public static object Parse(string text)
        {
            int i = 0;
            if (text.Length > 0 && text[0] == '﻿') i = 1;
            object v = Value(text, ref i);
            Ws(text, ref i);
            if (i < text.Length) throw new FormatException("Extra text after JSON at " + i);
            return v;
        }

        static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

        static object Value(string s, ref int i)
        {
            Ws(s, ref i);
            if (i >= s.Length) throw new FormatException("Unexpected end of JSON");
            char c = s[i];
            if (c == '{')
            {
                JObj o = new JObj(); i++;
                Ws(s, ref i);
                if (s[i] == '}') { i++; return o; }
                while (true)
                {
                    Ws(s, ref i);
                    string k = Str(s, ref i);
                    Ws(s, ref i);
                    if (s[i] != ':') throw new FormatException("Expected : at " + i);
                    i++;
                    o[k] = Value(s, ref i);
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return o; }
                    throw new FormatException("Expected , or } at " + i);
                }
            }
            if (c == '[')
            {
                List<object> a = new List<object>(); i++;
                Ws(s, ref i);
                if (s[i] == ']') { i++; return a; }
                while (true)
                {
                    a.Add(Value(s, ref i));
                    Ws(s, ref i);
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return a; }
                    throw new FormatException("Expected , or ] at " + i);
                }
            }
            if (c == '"') return Str(s, ref i);
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
            if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
            if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
            int st = i;
            while (i < s.Length && "+-0123456789.eE".IndexOf(s[i]) >= 0) i++;
            string n = s.Substring(st, i - st);
            if (n.Length == 0) throw new FormatException("Bad JSON value at " + st);
            if (n.IndexOfAny(new[] { '.', 'e', 'E' }) >= 0) return double.Parse(n, CultureInfo.InvariantCulture);
            long l;
            if (long.TryParse(n, NumberStyles.Integer, CultureInfo.InvariantCulture, out l)) return l;
            return double.Parse(n, CultureInfo.InvariantCulture);
        }

        static string Str(string s, ref int i)
        {
            if (s[i] != '"') throw new FormatException("Expected string at " + i);
            i++;
            StringBuilder b = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') return b.ToString();
                if (c != '\\') { b.Append(c); continue; }
                char e = s[i++];
                switch (e)
                {
                    case 'n': b.Append('\n'); break;
                    case 'r': b.Append('\r'); break;
                    case 't': b.Append('\t'); break;
                    case 'b': b.Append('\b'); break;
                    case 'f': b.Append('\f'); break;
                    case 'u': b.Append((char)Convert.ToInt32(s.Substring(i, 4), 16)); i += 4; break;
                    default: b.Append(e); break;
                }
            }
            throw new FormatException("Unterminated string");
        }

        public static string Write(object v)
        {
            StringBuilder b = new StringBuilder();
            WriteValue(b, v, 0);
            return b.ToString();
        }

        static void Indent(StringBuilder b, int n) { b.Append('\n'); b.Append(' ', n * 2); }

        static void WriteValue(StringBuilder b, object v, int depth)
        {
            if (v == null) { b.Append("null"); return; }
            if (v is string) { Quote(b, (string)v); return; }
            if (v is bool) { b.Append((bool)v ? "true" : "false"); return; }
            if (v is double || v is float || v is decimal)
            {
                double d = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                string t = d.ToString("R", CultureInfo.InvariantCulture);
                if (t.IndexOfAny(new[] { '.', 'E', 'e' }) < 0) t += ".0";
                b.Append(t);
                return;
            }
            if (v is long || v is int || v is short || v is byte) { b.Append(Convert.ToInt64(v, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)); return; }
            JObj o = v as JObj;
            if (o != null)
            {
                if (o.Count == 0) { b.Append("{}"); return; }
                b.Append('{');
                bool first = true;
                foreach (KeyValuePair<string, object> kv in o)
                {
                    if (!first) b.Append(',');
                    first = false;
                    Indent(b, depth + 1);
                    Quote(b, kv.Key);
                    b.Append(": ");
                    WriteValue(b, kv.Value, depth + 1);
                }
                Indent(b, depth);
                b.Append('}');
                return;
            }
            IList list = v as IList;
            if (list != null)
            {
                if (list.Count == 0) { b.Append("[]"); return; }
                bool simple = list.Cast<object>().All(x => !(x is JObj) && !(x is IList));
                b.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) b.Append(simple ? ", " : ",");
                    if (!simple) Indent(b, depth + 1);
                    WriteValue(b, list[i], depth + 1);
                }
                if (!simple) Indent(b, depth);
                b.Append(']');
                return;
            }
            Quote(b, Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        static void Quote(StringBuilder b, string s)
        {
            b.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': b.Append("\\\""); break;
                    case '\\': b.Append("\\\\"); break;
                    case '\n': b.Append("\\n"); break;
                    case '\r': b.Append("\\r"); break;
                    case '\t': b.Append("\\t"); break;
                    default:
                        if (c < 32) b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c);
                        break;
                }
            }
            b.Append('"');
        }

        public static string Str(object v) { return v == null ? "" : (v is double ? ((double)v).ToString(CultureInfo.InvariantCulture) : Convert.ToString(v, CultureInfo.InvariantCulture)); }

        public static double ToNum(object v, double def = 0)
        {
            if (v == null) return def;
            if (v is long) return (long)v;
            if (v is int) return (int)v;
            if (v is double) return (double)v;
            if (v is bool) return (bool)v ? 1 : 0;
            double d;
            return double.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out d) ? d : def;
        }

        public static int ToInt(object v, int def = 0) { return v == null ? def : (int)Math.Round(ToNum(v, def)); }

        // A new value with the same JSON type as the old one (the game's files mix "12" and 12).
        public static object Like(object old, double value)
        {
            if (old is string) return ((long)Math.Round(value)).ToString(CultureInfo.InvariantCulture);
            if (old is double) return value;
            return (long)Math.Round(value);
        }

        public static object Clone(object v)
        {
            JObj o = v as JObj;
            if (o != null) { JObj c = new JObj(); foreach (KeyValuePair<string, object> kv in o) c[kv.Key] = Clone(kv.Value); return c; }
            List<object> l = v as List<object>;
            if (l != null) return l.Select(Clone).ToList();
            return v;
        }

        public static JObj ReadFile(string path) { return Parse(File.ReadAllText(path)) as JObj; }

        // Write to a temporary file first, then swap it in, so a crash never leaves half a file.
        public static void WriteFileAtomic(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text, new UTF8Encoding(false));
            if (File.Exists(path))
            {
                string bak = path + ".bak";
                try { if (File.Exists(bak)) File.Delete(bak); File.Replace(tmp, path, bak); return; }
                catch (Exception) { }
                File.Copy(tmp, path, true);
                File.Delete(tmp);
            }
            else File.Move(tmp, path);
        }
    }

    // ======================================================================
    //  The game's Custom Mode data (Custom.json, CustomTopics.json, Misc.json)
    // ======================================================================
    public class School
    {
        public List<object> Students;   // index = student ID
        public List<object> Topics;     // entries with "ID" and "1".."25" = 0 neutral / 1 dislike / 2 like
        public JObj Misc;

        public JObj Student(int id) { return id >= 0 && Students != null && id < Students.Count ? Students[id] as JObj : null; }
        public int Count { get { return Students == null ? 0 : Students.Count; } }

        JObj TopicEntry(int id)
        {
            if (Topics == null) return null;
            foreach (object o in Topics) { JObj t = o as JObj; if (t != null && t.Int("ID", -1) == id) return t; }
            return null;
        }

        public int GetTopic(int id, int topic) { JObj t = TopicEntry(id); return t == null ? 0 : t.Int(topic.ToString(CultureInfo.InvariantCulture)); }

        public void SetTopic(int id, int topic, int value)
        {
            JObj t = TopicEntry(id);
            if (t == null) return;
            string k = topic.ToString(CultureInfo.InvariantCulture);
            t[k] = Json.Like(t[k] ?? "0", value);
        }

        public object MiscAt(string key, int i) { List<object> a = Misc == null ? null : Misc.Arr(key); return a != null && i >= 0 && i < a.Count ? a[i] : null; }
        public void SetMiscAt(string key, int i, double v)
        {
            List<object> a = Misc == null ? null : Misc.Arr(key);
            if (a == null) return;
            while (a.Count <= i) a.Add(Json.Like(a.Count > 0 ? a[0] : (object)0L, 0));
            a[i] = Json.Like(a[i], v);
        }

        public School Clone()
        {
            return new School { Students = (List<object>)Json.Clone(Students), Topics = (List<object>)Json.Clone(Topics), Misc = (JObj)Json.Clone(Misc) };
        }

        public JObj ToJson() { JObj o = new JObj(); o["Custom"] = Students; o["Topics"] = Topics; o["Misc"] = Misc; return o; }
        public static School FromJson(JObj o) { return o == null ? null : new School { Students = o.Arr("Custom"), Topics = o.Arr("Topics"), Misc = o.Obj("Misc") }; }

        public static School LoadGame(string jsonDir)
        {
            return new School
            {
                Students = Json.Parse(File.ReadAllText(Path.Combine(jsonDir, "Custom.json"))) as List<object>,
                Topics = Json.Parse(File.ReadAllText(Path.Combine(jsonDir, "CustomTopics.json"))) as List<object>,
                Misc = Json.Parse(File.ReadAllText(Path.Combine(jsonDir, "Misc.json"))) as JObj,
            };
        }

        public void SaveGame(string jsonDir)
        {
            Json.WriteFileAtomic(Path.Combine(jsonDir, "Custom.json"), Json.Write(Students));
            Json.WriteFileAtomic(Path.Combine(jsonDir, "CustomTopics.json"), Json.Write(Topics));
            Json.WriteFileAtomic(Path.Combine(jsonDir, "Misc.json"), Json.Write(Misc));
        }
    }

    // ======================================================================
    //  Settings
    // ======================================================================
    public class EndlessSettings
    {
        public int StartWeek = 1;              // the number the campaign's first week is shown as
        public int StartDifficulty = 2;        // 0 Very Easy .. 4 Very Hard
        public int Scaling = 1;                // 0 slow, 1 normal, 2 fast
        public bool RandomDifficulty = true;   // off: every rival is StartDifficulty
        public int SpecialFrequency = 1;       // 0 never, 1 rare, 2 uncommon, 3 common
        public bool RivalProtection = true;    // students who watch the rival
        public bool SpecialRivals = true;
        public bool ReturningRivals = true;
        public bool DynamicRelationships = true;
        public bool PopulationChanges = true;  // transfer students replace students who are gone
        public int TransfersPerWeek = 3;
        public bool RandomNames = true, RandomLooks = true, RandomPersonas = true, RandomCrushes = true,
                    RandomRelationships = true, RandomArchetypes = true;
        public bool NewSchoolAtStart = true;   // new identities for every student when the campaign starts
        public bool NaturalHairOnly = false;
        public bool CanonMethod = true;        // pick each week's elimination method (calendar / canon rule)
        public bool WriteCutscene = true;      // write the week's intro narration and diary

        public JObj ToJson()
        {
            JObj o = new JObj();
            foreach (System.Reflection.FieldInfo f in GetType().GetFields())
            {
                object v = f.GetValue(this);
                o[f.Name] = v is int ? (object)(long)(int)v : v;
            }
            return o;
        }

        public static EndlessSettings FromJson(JObj o)
        {
            EndlessSettings s = new EndlessSettings();
            if (o == null) return s;
            foreach (System.Reflection.FieldInfo f in s.GetType().GetFields())
            {
                if (!o.Has(f.Name)) continue;
                if (f.FieldType == typeof(int)) f.SetValue(s, o.Int(f.Name));
                else if (f.FieldType == typeof(bool)) f.SetValue(s, o.Bool(f.Name));
            }
            s.StartDifficulty = Math.Max(0, Math.Min(4, s.StartDifficulty));
            s.Scaling = Math.Max(0, Math.Min(2, s.Scaling));
            s.SpecialFrequency = Math.Max(0, Math.Min(3, s.SpecialFrequency));
            s.TransfersPerWeek = Math.Max(0, Math.Min(10, s.TransfersPerWeek));
            s.StartWeek = Math.Max(1, Math.Min(100000, s.StartWeek));
            return s;
        }
    }

    // ======================================================================
    //  A campaign (campaign.json)
    // ======================================================================
    public class Campaign
    {
        public string Id, Name, Created;
        public int Seed;
        public int Profile = -1;          // the game's profile this campaign plays on (-1: not bound yet)
        public int Week = 1;              // endless week counter
        public int Slot = 1;              // the game's week (1..10) this week is played in
        public bool WeekConfirmed;        // the school was loaded in this week, so it was really played
        public int WeeksCompleted;
        public EndlessSettings Settings = new EndlessSettings();
        public JObj Stats = new JObj();
        public JObj CurrentRival;         // this week's rival (same shape as a history entry)
        public List<string> UsedNames = new List<string>();
        public List<int> ResolvedWeeks = new List<int>();  // weeks whose rival was resolved without killing (for returning rivals)
        public string LastNote = "";

        public int ShownWeek { get { return Week + Settings.StartWeek - 1; } }

        public JObj ToJson()
        {
            JObj o = new JObj();
            o["Format"] = "YanSimEndlessCampaign"; o["Version"] = 1L;
            o["Id"] = Id; o["Name"] = Name; o["Created"] = Created; o["Seed"] = (long)Seed;
            o["Profile"] = (long)Profile; o["Week"] = (long)Week; o["Slot"] = (long)Slot; o["WeekConfirmed"] = WeekConfirmed;
            o["WeeksCompleted"] = (long)WeeksCompleted;
            o["Settings"] = Settings.ToJson(); o["Stats"] = Stats; o["CurrentRival"] = CurrentRival;
            o["UsedNames"] = UsedNames.Cast<object>().ToList();
            o["ResolvedWeeks"] = ResolvedWeeks.Select(x => (object)(long)x).ToList();
            o["LastNote"] = LastNote;
            return o;
        }

        public static Campaign FromJson(JObj o)
        {
            if (o == null || o.Str("Format") != "YanSimEndlessCampaign") throw new FormatException("Not an Endless Mode campaign file.");
            Campaign c = new Campaign
            {
                Id = o.Str("Id"), Name = o.Str("Name"), Created = o.Str("Created"), Seed = o.Int("Seed"),
                Profile = o.Int("Profile", -1), Week = Math.Max(1, o.Int("Week", 1)), Slot = Math.Max(1, Math.Min(10, o.Int("Slot", 1))),
                WeekConfirmed = o.Bool("WeekConfirmed"), WeeksCompleted = o.Int("WeeksCompleted"),
                Settings = EndlessSettings.FromJson(o.Obj("Settings")), Stats = o.Obj("Stats") ?? new JObj(),
                CurrentRival = o.Obj("CurrentRival"), LastNote = o.Str("LastNote"),
            };
            if (o.Arr("UsedNames") != null) c.UsedNames = o.Arr("UsedNames").Select(Json.Str).ToList();
            if (o.Arr("ResolvedWeeks") != null) c.ResolvedWeeks = o.Arr("ResolvedWeeks").Select(x => Json.ToInt(x)).ToList();
            return c;
        }

        public int Stat(string k) { return Stats.Int(k); }
        public void AddStat(string k, int n = 1) { Stats[k] = (long)(Stats.Int(k) + n); }

        public static string Rank(int weeks)
        {
            if (weeks >= 500) return "Eternal Yandere";
            if (weeks >= 250) return "Legend of Akademi";
            if (weeks >= 100) return "Unstoppable";
            if (weeks >= 50) return "Obsessed";
            if (weeks >= 25) return "Devoted";
            if (weeks >= 10) return "Determined";
            if (weeks >= 1) return "Smitten";
            return "Newcomer";
        }
    }

    // ======================================================================
    //  Where campaigns live, and everything that reads/writes them
    // ======================================================================
    public class CampaignStore
    {
        public readonly string Root;
        public Action<string> Log = s => { };
        public const int BackupsKept = 12;

        public CampaignStore(string root) { Root = root; Directory.CreateDirectory(CampaignsDir); Directory.CreateDirectory(PresetsDir); }

        public string CampaignsDir { get { return Path.Combine(Root, "campaigns"); } }
        public string PresetsDir { get { return Path.Combine(Root, "presets"); } }
        public string ExportsDir { get { return Path.Combine(Root, "exports"); } }
        public string Dir(string id) { return Path.Combine(CampaignsDir, id); }
        string F(string id, string name) { return Path.Combine(Dir(id), name); }
        public string HistoryDir(string id) { return F(id, "history"); }
        public string OriginalFilesDir(string id) { return F(id, "original_files"); }

        public List<Campaign> List()
        {
            List<Campaign> list = new List<Campaign>();
            foreach (string d in Directory.GetDirectories(CampaignsDir))
            {
                try { list.Add(LoadCampaign(Path.GetFileName(d))); }
                catch (Exception e) { Log("Skipping campaign folder " + Path.GetFileName(d) + ": " + e.Message); }
            }
            return list.OrderBy(c => c.Created).ToList();
        }

        public Campaign LoadCampaign(string id)
        {
            string f = F(id, "campaign.json");
            try { return Campaign.FromJson(Json.ReadFile(f)); }
            catch (Exception e)
            {
                // A crash while saving: fall back to the copy kept by the last save.
                if (File.Exists(f + ".bak")) { Log("campaign.json unreadable (" + e.Message + "), using the previous save."); return Campaign.FromJson(Json.ReadFile(f + ".bak")); }
                throw;
            }
        }

        public void SaveCampaign(Campaign c) { Json.WriteFileAtomic(F(c.Id, "campaign.json"), Json.Write(c.ToJson())); }

        public School LoadSchool(string id, string which)
        {
            string f = F(id, which + ".json");
            try { return School.FromJson(Json.ReadFile(f)); }
            catch (Exception)
            {
                if (File.Exists(f + ".bak")) return School.FromJson(Json.ReadFile(f + ".bak"));
                throw;
            }
        }
        public void SaveSchool(string id, string which, School s) { Json.WriteFileAtomic(F(id, which + ".json"), Json.Write(s.ToJson())); }

        public string NewId() { return DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + new Random().Next(1000, 9999); }

        // ---- history: one file per week, read only when looked at ----
        static string HistoryName(int week) { return "week_" + week.ToString("D6", CultureInfo.InvariantCulture) + ".json"; }

        public void WriteHistory(string id, JObj rival)
        {
            Json.WriteFileAtomic(Path.Combine(HistoryDir(id), HistoryName(rival.Int("Week"))), Json.Write(rival));
        }

        public JObj ReadHistory(string id, int week)
        {
            string f = Path.Combine(HistoryDir(id), HistoryName(week));
            try { return File.Exists(f) ? Json.ReadFile(f) : null; } catch (Exception) { return null; }
        }

        public List<int> HistoryWeeks(string id)
        {
            string d = HistoryDir(id);
            if (!Directory.Exists(d)) return new List<int>();
            return Directory.GetFiles(d, "week_*.json").Select(f =>
            {
                int w;
                return int.TryParse(Path.GetFileNameWithoutExtension(f).Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out w) ? w : -1;
            }).Where(w => w > 0).OrderBy(w => w).ToList();
        }

        // ---- backups: the campaign and population as each week started ----
        public void Backup(Campaign c)
        {
            string d = Path.Combine(F(c.Id, "backups"), "week_" + c.Week.ToString("D6", CultureInfo.InvariantCulture));
            Directory.CreateDirectory(d);
            foreach (string n in new[] { "campaign.json", "population.json" })
                if (File.Exists(F(c.Id, n))) File.Copy(F(c.Id, n), Path.Combine(d, n), true);
            List<string> all = Directory.GetDirectories(F(c.Id, "backups")).OrderBy(x => x).ToList();
            for (int i = 0; i < all.Count - BackupsKept; i++)
                try { Directory.Delete(all[i], true); } catch (Exception e) { Log("Couldn't remove old backup: " + e.Message); }
        }

        public List<int> BackupWeeks(string id)
        {
            string d = F(id, "backups");
            if (!Directory.Exists(d)) return new List<int>();
            return Directory.GetDirectories(d).Select(x => { int w; return int.TryParse(Path.GetFileName(x).Substring(5), out w) ? w : -1; }).Where(w => w > 0).OrderBy(w => w).ToList();
        }

        // Put a campaign back the way it was when week `week` started. History of later weeks is kept on disk
        // but no longer counted; it's overwritten as those weeks are played again.
        public void RestoreBackup(string id, int week)
        {
            string d = Path.Combine(F(id, "backups"), "week_" + week.ToString("D6", CultureInfo.InvariantCulture));
            foreach (string n in new[] { "campaign.json", "population.json" })
                if (File.Exists(Path.Combine(d, n))) Json.WriteFileAtomic(F(id, n), File.ReadAllText(Path.Combine(d, n)));
        }

        // ---- copy, delete, export, import ----
        public Campaign Duplicate(string id, string newName)
        {
            string nid = NewId();
            CopyDir(Dir(id), Dir(nid));
            Campaign c = LoadCampaign(nid);
            c.Id = nid; c.Name = newName; c.Profile = -1; c.Created = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            SaveCampaign(c);
            return c;
        }

        public void Delete(string id) { if (Directory.Exists(Dir(id))) Directory.Delete(Dir(id), true); }

        // One file with everything: campaign, baseline, population and the whole history.
        public string Export(string id)
        {
            Campaign c = LoadCampaign(id);
            JObj o = new JObj();
            o["Format"] = "YanSimEndlessExport"; o["Version"] = 1L;
            o["Campaign"] = c.ToJson();
            o["Baseline"] = LoadSchool(id, "baseline").ToJson();
            o["Population"] = LoadSchool(id, "population").ToJson();
            o["History"] = HistoryWeeks(id).Select(w => (object)ReadHistory(id, w)).Where(x => x != null).ToList();
            Directory.CreateDirectory(ExportsDir);
            string safe = new string(c.Name.Select(ch => Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch).ToArray());
            string f = Path.Combine(ExportsDir, safe + " - week " + c.ShownWeek + ".yendless");
            Json.WriteFileAtomic(f, Json.Write(o));
            return f;
        }

        public Campaign Import(string file)
        {
            JObj o = Json.ReadFile(file);
            if (o == null || o.Str("Format") != "YanSimEndlessExport") throw new FormatException("Not an Endless Mode export.");
            Campaign c = Campaign.FromJson(o.Obj("Campaign"));
            c.Id = NewId(); c.Profile = -1;
            c.Name = c.Name + " (imported)";
            Directory.CreateDirectory(Dir(c.Id));
            SaveSchool(c.Id, "baseline", School.FromJson(o.Obj("Baseline")));
            SaveSchool(c.Id, "population", School.FromJson(o.Obj("Population")));
            foreach (object h in o.Arr("History") ?? new List<object>()) if (h is JObj) WriteHistory(c.Id, (JObj)h);
            SaveCampaign(c);
            return c;
        }

        static void CopyDir(string from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (string f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
            foreach (string d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
        }

        // ---- settings presets ----
        public List<string> Presets() { return Directory.GetFiles(PresetsDir, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToList(); }
        public void SavePreset(string name, EndlessSettings s) { Json.WriteFileAtomic(Path.Combine(PresetsDir, name + ".json"), Json.Write(s.ToJson())); }
        public EndlessSettings LoadPreset(string name) { return EndlessSettings.FromJson(Json.ReadFile(Path.Combine(PresetsDir, name + ".json"))); }

        // ---- totals across every campaign ----
        public JObj Global()
        {
            try { string f = Path.Combine(Root, "global.json"); return File.Exists(f) ? Json.ReadFile(f) ?? new JObj() : new JObj(); } catch (Exception) { return new JObj(); }
        }
        public void SaveGlobal(JObj g) { Json.WriteFileAtomic(Path.Combine(Root, "global.json"), Json.Write(g)); }
    }
}
