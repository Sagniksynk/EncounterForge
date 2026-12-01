using System.Linq;
using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

// Authors the freeze-and-shatter effects for enemies caught in the Ice Nova. Both graphs take the body extents as
// exposed Vector3 values (BodyMin, BodyMax, in the enemy's local space), so one graph fits every enemy size.
//   Ice Freeze Aura: cold sparkles and mist drifting over a frozen body. It follows the enemy and is destroyed at the shatter.
//   Ice Body Shatter: ice chunks burst out of the body volume, fall under gravity, land on the floor plane (FloorPoint),
//   pile up and fade, plus a powder puff and sparkles. Wall clip is added as for every Nova effect.
public static partial class IceVfxBuilder
{
    public const string BodyMinName = "BodyMin";
    public const string BodyMaxName = "BodyMax";
    public const string FloorPointName = "FloorPoint";
    public const string FreezeAuraPath = NovaDir + "/Ice Freeze Aura.vfx";
    public const string BodyShatterPath = NovaDir + "/Ice Body Shatter.vfx";
    public const string FreezeAuraPrefab = "Assets/Prefabs/Effects/IceFreezeAura.prefab";
    public const string BodyShatterPrefab = "Assets/Prefabs/Effects/IceBodyShatter.prefab";

    public static string BuildFreeze()
    {
        IceVfxAssets.BuildFreezeAssets();
        BuildFreezeAura();
        BuildBodyShatter();
        BuildFreezePrefabs();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "freeze graphs and prefabs built";
    }

    private static void BuildFreezeAura()
    {
        VFXGraph g = NewGraph(FreezeAuraPath);
        VFXParameter min = Vector3Parameter(g, BodyMinName, new Vector3(-0.4f, 0f, -0.4f));
        VFXParameter max = Vector3Parameter(g, BodyMaxName, new Vector3(0.4f, 1.8f, 0.4f));

        // Cold sparkles lift off the frozen body.
        var sparks = new Sys(g, "Output Particle|Unlit|Quad", 96, new Vector3(6f, 6f, 6f), new Vector3(0f, 1f, 0f));
        sparks.Rate(38f);
        sparks.Rand("Lifetime", 0.7f, 1.3f, "Uniform");
        Between(sparks, min, max);
        sparks.Rand("Velocity", new Vector3(-0.2f, 0.15f, -0.2f), new Vector3(0.2f, 0.7f, 0.2f), "PerComponent");
        sparks.Rand("Size", 0.04f, 0.1f, "Uniform");
        sparks.Attr("Color", new Vector3(0.9f, 1.8f, 2.6f));
        sparks.Curve("Alpha", Curve((0f, 0f), (0.15f, 1f), (1f, 0f)));
        sparks.Block(sparks.output, "Orient|Face Camera Plane");
        Set(sparks.output, "blendMode", "Additive");
        Val(sparks.output, "mainTexture", Load<Texture2D>(SparkTexture));

        // Faint frost mist wraps the body.
        var mist = new Sys(g, "Output Particle|Unlit|Quad", 24, new Vector3(6f, 6f, 6f), new Vector3(0f, 1f, 0f));
        mist.Rate(4f);
        mist.Rand("Lifetime", 1.0f, 1.6f, "Uniform");
        Between(mist, min, max);
        mist.Attr("Color", new Vector3(0.6f, 0.82f, 1.05f));
        mist.Curve("Alpha", Curve((0f, 0f), (0.2f, 0.35f), (1f, 0f)));
        mist.Curve("Size", Curve((0f, 0.5f), (1f, 1.3f)));
        mist.Block(mist.output, "Orient|Face Camera Plane");
        Val(mist.output, "mainTexture", Load<Texture2D>(MistTexture));

        Save(g, FreezeAuraPath);
    }

    private static void BuildBodyShatter()
    {
        VFXGraph g = NewGraph(BodyShatterPath);
        VFXParameter min = Vector3Parameter(g, BodyMinName, new Vector3(-0.4f, 0f, -0.4f));
        VFXParameter max = Vector3Parameter(g, BodyMaxName, new Vector3(0.4f, 1.8f, 0.4f));
        VFXParameter floor = Vector3Parameter(g, FloorPointName, Vector3.zero);

        // Chunks: broken pieces of the body that fall, land on the floor, pile up and fade.
        var chunks = new Sys(g, "Output Particle|Unlit|Mesh", 128, new Vector3(14f, 8f, 14f), new Vector3(0f, 1f, 0f));
        chunks.Burst(110f);
        chunks.Rand("Lifetime", 5.6f, 6.6f, "Uniform");
        Between(chunks, min, max);
        chunks.Rand("Velocity", new Vector3(-1.8f, 0.2f, -1.8f), new Vector3(1.8f, 2.4f, 1.8f), "PerComponent");
        chunks.Rand("Angle", new Vector3(0f, 0f, 0f), new Vector3(360f, 360f, 360f), "PerComponent");
        chunks.Rand("Angular Velocity", new Vector3(-360f, -360f, -360f), new Vector3(360f, 360f, 360f), "PerComponent");
        // Mostly small shards with a few bigger pieces: scale is one random factor between the two sizes.
        chunks.Rand("Scale", new Vector3(0.05f, 0.04f, 0.06f), new Vector3(0.2f, 0.15f, 0.22f), "Uniform");
        chunks.Attr("Size", 1f);
        chunks.Attr("Color", new Vector3(1.0f, 1.3f, 1.7f));
        chunks.Block(chunks.update, "Gravity", b => Val(b, "Force", new Vector3(0f, -9.8f, 0f)));
        chunks.Block(chunks.update, "Collision Shape|Plane", b =>
        {
            Set(b, "shape", "Plane");
            Set(b, "behavior", "Collision");
            Set(b, "radiusMode", "FromSize");
            Value(b, "Bounce", 0.3f);
            Value(b, "Friction", 0.7f);
            Value(b, "normal", new Vector3(0f, 1f, 0f));
            Link(b, "position", floor);
        });
        chunks.Curve("Size", Curve((0f, 1f), (0.78f, 1f), (1f, 0f)));
        Set(chunks.output, "cullMode", "Off");
        Set(chunks.output, "blendMode", "Opaque");
        Val(chunks.output, "mesh", Load<Mesh>(IceVfxAssets.IceChunk));
        Val(chunks.output, "mainTexture", Load<Texture2D>(IceVfxAssets.BladeFrost));

        // Powder: a pale puff from the middle of the body, low and wide.
        var powder = new Sys(g, "Output Particle|Unlit|Quad", 40, new Vector3(8f, 4f, 8f), new Vector3(0f, 0.8f, 0f));
        powder.Burst(30f);
        powder.Rand("Lifetime", 1.2f, 1.9f, "Uniform");
        Between(powder, min, max);
        powder.Rand("Velocity", new Vector3(-0.9f, 0.05f, -0.9f), new Vector3(0.9f, 0.45f, 0.9f), "PerComponent");
        powder.Attr("Color", new Vector3(0.7f, 0.86f, 1.0f));
        powder.Curve("Alpha", Curve((0f, 0f), (0.1f, 0.6f), (1f, 0f)));
        powder.Curve("Size", Curve((0f, 0.9f), (1f, 2.8f)));
        powder.Block(powder.output, "Orient|Face Camera Plane");
        Val(powder.output, "mainTexture", Load<Texture2D>(MistTexture));

        // Sparkles burst out of the break.
        var sparks = new Sys(g, "Output Particle|Unlit|Quad", 64, new Vector3(10f, 6f, 10f), new Vector3(0f, 1f, 0f));
        sparks.Burst(48f);
        sparks.Rand("Lifetime", 0.8f, 1.5f, "Uniform");
        Between(sparks, min, max);
        sparks.Rand("Velocity", new Vector3(-3f, 0.6f, -3f), new Vector3(3f, 3.8f, 3f), "PerComponent");
        sparks.Rand("Size", 0.05f, 0.13f, "Uniform");
        sparks.Attr("Color", new Vector3(1.2f, 2.1f, 2.9f));
        sparks.Block(sparks.update, "Gravity", b => Val(b, "Force", new Vector3(0f, -6f, 0f)));
        sparks.Curve("Alpha", Curve((0f, 1f), (1f, 0f)));
        sparks.Block(sparks.output, "Orient|Face Camera Plane");
        Set(sparks.output, "blendMode", "Additive");
        Val(sparks.output, "mainTexture", Load<Texture2D>(SparkTexture));

        Save(g, BodyShatterPath, true);
    }

    private static void BuildFreezePrefabs()
    {
        MakeEffectPrefab("IceFreezeAura", FreezeAuraPath, FreezeAuraPrefab);
        MakeEffectPrefab("IceBodyShatter", BodyShatterPath, BodyShatterPrefab);
    }

    private static void MakeEffectPrefab(string name, string assetPath, string prefabPath)
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(assetPath);
        if (asset == null)
            throw new System.InvalidOperationException("Missing VFX " + assetPath);

        var root = new GameObject(name);
        root.AddComponent<VisualEffect>().visualEffectAsset = asset;
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
    }

    // Spawns particles uniformly inside a box whose corners are two exposed Vector3 parameters.
    private static void Between(Sys s, VFXParameter min, VFXParameter max) =>
        Block(s.init, "|Set|_Position", blk =>
        {
            Set(blk, "Composition", "Overwrite");
            Set(blk, "Random", "PerComponent");
            Link(blk, "A", min);
            Link(blk, "B", max);
        });

    private static void Link(VFXModel model, string slotName, VFXParameter parameter)
    {
        var container = (IVFXSlotContainer)model;
        VFXSlot slot = container.inputSlots.SelectMany(Flatten).FirstOrDefault(x => x.name == slotName);
        if (slot == null)
            throw new System.InvalidOperationException("No slot " + slotName + " on " + model.name);
        parameter.outputSlots[0].Link(slot);
    }
}
