// Yan Sim > Make Smooth Training Blade
// Builds the Training Blade from smooth, curved shapes made in code (no cubes):
//   a tapered blade with a sharpened edge and a curved tip, a rounded bolster,
//   a shaped handle with a rounded end, and three rivets.
// It keeps your Gold and DarkGrip materials as you set them, and replaces Assets/Items/TrainingBlade.prefab.
// Then use Yan Sim > Build Item Bundles and press "Reload items" in the game's mod menu (Weapons tab).
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class YanSimSmoothBlade
{
    const string BundleName = "yansimitems";
    const string MeshDir = "Assets/Items/Meshes";

    [MenuItem("Yan Sim/Make Smooth Training Blade")]
    public static void Make()
    {
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Items/Meshes"));
        Material gold = Mat("Assets/Items/Gold.mat", new Color(1f, 0.78f, 0.2f), 0.3f, 0.75f);
        Material dark = Mat("Assets/Items/DarkGrip.mat", new Color(0.12f, 0.1f, 0.14f), 0f, 0.3f);

        GameObject root = new GameObject("TrainingBlade");
        Add(root, "Blade", Save(Blade(), "Blade"), gold);
        Add(root, "Bolster", Save(Bolster(), "Bolster"), gold);
        Add(root, "Handle", Save(Handle(), "Handle"), dark);
        Add(root, "Rivets", Save(Rivets(), "Rivets"), gold);

        string path = "Assets/Items/TrainingBlade.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        AssetImporter.GetAtPath(path).assetBundleName = BundleName;
        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log("[Yan Sim] Made the smooth Training Blade (" + path + ").");
    }

    // ---------- parts (metres; the knife points along +Z, blade width along X, thickness along Y) ----------

    static Mesh Blade()
    {
        const int N = 48, K = 10;                     // rows along the blade, columns from spine to edge
        const float z0 = 0.068f, L = 0.185f, W = 0.0185f, xTip = -0.003f, T = 0.0055f;
        var v = new List<Vector3>(); var tri = new List<int>();
        int[,] top = new int[N + 1, K + 1], bot = new int[N + 1, K + 1];
        float[] zs = new float[N + 1], xs = new float[N + 1], xe = new float[N + 1], th = new float[N + 1];
        for (int i = 0; i <= N; i++)
        {
            float t = i / (float)N;
            zs[i] = z0 + t * L;
            // spine: straight, then drops toward the tip
            xs[i] = t < 0.7f ? 0.0125f : Mathf.Lerp(0.0125f, xTip, Sq((t - 0.7f) / 0.3f));
            // edge: straight, then a rounded belly up to the tip
            float b = t < 0.45f ? 0f : (t - 0.45f) / 0.55f;
            xe[i] = Mathf.Lerp(-W, xTip, 1f - Mathf.Sqrt(Mathf.Max(0f, 1f - b * b)));
            // a little rounding at the heel
            if (t < 0.04f) xe[i] = Mathf.Lerp(-W * 0.8f, -W, Mathf.Sin(t / 0.04f * Mathf.PI * 0.5f));
            th[i] = T * (1f - 0.65f * t * t);          // thinner toward the tip
        }
        for (int i = 0; i <= N; i++)
            for (int j = 0; j <= K; j++)
            {
                float u = j / (float)K;
                float x = Mathf.Lerp(xs[i], xe[i], u);
                float h = th[i] * 0.5f * (u < 0.45f ? 1f : Mathf.Max(0.05f, 1f - (u - 0.45f) / 0.55f));   // flat, then the sharpened bevel
                top[i, j] = v.Count; v.Add(new Vector3(x, h, zs[i]));
                bot[i, j] = v.Count; v.Add(new Vector3(x, -h, zs[i]));
            }
        for (int i = 0; i < N; i++)
            for (int j = 0; j < K; j++)
            {
                Quad(v, tri, top[i, j], top[i, j + 1], top[i + 1, j + 1], top[i + 1, j], Vector3.up);
                Quad(v, tri, bot[i, j], bot[i, j + 1], bot[i + 1, j + 1], bot[i + 1, j], Vector3.down);
            }
        // the flat spine (own vertices, so it has a crisp edge)
        int[] st = new int[N + 1], sb = new int[N + 1];
        for (int i = 0; i <= N; i++)
        {
            st[i] = v.Count; v.Add(v[top[i, 0]]);
            sb[i] = v.Count; v.Add(v[bot[i, 0]]);
        }
        for (int i = 0; i < N; i++) Quad(v, tri, st[i], sb[i], sb[i + 1], st[i + 1], Vector3.right);
        // the back end of the blade (hidden in the bolster, closed anyway)
        int c = v.Count; v.Add(new Vector3((xs[0] + xe[0]) * 0.5f, 0f, zs[0]));
        var ring = new List<int>();
        for (int j = 0; j <= K; j++) { ring.Add(v.Count); v.Add(v[top[0, j]]); }
        for (int j = K; j >= 0; j--) { ring.Add(v.Count); v.Add(v[bot[0, j]]); }
        for (int k = 0; k < ring.Count; k++) Tri(v, tri, c, ring[k], ring[(k + 1) % ring.Count], Vector3.back);
        return Build(v, tri, null);
    }

    static Mesh Bolster()
    {
        float[] z = { 0.054f, 0.056f, 0.060f, 0.065f, 0.069f, 0.071f };
        float[] s = { 0.80f, 0.97f, 1.00f, 0.98f, 0.88f, 0.70f };
        return Loft(z, s, 0.0195f, 0.0095f, 3.2f, 40, true, true);
    }

    static Mesh Handle()
    {
        var z = new List<float>(); var s = new List<float>();
        const float a = -0.062f, b = 0.056f;
        int n = 26;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float sc = 1f + 0.07f * Mathf.Sin(Mathf.PI * t) - 0.05f * t;      // slight swell in the middle
            if (t < 0.12f) sc *= Mathf.Sqrt(1f - Sq(1f - t / 0.12f)) * 0.75f + 0.25f;   // rounded end
            z.Add(Mathf.Lerp(a, b, t)); s.Add(sc);
        }
        return Loft(z.ToArray(), s.ToArray(), 0.0145f, 0.0100f, 2.6f, 40, true, true);
    }

    static Mesh Rivets()
    {
        var parts = new List<CombineInstance>();
        Mesh one = Loft(new[] { -0.0108f, -0.0104f, 0.0104f, 0.0108f }, new[] { 0.75f, 1f, 1f, 0.75f }, 0.0026f, 0.0026f, 2f, 20, true, true);
        foreach (float rz in new[] { -0.036f, -0.008f, 0.020f })
            parts.Add(new CombineInstance { mesh = one, transform = Matrix4x4.TRS(new Vector3(0.002f, 0f, rz), Quaternion.Euler(90f, 0f, 0f), Vector3.one) });
        Mesh m = new Mesh(); m.name = "Rivets";
        m.CombineMeshes(parts.ToArray(), true, true);
        m.RecalculateBounds(); m.RecalculateTangents();
        Object.DestroyImmediate(one);
        return m;
    }

    // ---------- helpers ----------

    // A tube along Z through rings z[i], each a rounded rectangle (superellipse, exponent p: 2 = oval,
    // higher = boxier) of half-size (rx, ry) * s[i]. Ends closed with flat caps.
    static Mesh Loft(float[] z, float[] s, float rx, float ry, float p, int seg, bool capStart, bool capEnd)
    {
        var v = new List<Vector3>(); var tri = new List<int>();
        int n = z.Length, w = seg + 1;
        for (int i = 0; i < n; i++)
            for (int j = 0; j <= seg; j++)
            {
                float ang = j / (float)seg * Mathf.PI * 2f, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                float x = rx * s[i] * Mathf.Sign(cs) * Mathf.Pow(Mathf.Abs(cs), 2f / p);
                float y = ry * s[i] * Mathf.Sign(sn) * Mathf.Pow(Mathf.Abs(sn), 2f / p);
                v.Add(new Vector3(x, y, z[i]));
            }
        for (int i = 0; i < n - 1; i++)
            for (int j = 0; j < seg; j++)
            {
                int a = i * w + j;
                Vector3 mid = (v[a] + v[a + w + 1]) * 0.5f;
                Quad(v, tri, a, a + 1, a + w + 1, a + w, new Vector3(mid.x, mid.y, 0f));
            }
        int sideCount = v.Count;
        if (capStart) Cap(v, tri, 0, seg, z[0], Vector3.back);
        if (capEnd) Cap(v, tri, (n - 1) * w, seg, z[n - 1], Vector3.forward);
        return Build(v, tri, new[] { w, n, sideCount });
    }

    static void Cap(List<Vector3> v, List<int> tri, int start, int seg, float z, Vector3 outward)
    {
        int c = v.Count; v.Add(new Vector3(0f, 0f, z));
        int first = v.Count;
        for (int j = 0; j <= seg; j++) v.Add(v[start + j]);
        for (int j = 0; j < seg; j++) Tri(v, tri, c, first + j, first + j + 1, outward);
    }

    static void Quad(List<Vector3> v, List<int> tri, int a, int b, int c, int d, Vector3 outward)
    {
        Tri(v, tri, a, b, c, outward);
        Tri(v, tri, a, c, d, outward);
    }

    // Adds a triangle facing the given outward direction (swaps the winding if needed).
    static void Tri(List<Vector3> v, List<int> tri, int a, int b, int c, Vector3 outward)
    {
        Vector3 nrm = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
        if (Vector3.Dot(nrm, outward) < 0f) { int t = b; b = c; c = t; }
        tri.Add(a); tri.Add(b); tri.Add(c);
    }

    // loftInfo = { ring width, ring count, side vertex count }: smooths the seam where each ring closes.
    static Mesh Build(List<Vector3> v, List<int> tri, int[] loftInfo)
    {
        Mesh m = new Mesh();
        m.SetVertices(v);
        m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        if (loftInfo != null)
        {
            Vector3[] nr = m.normals;
            int w = loftInfo[0], n = loftInfo[1];
            for (int i = 0; i < n; i++)
            {
                int a = i * w, b = i * w + w - 1;
                Vector3 avg = (nr[a] + nr[b]).normalized;
                nr[a] = avg; nr[b] = avg;
            }
            m.normals = nr;
        }
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }

    static Mesh Save(Mesh m, string name)
    {
        string path = MeshDir + "/TrainingBlade_" + name + ".asset";
        m.name = "TrainingBlade_" + name;
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void Add(GameObject root, string name, Mesh mesh, Material mat)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(root.transform, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = mat;
    }

    // Uses your material if it's there (keeps your colour/metallic settings); makes it only if missing.
    static Material Mat(string path, Color c, float metallic, float smooth)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Standard"));
        m.color = c; m.SetFloat("_Metallic", metallic); m.SetFloat("_Glossiness", smooth);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static float Sq(float x) { return x * x; }
}
