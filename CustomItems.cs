// Custom items, part 1: custom looks for the game's weapons, made in Unity.
//
// The Unity project (YanSimItems) builds one file, "yansimitems", and copies it into
// BepInEx\config\CustomItems. This loads it once, then puts the chosen prefab onto matching weapons
// in every scene, without changing anything about how the weapon works:
//  - the weapon keeps its own script, collider, name, ID and behaviour;
//  - only its picture changes: its mesh is swapped for an empty one (so the game can still turn its
//    renderer on and off as usual) and the prefab is attached in its place, following that renderer;
//  - if the file, the prefab or the settings are missing or broken, the weapon keeps its normal look.
//
// What goes where is set in BepInEx\config\CustomItems\items.json (made with an example the first time).
// The names of the weapons in the current scene are written to weapons.txt next to it.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;
using YanSimModMenu.Endless;

namespace YanSimModMenu
{
    public class CustomItems
    {
        public class Look
        {
            public string Id = "", Prefab = "", Replaces = "";
            public bool Fit = true, Enabled = true;
            public Vector3 Offset = Vector3.zero, Rotation = Vector3.zero;
            public float Scale = 1f;
            public HashSet<string> Abilities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public bool Has(string a) { return Abilities.Contains(a); }
        }

        class Applied
        {
            public WeaponScript Weapon;
            public Renderer Original;
            public Mesh OriginalMesh;
            public GameObject Visual;
            public Renderer[] VisualRenderers;
            public Look Look;
            public float CleanAt = -1f;
        }

        readonly ManualLogSource log;
        readonly string dir;
        AssetBundle bundle;
        readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
        readonly List<Look> looks = new List<Look>();
        readonly List<Applied> applied = new List<Applied>();
        readonly HashSet<WeaponScript> done = new HashSet<WeaponScript>();
        Mesh empty;
        float scanAt;
        public string Status = "";

        public static CustomItems Create(ManualLogSource log)
        {
            try { return new CustomItems(log); }
            catch (Exception e) { log.LogError("Custom items couldn't start: " + e); return null; }
        }

        CustomItems(ManualLogSource log)
        {
            this.log = log;
            dir = Path.Combine(Paths.ConfigPath, "CustomItems");
            Directory.CreateDirectory(dir);
            LoadSettings();
            LoadBundle();
            SceneManager.sceneLoaded += (s, m) => { scanAt = Time.unscaledTime + 1f; done.RemoveWhere(w => w == null); };
        }

        // ---------------- settings ----------------
        string SettingsPath { get { return Path.Combine(dir, "items.json"); } }

        const string Example = @"{
  ""_help"": ""Each entry puts a prefab from your Unity project onto every weapon whose name matches 'replaces'. The weapon still works exactly the same; only its look changes. See weapons.txt for the names of the weapons in the scene you were last in. fit = size and turn the prefab to match the original automatically. offset (metres), rotation (degrees) and scale adjust it after that. enabled = false turns an entry off. abilities: self_clean (the weapon wipes itself clean 2 seconds after it gets bloody), no_blood_on_you (Yandere-chan stays clean while holding it)."",
  ""items"": [
    {
      ""id"": ""training_blade"",
      ""prefab"": ""TrainingBlade"",
      ""replaces"": ""Knife"",
      ""enabled"": true,
      ""fit"": true,
      ""offset"": [0, 0, 0],
      ""rotation"": [0, 0, 0],
      ""scale"": 1,
      ""abilities"": [""self_clean"", ""no_blood_on_you""]
    }
  ]
}
";

        public void LoadSettings()
        {
            looks.Clear();
            try
            {
                if (!File.Exists(SettingsPath)) File.WriteAllText(SettingsPath, Example);
                JObj root = Json.Parse(File.ReadAllText(SettingsPath)) as JObj;
                List<object> items = root != null ? root["items"] as List<object> : null;
                if (items == null) { Status = "items.json has no \"items\" list."; log.LogWarning("[Items] " + Status); return; }
                foreach (object o in items)
                {
                    JObj j = o as JObj;
                    if (j == null) continue;
                    Look l = new Look
                    {
                        Id = j.Str("id"), Prefab = j.Str("prefab"), Replaces = j.Str("replaces"),
                        Fit = !j.Has("fit") || j.Bool("fit"),
                        Enabled = !j.Has("enabled") || j.Bool("enabled"),
                        Offset = Vec(j["offset"]), Rotation = Vec(j["rotation"]),
                        Scale = j.Has("scale") ? (float)j.Num("scale") : 1f,
                    };
                    List<object> ab = j["abilities"] as List<object>;
                    if (ab != null) foreach (object x in ab) if (x is string) l.Abilities.Add(((string)x).Trim());
                    if (l.Scale <= 0f || float.IsNaN(l.Scale) || l.Scale > 100f) { log.LogWarning("[Items] " + l.Id + ": scale must be between 0 and 100; using 1."); l.Scale = 1f; }
                    if (l.Prefab.Length == 0 || l.Replaces.Length == 0) { log.LogWarning("[Items] An entry is missing \"prefab\" or \"replaces\"; skipped."); continue; }
                    looks.Add(l);
                }
                log.LogInfo("[Items] " + looks.Count + " item look(s) in items.json.");
            }
            catch (Exception e)
            {
                Status = "items.json couldn't be read (" + e.Message + "). Weapons keep their normal look.";
                log.LogWarning("[Items] " + Status);
                looks.Clear();
            }
        }

        static Vector3 Vec(object o)
        {
            List<object> a = o as List<object>;
            if (a == null || a.Count < 3) return Vector3.zero;
            float[] v = new float[3];
            for (int i = 0; i < 3; i++) { try { v[i] = Convert.ToSingle(a[i]); } catch (Exception) { v[i] = 0f; } }
            return new Vector3(v[0], v[1], v[2]);
        }

        // ---------------- bundle ----------------
        void LoadBundle()
        {
            string path = Path.Combine(dir, "yansimitems");
            if (!File.Exists(path)) { Status = "No yansimitems file yet (build it in Unity: Yan Sim > Build Item Bundles)."; log.LogInfo("[Items] " + Status); return; }
            bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null) { Status = "yansimitems couldn't be opened. Was it built with Unity 6000.2.8f1?"; log.LogWarning("[Items] " + Status); return; }
            foreach (GameObject g in bundle.LoadAllAssets<GameObject>()) prefabs[g.name] = g;
            Status = "Loaded " + prefabs.Count + " item(s): " + string.Join(", ", prefabs.Keys.ToArray());
            log.LogInfo("[Items] " + Status);
        }

        // ---------------- applying ----------------
        public void Update()
        {
            // keep each new look shown exactly when the game shows the original
            for (int i = applied.Count - 1; i >= 0; i--)
            {
                Applied a = applied[i];
                if (a.Weapon == null || a.Visual == null || a.Original == null) { if (a.Visual != null) UnityEngine.Object.Destroy(a.Visual); applied.RemoveAt(i); continue; }
                bool on = a.Original.enabled;
                for (int r = 0; r < a.VisualRenderers.Length; r++)
                    if (a.VisualRenderers[r] != null && a.VisualRenderers[r].enabled != on) a.VisualRenderers[r].enabled = on;
            }
            UpdateAbilities();
            if (Time.unscaledTime < scanAt || looks.Count == 0 || prefabs.Count == 0) return;
            scanAt = Time.unscaledTime + 10f;   // weapons brought from home etc. appear later
            Scan();
        }

        // ---------------- abilities ----------------
        YandereScript yan;
        float yanSearchAt, keptBlood = -1f;

        void UpdateAbilities()
        {
            foreach (Applied a in applied)
            {
                if (a.Weapon == null || !a.Look.Has("self_clean")) continue;
                WeaponScript w = a.Weapon;
                bool dirty = w.Bloody || (w.Blood != null && w.Blood.enabled);
                if (!dirty) { a.CleanAt = -1f; continue; }
                if (a.CleanAt < 0f) { a.CleanAt = Time.time + 2f; continue; }
                if (Time.time < a.CleanAt) continue;
                a.CleanAt = -1f;
                // same steps as washing it at a sink (fingerprints are left alone)
                if (w.Blood != null) w.Blood.enabled = false;
                w.Evidence = false;
                w.Bloody = false;
                w.RemoveBlood();
                w.SuspicionCheck();
                log.LogInfo("[Items] " + w.name + " cleaned itself.");
            }

            if (yan == null && Time.unscaledTime >= yanSearchAt)
            {
                yanSearchAt = Time.unscaledTime + 3f;
                yan = UnityEngine.Object.FindObjectOfType<YandereScript>();
                keptBlood = -1f;
            }
            if (yan == null) return;
            WeaponScript held = null;
            try { held = yan.EquippedWeapon; } catch (Exception) { }   // the getter can throw while the scene is still setting up
            bool keepClean = false;
            if (held != null)
                foreach (Applied a in applied)
                    if (a.Weapon == held && a.Look.Has("no_blood_on_you")) { keepClean = true; break; }
            float b = yan.Bloodiness;
            if (!keepClean || keptBlood < 0f) { keptBlood = b; return; }
            if (b > keptBlood) yan.Bloodiness = keptBlood;   // blood from this weapon's kills never lands on her
            else keptBlood = b;                               // washing up while holding it still works
        }

        void Scan()
        {
            WeaponScript[] all = UnityEngine.Object.FindObjectsByType<WeaponScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            WriteWeaponList(all);
            int n = 0;
            foreach (WeaponScript w in all)
            {
                if (w == null || done.Contains(w)) continue;
                done.Add(w);
                Look l = looks.FirstOrDefault(x => x.Enabled && Matches(w, x.Replaces));
                if (l == null) continue;
                GameObject prefab;
                if (!prefabs.TryGetValue(l.Prefab, out prefab)) { log.LogWarning("[Items] " + l.Id + ": no prefab called " + l.Prefab + " in yansimitems."); continue; }
                try { if (Apply(w, l, prefab)) n++; }
                catch (Exception e) { log.LogWarning("[Items] " + l.Id + " on " + w.name + ": " + e.Message + " (kept its normal look)"); }
            }
            if (n > 0) log.LogInfo("[Items] Gave " + n + " weapon(s) a custom look in " + SceneManager.GetActiveScene().name + ".");
        }

        static bool Matches(WeaponScript w, string key)
        {
            int id;
            if (int.TryParse(key, out id)) return w.WeaponID == id;
            return string.Equals(w.Name, key, StringComparison.OrdinalIgnoreCase) || string.Equals(w.name, key, StringComparison.OrdinalIgnoreCase);
        }

        bool Apply(WeaponScript w, Look l, GameObject prefab)
        {
            Renderer orig = w.MyRenderer;
            MeshFilter mf = w.MyMeshFilter != null ? w.MyMeshFilter : (orig != null ? orig.GetComponent<MeshFilter>() : null);
            if (orig == null || mf == null || mf.sharedMesh == null) { log.LogInfo("[Items] " + w.name + " has no simple mesh to replace; skipped."); return false; }

            Bounds ob = mf.sharedMesh.bounds;   // in the original renderer's own space
            GameObject vis = UnityEngine.Object.Instantiate(prefab);
            vis.name = "CustomLook_" + l.Id;
            foreach (Collider c in vis.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
            vis.transform.SetParent(mf.transform, false);

            Quaternion rot = Quaternion.identity;
            float scale = 1f;
            if (l.Fit)
            {
                Bounds pb = LocalBounds(vis);
                int oa = Longest(ob.size), pa = Longest(pb.size);
                rot = Quaternion.FromToRotation(Axis(pa), Axis(oa));   // lay the prefab's long side along the weapon's long side
                float pl = pb.size[pa], ol = ob.size[oa];
                if (pl > 1e-5f) scale = ol / pl;
                // centre the prefab on the original
                Vector3 pc = rot * (pb.center * scale);
                vis.transform.localPosition = ob.center - pc;
            }
            vis.transform.localRotation = rot * Quaternion.Euler(l.Rotation);
            vis.transform.localScale = Vector3.one * scale * l.Scale;
            vis.transform.localPosition += l.Offset;
            int layer = mf.gameObject.layer;
            foreach (Transform t in vis.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;

            if (empty == null) { empty = new Mesh(); empty.name = "CustomItemHidden"; }
            Applied a = new Applied { Look = l, Weapon = w, Original = orig, OriginalMesh = mf.sharedMesh, Visual = vis, VisualRenderers = vis.GetComponentsInChildren<Renderer>(true) };
            mf.sharedMesh = empty;
            applied.Add(a);
            return true;
        }

        static Bounds LocalBounds(GameObject root)
        {
            bool any = false;
            Bounds b = new Bounds();
            Matrix4x4 toRoot = root.transform.worldToLocalMatrix;
            foreach (MeshFilter f in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (f.sharedMesh == null) continue;
                Bounds mb = f.sharedMesh.bounds;
                Matrix4x4 m = toRoot * f.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        static int Longest(Vector3 v) { return v.x >= v.y && v.x >= v.z ? 0 : (v.y >= v.z ? 1 : 2); }
        static Vector3 Axis(int i) { return i == 0 ? Vector3.right : i == 1 ? Vector3.up : Vector3.forward; }

        // Put every weapon back to its own look (used by "Reload").
        public void RemoveAll()
        {
            foreach (Applied a in applied)
            {
                try
                {
                    if (a.Weapon != null)
                    {
                        MeshFilter mf = a.Weapon.MyMeshFilter != null ? a.Weapon.MyMeshFilter : (a.Original != null ? a.Original.GetComponent<MeshFilter>() : null);
                        if (mf != null) mf.sharedMesh = a.OriginalMesh;
                    }
                    if (a.Visual != null) UnityEngine.Object.Destroy(a.Visual);
                }
                catch (Exception) { }
            }
            applied.Clear();
            done.Clear();
        }

        public void Reload()
        {
            RemoveAll();
            if (bundle != null) { bundle.Unload(false); bundle = null; }
            prefabs.Clear();
            LoadSettings();
            LoadBundle();
            scanAt = 0f;
        }

        public int AppliedCount { get { return applied.Count; } }

        string lastList = "";
        void WriteWeaponList(WeaponScript[] all)
        {
            try
            {
                var names = all.Where(w => w != null).Select(w => w.WeaponID + "\t" + w.Name + "\t(" + w.name + ")").Distinct().OrderBy(s => s).ToArray();
                string text = "Weapons in " + SceneManager.GetActiveScene().name + " (WeaponID, Name, object name). Use the ID or Name in items.json \"replaces\".\r\n" + string.Join("\r\n", names) + "\r\n";
                if (text == lastList) return;
                lastList = text;
                File.WriteAllText(Path.Combine(dir, "weapons.txt"), text);
            }
            catch (Exception) { }
        }
    }
}
