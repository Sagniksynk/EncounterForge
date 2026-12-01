using System.IO;
using UnityEditor;
using UnityEngine;

// Generates the procedural textures and the shard mesh used by the Ice Spikes VFX Graphs.
public static partial class IceVfxAssets
{
    public const string Dir = "Assets/VFX/Ice Spikes";
    public const string ShardGradient = Dir + "/Ice Shard Gradient.png";
    public const string Cracks = Dir + "/Ice Cracks.png";
    public const string Snowflake = Dir + "/Ice Snowflake.png";
    public const string Glow = Dir + "/Ice Glow.png";
    public const string ShardMesh = Dir + "/Ice Shard.asset";

    public static string BuildAll()
    {
        if (!AssetDatabase.IsValidFolder(Dir))
            AssetDatabase.CreateFolder("Assets/VFX", "Ice Spikes");

        WriteShardGradient();
        WriteCracks();
        WriteSnowflake();
        WriteGlow();
        BuildShardMesh();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "assets built";
    }

    private static void WriteShardGradient()
    {
        const int w = 64, h = 256;
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = y / (h - 1f);
            Color baseColor = new Color(0.10f, 0.42f, 0.95f);
            Color mid = new Color(0.55f, 0.82f, 1f);
            Color tip = Color.white;
            Color c = v < 0.32f ? Color.Lerp(baseColor, mid, Mathf.SmoothStep(0f, 1f, v / 0.32f))
                                : Color.Lerp(mid, tip, Mathf.SmoothStep(0f, 1f, (v - 0.32f) / 0.40f));
            for (int x = 0; x < w; x++)
            {
                float u = x / (w - 1f);
                float edge = Mathf.Abs(2f * u - 1f);
                float facet = 0.70f + 0.30f * (1f - Mathf.Pow(edge, 1.6f));
                float streak = 0.92f + 0.08f * Mathf.Sin(u * 40f + v * 9f);
                float rim = edge > 0.92f ? 1.25f : 1f;
                float s = facet * streak * rim;
                px[y * w + x] = new Color(Mathf.Clamp01(c.r * s), Mathf.Clamp01(c.g * s), Mathf.Clamp01(c.b * s), 1f);
            }
        }
        Save(ShardGradient, w, h, px, false);
    }

    private static void WriteCracks()
    {
        const int n = 512;
        var core = new float[n * n];
        var rng = new System.Random(7);
        int arms = 8;
        for (int i = 0; i < arms; i++)
        {
            float angle = (i / (float)arms) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.5f;
            Crack(core, n, new Vector2(n * 0.5f, n * 0.5f), angle, n * (0.32f + 0.12f * (float)rng.NextDouble()), 4.4f, 0, rng);
        }
        Stamp(core, n, n * 0.5f, n * 0.5f, 22f, 1f);
        var blur = Blur(Blur(core, n, 7), n, 7);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x - n * 0.5f) / (n * 0.5f), dy = (y - n * 0.5f) / (n * 0.5f);
                float fall = 1f - Mathf.SmoothStep(0.72f, 1f, Mathf.Sqrt(dx * dx + dy * dy));
                float a = Mathf.Clamp01((core[y * n + x] * 1.3f + blur[y * n + x] * 3.2f) * fall);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        }
        Save(Cracks, n, n, px, true);
    }

    private static void Crack(float[] b, int n, Vector2 p, float angle, float length, float width, int depth, System.Random rng)
    {
        const float step = 9f;
        int segments = Mathf.Max(1, Mathf.CeilToInt(length / step));
        for (int s = 0; s < segments; s++)
        {
            angle += ((float)rng.NextDouble() - 0.5f) * 0.95f;
            Vector2 next = p + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * step;
            Line(b, n, p, next, width, 1f);
            if (depth < 3 && rng.NextDouble() < 0.22)
            {
                float side = rng.NextDouble() < 0.5 ? -1f : 1f;
                Crack(b, n, next, angle + side * (0.55f + (float)rng.NextDouble() * 0.7f), length * 0.5f * (1f - s / (float)segments), width * 0.72f, depth + 1, rng);
            }
            p = next;
            width *= 0.975f;
        }
    }

    private static void WriteSnowflake()
    {
        const int n = 256;
        var core = new float[n * n];
        Vector2 c = new Vector2(n * 0.5f, n * 0.5f);
        float radius = n * 0.44f;
        for (int k = 0; k < 6; k++)
        {
            float a = k * Mathf.PI / 3f + Mathf.PI / 6f;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Line(core, n, c, c + dir * radius, 3.2f, 1f);
            foreach (float t in new[] { 0.38f, 0.60f, 0.80f })
            {
                Vector2 origin = c + dir * radius * t;
                float len = radius * 0.30f * (1.05f - t * 0.7f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float ba = a + s * Mathf.PI / 3f;
                    Line(core, n, origin, origin + new Vector2(Mathf.Cos(ba), Mathf.Sin(ba)) * len, 2.2f, 0.95f);
                }
            }
        }
        for (int k = 0; k < 6; k++)
        {
            float a0 = k * Mathf.PI / 3f, a1 = (k + 1) * Mathf.PI / 3f;
            float r = radius * 0.22f;
            Line(core, n, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, 2.4f, 1f);
        }
        Stamp(core, n, c.x, c.y, 9f, 1f);
        var blur = Blur(Blur(core, n, 5), n, 5);
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float a = Mathf.Clamp01(core[y * n + x] + blur[y * n + x] * 1.6f);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        }
        Save(Snowflake, n, n, px, true);
    }

    private static void WriteGlow()
    {
        const int n = 128;
        var px = new Color[n * n];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x - n * 0.5f) / (n * 0.5f), dy = (y - n * 0.5f) / (n * 0.5f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(Mathf.Exp(-d * d * 5f) * 1.15f - 0.02f) * (1f - Mathf.SmoothStep(0.85f, 1f, d));
                float hot = Mathf.Exp(-d * d * 28f);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a + hot));
            }
        }
        Save(Glow, n, n, px, true);
    }

    private static void BuildShardMesh()
    {
        const int sides = 6;
        var rings = new[] { (y: 0f, r: 0.5f), (y: 0.52f, r: 0.27f) };
        var tip = new Vector3(0.04f, 1f, 0.02f);
        var verts = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();
        Vector3 Ring(int ring, int i)
        {
            float a = (i % sides) / (float)sides * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(a) * rings[ring].r, rings[ring].y, Mathf.Sin(a) * rings[ring].r);
        }

        for (int i = 0; i < sides; i++)
        {
            int o = verts.Count;
            verts.Add(Ring(0, i)); uvs.Add(new Vector2(0f, 0f));
            verts.Add(Ring(0, i + 1)); uvs.Add(new Vector2(1f, 0f));
            verts.Add(Ring(1, i)); uvs.Add(new Vector2(0f, 0.52f));
            verts.Add(Ring(1, i + 1)); uvs.Add(new Vector2(1f, 0.52f));
            tris.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3 });

            int t = verts.Count;
            verts.Add(Ring(1, i)); uvs.Add(new Vector2(0f, 0.52f));
            verts.Add(Ring(1, i + 1)); uvs.Add(new Vector2(1f, 0.52f));
            verts.Add(tip); uvs.Add(new Vector2(0.5f, 1f));
            tris.AddRange(new[] { t, t + 2, t + 1 });
        }

        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ShardMesh);
        bool created = mesh == null;
        if (created)
            mesh = new Mesh { name = "Ice Shard" };
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (created)
            AssetDatabase.CreateAsset(mesh, ShardMesh);
        else
            EditorUtility.SetDirty(mesh);
    }

    private static void Save(string path, int w, int h, Color[] pixels, bool alpha)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(pixels);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = alpha;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.sRGBTexture = true;
        importer.SaveAndReimport();
    }

    private static void Stamp(float[] b, int n, float x, float y, float r, float amp)
    {
        int x0 = Mathf.Max(0, (int)(x - r - 1)), x1 = Mathf.Min(n - 1, (int)(x + r + 1));
        int y0 = Mathf.Max(0, (int)(y - r - 1)), y1 = Mathf.Min(n - 1, (int)(y + r + 1));
        for (int py = y0; py <= y1; py++)
        {
            for (int px = x0; px <= x1; px++)
            {
                float d = Mathf.Sqrt((px - x) * (px - x) + (py - y) * (py - y));
                float w = Mathf.Clamp01(1f - d / r);
                w = w * w * (3f - 2f * w) * amp;
                if (w > b[py * n + px])
                    b[py * n + px] = w;
            }
        }
    }

    private static void Line(float[] b, int n, Vector2 a, Vector2 c, float width, float amp)
    {
        float len = Vector2.Distance(a, c);
        int steps = Mathf.Max(1, Mathf.CeilToInt(len));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(a, c, i / (float)steps);
            Stamp(b, n, p.x, p.y, width, amp);
        }
    }

    private static float[] Blur(float[] src, int n, int radius)
    {
        var tmp = new float[src.Length];
        var dst = new float[src.Length];
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float sum = 0f;
                int count = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int xx = x + k;
                    if (xx < 0 || xx >= n) continue;
                    sum += src[y * n + xx];
                    count++;
                }
                tmp[y * n + x] = sum / count;
            }
        }
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float sum = 0f;
                int count = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int yy = y + k;
                    if (yy < 0 || yy >= n) continue;
                    sum += tmp[yy * n + x];
                    count++;
                }
                dst[y * n + x] = sum / count;
            }
        }
        return dst;
    }
}
