using UnityEditor;
using UnityEngine;

// Extra assets for the Ice Nova: a streak texture and a copy of the shard mesh whose spike points down -Z.
// The Z-axis copy lets "Orient: Look At Position" lean each shard away from a point below the effect centre,
// which fans the crown outward without per-particle maths.
public static partial class IceVfxAssets
{
    public const string NovaDir = "Assets/VFX/Ice Nova";
    public const string Streak = NovaDir + "/Ice Streak.png";
    public const string ShardMeshZ = NovaDir + "/Ice Shard Z.asset";
    public const string BladeMesh = NovaDir + "/Ice Blade.asset";
    public const string BladeFrost = NovaDir + "/Ice Blade Frost.png";
    public const string FrostGround = NovaDir + "/Ice Frost Ground.png";

    public static string BuildNovaAssets()
    {
        if (!AssetDatabase.IsValidFolder(NovaDir))
            AssetDatabase.CreateFolder("Assets/VFX", "Ice Nova");

        WriteStreak();
        WriteBladeFrost();
        WriteFrostGround();
        BuildBladeMesh();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "nova assets built";
    }

    // A thin bright line, hottest at the bottom edge and fading toward the top, for floor streaks.
    private static void WriteStreak()
    {
        const int w = 64, h = 256;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (h - 1f);
            for (int x = 0; x < w; x++)
            {
                float d = (x - (w - 1) * 0.5f) / (w * 0.5f);
                float a = Mathf.Exp(-d * d * 30f) * Mathf.Pow(1f - v, 1.6f);
                float core = Mathf.Exp(-d * d * 220f) * (1f - v);
                px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a * 0.8f + core));
            }
        }

        Save(Streak, w, h, px, true);
    }

    private static void BuildShardMeshZ()
    {
        var source = AssetDatabase.LoadAssetAtPath<Mesh>(ShardMesh);
        var verts = source.vertices;
        for (int i = 0; i < verts.Length; i++)
            verts[i] = new Vector3(verts[i].x, verts[i].z, -verts[i].y);

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ShardMeshZ);
        bool created = mesh == null;
        if (created)
            mesh = new Mesh { name = "Ice Shard Z" };
        mesh.Clear();
        mesh.vertices = verts;
        mesh.uv = source.uv;
        mesh.triangles = source.triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (created)
            AssetDatabase.CreateAsset(mesh, ShardMeshZ);
        else
            EditorUtility.SetDirty(mesh);
    }

    // A wide, flat, jagged ice slab with a raised ridge: the crown blades of the Nova.
    private static void BuildBladeMesh()
    {
        var outline = new[]
        {
            new Vector2(-0.50f, 0.00f), new Vector2(-0.45f, 0.17f), new Vector2(-0.57f, 0.33f), new Vector2(-0.36f, 0.47f),
            new Vector2(-0.43f, 0.65f), new Vector2(-0.14f, 0.77f), new Vector2(0.10f, 1.00f), new Vector2(0.17f, 0.73f),
            new Vector2(0.38f, 0.62f), new Vector2(0.31f, 0.43f), new Vector2(0.56f, 0.29f), new Vector2(0.45f, 0.13f),
            new Vector2(0.50f, 0.00f),
        };
        var ridge = new Vector2(0.02f, 0.38f);
        const float thickness = 0.09f;
        var verts = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();
        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            int o = verts.Count;
            foreach (Vector3 v in new[] { a, b, c })
            {
                verts.Add(v);
                uvs.Add(new Vector2(v.x + 0.5f, v.y));
            }
            tris.AddRange(new[] { o, o + 1, o + 2 });
        }

        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
            Tri(new Vector3(ridge.x, ridge.y, thickness), new Vector3(a.x, a.y, 0f), new Vector3(b.x, b.y, 0f));
            Tri(new Vector3(ridge.x, ridge.y, -thickness), new Vector3(b.x, b.y, 0f), new Vector3(a.x, a.y, 0f));
        }

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(BladeMesh);
        bool created = mesh == null;
        if (created)
            mesh = new Mesh { name = "Ice Blade" };
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (created)
            AssetDatabase.CreateAsset(mesh, BladeMesh);
        else
            EditorUtility.SetDirty(mesh);
    }

    // Frosted ice: blue at the root, white toward the tip, with veining and a bright centre ridge.
    private static void WriteBladeFrost()
    {
        const int n = 256;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            float v = y / (n - 1f);
            for (int x = 0; x < n; x++)
            {
                float u = x / (n - 1f);
                float noise = Mathf.PerlinNoise(u * 7f + 3f, v * 9f + 11f);
                float fine = Mathf.PerlinNoise(u * 22f, v * 26f);
                float vein = Mathf.Pow(1f - Mathf.Abs(2f * Mathf.PerlinNoise(u * 5f + 40f, v * 6f) - 1f), 7f);
                float edge = Mathf.Abs(u - 0.5f) * 2f;
                float ridge = Mathf.Exp(-Mathf.Pow((u - 0.5f) * 7f, 2f));
                Color deep = new Color(0.22f, 0.5f, 0.95f), pale = new Color(0.78f, 0.92f, 1f);
                float whiten = Mathf.Clamp01(v * 0.9f + noise * 0.45f - 0.2f + fine * 0.15f);
                Color c = Color.Lerp(deep, pale, whiten);
                c = Color.Lerp(c, Color.white, Mathf.Clamp01(vein * 0.9f + ridge * 0.3f));
                c *= 1f - 0.32f * edge;
                px[y * n + x] = new Color(c.r, c.g, c.b, 1f);
            }
        }

        Save(BladeFrost, n, n, px, false);
    }

    // One round tile of frost: soft blue ice with dense white dendritic crystals and a soft edge, so many overlapping
    // tiles blend into one sheet. Tiles are scattered over the Nova radius and clipped one by one at the walls.
    private static void WriteFrostGround()
    {
        const int n = 256;
        var lines = new float[n * n];
        var rng = new System.Random(21);
        for (int i = 0; i < 130; i++)
        {
            float r = Mathf.Sqrt((float)rng.NextDouble()) * n * 0.5f;
            float t = (float)rng.NextDouble() * Mathf.PI * 2f;
            var start = new Vector2(n * 0.5f + Mathf.Cos(t) * r, n * 0.5f + Mathf.Sin(t) * r);
            Crack(lines, n, start, (float)rng.NextDouble() * Mathf.PI * 2f, 22f + 40f * (float)rng.NextDouble(), 1.2f, 1, rng);
        }

        var soft = Blur(lines, n, 2);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x - n * 0.5f) / (n * 0.5f), dy = (y - n * 0.5f) / (n * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float fall = 1f - Smooth(0.7f, 1f, d);
                float noise = Mathf.PerlinNoise(x * 0.06f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.2f, y * 0.2f) * 0.4f;
                float sheet = (0.42f + 0.28f * noise) * fall;
                float crystal = Mathf.Clamp01(lines[y * n + x] * 0.8f + soft[y * n + x] * 2.2f) * fall;
                float speck = Mathf.PerlinNoise(x * 0.5f, y * 0.5f) > 0.8f ? 0.5f * fall : 0f;
                float white = Mathf.Clamp01(crystal + speck);
                Color c = Color.Lerp(new Color(0.42f, 0.7f, 1f), Color.white, white);
                px[y * n + x] = new Color(c.r, c.g, c.b, Mathf.Clamp01(Mathf.Max(sheet, white)));
            }
        }

        Save(FrostGround, n, n, px, true);
    }

    // Hermite smoothstep (Mathf.SmoothStep is a lerp-style ease, not this).
    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
