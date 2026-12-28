// Yan Sim item tools for this Unity project.
// Adds a "Yan Sim" menu at the top of Unity:
//   Yan Sim > Make Test Item (Training Blade)   builds a simple example item out of cubes, so you can see how items are put together
//   Yan Sim > Build Item Bundles                 packs every item into a file the game can load, and copies it into the game
//   Yan Sim > Set Game Folder...                 tells this script where Yandere Simulator is installed
//
// How it works: every item is a "prefab" (a saved object) in Assets/Items. Each one is tagged with the
// asset bundle name "yansimitems". Building packs everything with that tag into one file, yansimitems,
// made with the same Unity version as the game (6000.2.8f1), so the game can open it.
using System.IO;
using UnityEditor;
using UnityEngine;

public static class YanSimItemBuilder
{
    const string BundleName = "yansimitems";
    const string GameFolderKey = "YanSim.GameFolder";
    const string DefaultGameFolder = @"C:\Users\kenye\Downloads\YandereSimLauncher\YandereSimulator";

    static string GameFolder
    {
        get { return EditorPrefs.GetString(GameFolderKey, DefaultGameFolder); }
        set { EditorPrefs.SetString(GameFolderKey, value); }
    }

    [MenuItem("Yan Sim/Build Item Bundles")]
    public static void Build()
    {
        string outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "ItemBundles");
        Directory.CreateDirectory(outDir);
        AssetBundleManifest m = BuildPipeline.BuildAssetBundles(outDir, BuildAssetBundleOptions.ChunkBasedCompression, BuildTarget.StandaloneWindows64);
        if (m == null) { EditorUtility.DisplayDialog("Yan Sim", "The build failed. Check the Console window for the reason.", "OK"); return; }

        string src = Path.Combine(outDir, BundleName);
        if (!File.Exists(src)) { EditorUtility.DisplayDialog("Yan Sim", "Nothing was built: no prefab is tagged \"" + BundleName + "\" yet.", "OK"); return; }

        string dest = Path.Combine(GameFolder, "BepInEx", "config", "CustomItems");
        string msg = "Built " + src + " (" + (new FileInfo(src).Length / 1024) + " KB).";
        if (Directory.Exists(Path.Combine(GameFolder, "BepInEx")))
        {
            Directory.CreateDirectory(dest);
            File.Copy(src, Path.Combine(dest, BundleName), true);
            msg += "\n\nCopied into the game:\n" + dest + "\n\nRestart Yandere Simulator to load it.";
        }
        else msg += "\n\nThe game folder wasn't found, so it wasn't copied. Use Yan Sim > Set Game Folder...";
        Debug.Log("[Yan Sim] " + msg);
        EditorUtility.DisplayDialog("Yan Sim", msg, "OK");
    }

    [MenuItem("Yan Sim/Set Game Folder...")]
    public static void SetGameFolder()
    {
        string f = EditorUtility.OpenFolderPanel("Select the YandereSimulator folder (the one with YandereSimulator.exe)", GameFolder, "");
        if (string.IsNullOrEmpty(f)) return;
        if (!File.Exists(Path.Combine(f, "YandereSimulator.exe"))) { EditorUtility.DisplayDialog("Yan Sim", "YandereSimulator.exe isn't in that folder.", "OK"); return; }
        GameFolder = f;
        Debug.Log("[Yan Sim] Game folder set to " + f);
    }

    [MenuItem("Yan Sim/Make Test Item (Training Blade)")]
    public static void MakeTestItem()
    {
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Items"));

        Material gold = MakeMaterial("Assets/Items/Gold.mat", new Color(1f, 0.78f, 0.2f), 1f, 0.8f);
        Material dark = MakeMaterial("Assets/Items/DarkGrip.mat", new Color(0.12f, 0.1f, 0.14f), 0f, 0.3f);

        // An item is just an object with parts. Sizes are in metres: this blade is about 30 cm long.
        GameObject root = new GameObject("TrainingBlade");
        Part(root, "Grip",  new Vector3(0f, 0f, 0f),      new Vector3(0.03f, 0.03f, 0.11f), dark);
        Part(root, "Guard", new Vector3(0f, 0f, 0.06f),   new Vector3(0.09f, 0.02f, 0.015f), gold);
        Part(root, "Blade", new Vector3(0f, 0f, 0.155f),  new Vector3(0.035f, 0.006f, 0.18f), gold);

        string path = "Assets/Items/TrainingBlade.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        AssetImporter.GetAtPath(path).assetBundleName = BundleName;
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log("[Yan Sim] Made " + path + " and tagged it \"" + BundleName + "\".");
    }

    static void Part(GameObject root, string name, Vector3 pos, Vector3 size, Material mat)
    {
        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        p.name = name;
        Object.DestroyImmediate(p.GetComponent<Collider>());   // the game's own weapon keeps its collider; parts don't need one
        p.transform.SetParent(root.transform, false);
        p.transform.localPosition = pos;
        p.transform.localScale = size;
        p.GetComponent<MeshRenderer>().sharedMaterial = mat;
    }

    static Material MakeMaterial(string path, Color c, float metallic, float smooth)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Glossiness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }
}
