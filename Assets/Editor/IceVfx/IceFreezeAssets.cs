using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Meshes and material for the Ice Nova's freeze-and-shatter: the sharp crystal spikes of the crown, the chunks an
// enemy breaks into, and the frozen-body material that the runtime clones per enemy.
public static partial class IceVfxAssets
{
    public const string SpikeCrystal = NovaDir + "/Ice Spike Crystal.asset";
    public const string IceChunk = NovaDir + "/Ice Chunk.asset";
    public const string FrozenMaterial = NovaDir + "/Frozen.mat";
    private const string FrozenShader = "Encounter/Ice Frozen";

    public static string BuildFreezeAssets()
    {
        if (!AssetDatabase.IsValidFolder(NovaDir))
            AssetDatabase.CreateFolder("Assets/VFX", "Ice Nova");

        BuildSpikeCrystalMesh();
        BuildIceChunkMesh();
        BuildFrozenMaterial();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "freeze assets built";
    }

    // A five-sided crystal column that tapers to a sharp tip with a slight bend. Every face has its own vertices,
    // so the facets read as flat planes. Base at y = 0, tip at y = 1, base width 1 (the emitter scales it).
    private static void BuildSpikeCrystalMesh()
    {
        const int sides = 5;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        void Tri(Vector3 a, Vector3 b, Vector3 c, float ua, float ub, float uc, float va, float vb, float vc)
        {
            int o = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            uvs.Add(new Vector2(ua, va)); uvs.Add(new Vector2(ub, vb)); uvs.Add(new Vector2(uc, vc));
            tris.AddRange(new[] { o, o + 1, o + 2 });
        }

        Vector3 tip = new Vector3(0.16f, 1f, 0.02f);
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides;
            float a1 = (i + 1) * Mathf.PI * 2f / sides;
            float am0 = a0 + Mathf.PI / sides, am1 = a1 + Mathf.PI / sides;
            Vector3 b0 = new Vector3(0.5f * Mathf.Cos(a0), 0f, 0.5f * Mathf.Sin(a0));
            Vector3 b1 = new Vector3(0.5f * Mathf.Cos(a1), 0f, 0.5f * Mathf.Sin(a1));
            Vector3 m0 = new Vector3(0.07f + 0.34f * Mathf.Cos(am0), 0.6f, 0.34f * Mathf.Sin(am0));
            Vector3 m1 = new Vector3(0.07f + 0.34f * Mathf.Cos(am1), 0.6f, 0.34f * Mathf.Sin(am1));

            float u0 = i / (float)sides, u1 = (i + 1) / (float)sides;
            // Lower band: two triangles per face, from the wide base to the mid ring.
            Tri(b0, b1, m1, u0, u1, u1, 0f, 0f, 0.6f);
            Tri(b0, m1, m0, u0, u1, u0, 0f, 0.6f, 0.6f);
            // Upper band: the sharp point.
            Tri(m0, m1, tip, u0, u1, (u0 + u1) * 0.5f, 0.6f, 0.6f, 1f);
        }

        WriteMesh(SpikeCrystal, "Ice Spike Crystal", verts, uvs, tris);
    }

    // A chunky faceted ice block for the shatter: a cube with its corners pushed about at random, so every piece is
    // a little different. Base is about one unit across, so the emitter scales it to fragments.
    private static void BuildIceChunkMesh()
    {
        var rng = new System.Random(7);
        float Jit() => (float)(rng.NextDouble() - 0.5) * 0.36f;
        var corners = new Vector3[8];
        for (int i = 0; i < 8; i++)
        {
            corners[i] = new Vector3(
                ((i & 1) == 0 ? -0.5f : 0.5f) + Jit(),
                ((i & 2) == 0 ? -0.5f : 0.5f) + Jit(),
                ((i & 4) == 0 ? -0.5f : 0.5f) + Jit());
        }

        // Faces of a cube, wound outward.
        int[][] faces =
        {
            new[] { 0, 2, 3, 1 }, new[] { 4, 5, 7, 6 }, new[] { 0, 1, 5, 4 },
            new[] { 2, 6, 7, 3 }, new[] { 0, 4, 6, 2 }, new[] { 1, 3, 7, 5 },
        };
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        foreach (int[] face in faces)
        {
            Vector3 centre = Vector3.zero;
            foreach (int c in face)
                centre += corners[c];
            centre /= face.Length;
            for (int k = 0; k < face.Length; k++)
            {
                Vector3 a = corners[face[k]], b = corners[face[(k + 1) % face.Length]];
                int o = verts.Count;
                verts.Add(centre); verts.Add(a); verts.Add(b);
                uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f));
                tris.AddRange(new[] { o, o + 1, o + 2 });
            }
        }

        WriteMesh(IceChunk, "Ice Chunk", verts, uvs, tris);
    }

    private static void BuildFrozenMaterial()
    {
        Shader shader = Shader.Find(FrozenShader);
        if (shader == null)
            throw new System.InvalidOperationException("Missing shader " + FrozenShader);

        var material = AssetDatabase.LoadAssetAtPath<Material>(FrozenMaterial);
        if (material == null)
        {
            material = new Material(shader) { name = "Frozen" };
            AssetDatabase.CreateAsset(material, FrozenMaterial);
        }
        material.shader = shader;
        material.SetTexture("_FrostTex", AssetDatabase.LoadAssetAtPath<Texture2D>(FrostGround));
        material.SetColor("_IceTint", new Color(0.55f, 0.82f, 1f, 1f));
        material.SetColor("_RimColor", new Color(0.7f, 1.4f, 2f, 1f));
        material.SetFloat("_FrostScale", 1.4f);
        material.SetFloat("_FrostLine", -10f);
        material.SetFloat("_FrostEdge", 0.18f);
        material.SetFloat("_Freeze", 1f);
        EditorUtility.SetDirty(material);
    }

    private static void WriteMesh(string path, string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool created = mesh == null;
        if (created)
            mesh = new Mesh { name = name };
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        if (created)
            AssetDatabase.CreateAsset(mesh, path);
        else
            EditorUtility.SetDirty(mesh);
    }
}
