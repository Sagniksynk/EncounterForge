using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

// Authors the three Ice Spikes VFX Graphs (segment, shatter, lead-in) and the head orb through the VFX Graph model API.
// This assembly is named so the VFX Graph package's internals are visible to it.
public static partial class IceVfxBuilder
{
    private const string Dir = IceVfxAssets.Dir;
    private const string MistTexture = "Assets/Materials/Arena/Textures/DungeonMist_Tex.png";
    private const string SparkTexture = "Assets/VFX/Fire Rain/Spark.png";

    public static string BuildAll()
    {
        IceVfxAssets.BuildAll();
        BuildSpikes();
        BuildShatter();
        BuildHeadOrb();
        BuildCastBurst();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "graphs built";
    }

    public static string BuildDebug(bool curves, bool unlit)
    {
        string path = Dir + "/_Debug.vfx";
        VFXGraph g = NewGraph(path);
        var shards = new Sys(g, unlit ? "Output Particle|Unlit|Mesh" : "Output Particle|URP Lit|Mesh", 32, new Vector3(3.5f, 3f, 3.5f), new Vector3(0f, 0.8f, 0f));
        shards.Burst(13f);
        shards.Attr("Lifetime", 6f);
        shards.Rand("Position", new Vector3(-0.5f, 0f, -0.6f), new Vector3(0.5f, 0f, 0.6f), "PerComponent");
        shards.Rand("Angle", new Vector3(5f, 0f, -22f), new Vector3(32f, 0f, 22f), "PerComponent");
        shards.Rand("Scale", new Vector3(0.10f, 0.45f, 0.10f), new Vector3(0.22f, 1.25f, 0.22f), "PerComponent");
        shards.Attr("Size", 1f);
        shards.Attr("Color", new Vector3(1.3f, 1.6f, 1.9f));
        if (curves)
            shards.Curve("Size", Curve((0f, 0f), (0.03f, 1.2f), (0.055f, 1f), (1f, 1f)));
        Set(shards.output, "cullMode", "Off");
        Val(shards.output, "mesh", Load<Mesh>(IceVfxAssets.ShardMesh));
        Save(g, path);
        return "debug built";
    }

    // ---------------------------------------------------------------- graphs

    private static void BuildSpikes()
    {
        VFXGraph g = NewGraph(Dir + "/Ice Spikes.vfx");

        // Shards: a fan of faceted mesh spikes that snap up out of the floor and hold.
        var shards = new Sys(g, "Output Particle|Unlit|Mesh", 32, new Vector3(3.5f, 3f, 3.5f), new Vector3(0f, 0.8f, 0f));
        shards.Burst(22f);
        shards.Attr("Lifetime", 2.4f);
        shards.Rand("Position", new Vector3(-0.5f, 0f, -0.6f), new Vector3(0.5f, 0f, 0.6f), "PerComponent");
        shards.Rand("Angle", new Vector3(5f, 0f, -22f), new Vector3(32f, 0f, 22f), "PerComponent");
        shards.Rand("Scale", new Vector3(0.12f, 0.7f, 0.12f), new Vector3(0.26f, 1.7f, 0.26f), "PerComponent");
        shards.Attr("Size", 1f);
        shards.Attr("Color", new Vector3(1.6f, 1.9f, 2.3f));
        shards.Curve("Size", Curve((0f, 0f), (0.03f, 1.2f), (0.055f, 1f), (1f, 1f)));
        Set(shards.output, "cullMode", "Off");
        Val(shards.output, "mesh", Load<Mesh>(IceVfxAssets.ShardMesh));
        Val(shards.output, "mainTexture", Load<Texture2D>(IceVfxAssets.ShardGradient));

        // Cracks: bright branching frost lines flash on the floor and settle.
        var cracks = new Sys(g, "Output Particle|Unlit|Quad", 4, new Vector3(4f, 1f, 4f), Vector3.zero);
        cracks.Burst(1f);
        cracks.Attr("Lifetime", 2.4f);
        cracks.Attr("Position", new Vector3(0f, 0.03f, 0f));
        cracks.Attr("Angle", new Vector3(-90f, 0f, 0f));
        cracks.Attr("Size", 3.2f);
        cracks.Attr("Color", new Vector3(1.4f, 1.9f, 2.6f));
        cracks.Curve("Alpha", Curve((0f, 0f), (0.006f, 1f), (0.04f, 0.8f), (1f, 0.7f)));
        Set(cracks.output, "blendMode", "Additive");
        Val(cracks.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Cracks));

        // Frost mist: soft puffs roll outward along the floor.
        var mist = new Sys(g, "Output Particle|Unlit|Quad", 16, new Vector3(5f, 3f, 5f), new Vector3(0f, 0.5f, 0f));
        mist.Burst(8f);
        mist.Rand("Lifetime", 0.9f, 1.5f, "Uniform");
        mist.Rand("Position", new Vector3(-0.4f, 0.05f, -0.5f), new Vector3(0.4f, 0.25f, 0.5f), "PerComponent");
        mist.Rand("Velocity", new Vector3(-0.5f, 0.1f, -0.5f), new Vector3(0.5f, 0.45f, 0.5f), "PerComponent");
        mist.Rand("Size", 0.7f, 1.1f, "Uniform");
        mist.Attr("Color", new Vector3(0.55f, 0.78f, 1.0f));
        mist.Block(mist.update, "Linear Drag", b => Val(b, "dragCoefficient", 1.2f));
        mist.Curve("Alpha", Curve((0f, 0f), (0.15f, 0.42f), (1f, 0f)));
        mist.Curve("Size", Curve((0f, 0.6f), (1f, 1.7f)));
        mist.Block(mist.output, "Orient|Face Camera Plane");
        Val(mist.output, "mainTexture", Load<Texture2D>(MistTexture));

        // Glints: tiny cold sparkles drift upward off the ice.
        var glints = new Sys(g, "Output Particle|Unlit|Quad", 48, new Vector3(4f, 3f, 4f), new Vector3(0f, 0.8f, 0f));
        glints.Rate(26f);
        glints.Rand("Lifetime", 0.8f, 1.6f, "Uniform");
        glints.Rand("Position", new Vector3(-0.5f, 0.1f, -0.6f), new Vector3(0.5f, 0.9f, 0.6f), "PerComponent");
        glints.Rand("Velocity", new Vector3(-0.05f, 0.25f, -0.05f), new Vector3(0.05f, 0.8f, 0.05f), "PerComponent");
        glints.Rand("Size", 0.05f, 0.11f, "Uniform");
        glints.Attr("Color", new Vector3(1.2f, 2.0f, 2.8f));
        glints.Curve("Alpha", Curve((0f, 0f), (0.2f, 1f), (1f, 0f)));
        glints.Block(glints.output, "Orient|Face Camera Plane");
        Set(glints.output, "blendMode", "Additive");
        Val(glints.output, "mainTexture", Load<Texture2D>(SparkTexture));

        Save(g, Dir + "/Ice Spikes.vfx", true);
    }

    private static void BuildShatter()
    {
        const string path = Dir + "/Ice Shatter.vfx";
        VFXGraph g = NewGraph(path);

        // Debris: the spike pops into tumbling shards that scatter and fall.
        var debris = new Sys(g, "Output Particle|Unlit|Mesh", 48, new Vector3(8f, 6f, 8f), new Vector3(0f, 1f, 0f));
        debris.Burst(18f);
        debris.Rand("Lifetime", 0.9f, 1.5f, "Uniform");
        debris.Rand("Position", new Vector3(-0.4f, 0.1f, -0.5f), new Vector3(0.4f, 0.8f, 0.5f), "PerComponent");
        debris.Rand("Velocity", new Vector3(-1.7f, 1.2f, -1.7f), new Vector3(1.7f, 3.4f, 1.7f), "PerComponent");
        debris.Rand("Angle", new Vector3(0f, 0f, 0f), new Vector3(360f, 360f, 360f), "PerComponent");
        debris.Rand("Angular Velocity", new Vector3(-420f, -420f, -420f), new Vector3(420f, 420f, 420f), "PerComponent");
        debris.Rand("Scale", new Vector3(0.05f, 0.14f, 0.05f), new Vector3(0.10f, 0.30f, 0.10f), "PerComponent");
        debris.Attr("Size", 1f);
        debris.Attr("Color", new Vector3(1.2f, 1.6f, 2.0f));
        debris.Block(debris.update, "Gravity", b => Val(b, "Force", new Vector3(0f, -9.8f, 0f)));
        debris.Curve("Size", Curve((0f, 1f), (0.7f, 1f), (1f, 0f)));
        Set(debris.output, "cullMode", "Off");
        Val(debris.output, "mesh", Load<Mesh>(IceVfxAssets.ShardMesh));
        Val(debris.output, "mainTexture", Load<Texture2D>(IceVfxAssets.ShardGradient));

        // Mist pop: a short cold puff where each spike burst apart.
        var pop = new Sys(g, "Output Particle|Unlit|Quad", 12, new Vector3(5f, 4f, 5f), new Vector3(0f, 0.6f, 0f));
        pop.Burst(7f);
        pop.Rand("Lifetime", 0.7f, 1.1f, "Uniform");
        pop.Rand("Position", new Vector3(-0.3f, 0.2f, -0.4f), new Vector3(0.3f, 0.8f, 0.4f), "PerComponent");
        pop.Rand("Velocity", new Vector3(-0.6f, 0.1f, -0.6f), new Vector3(0.6f, 0.6f, 0.6f), "PerComponent");
        pop.Rand("Size", 1.0f, 1.5f, "Uniform");
        pop.Attr("Color", new Vector3(0.7f, 0.86f, 1.0f));
        pop.Curve("Alpha", Curve((0f, 0f), (0.1f, 0.55f), (1f, 0f)));
        pop.Curve("Size", Curve((0f, 0.9f), (1f, 2.1f)));
        pop.Block(pop.output, "Orient|Face Camera Plane");
        Val(pop.output, "mainTexture", Load<Texture2D>(MistTexture));

        // Crack fade: continues the cracks from the live spike and lets them melt away.
        var cracks = new Sys(g, "Output Particle|Unlit|Quad", 2, new Vector3(4f, 1f, 4f), Vector3.zero);
        cracks.Burst(1f);
        cracks.Attr("Lifetime", 1.1f);
        cracks.Attr("Position", new Vector3(0f, 0.03f, 0f));
        cracks.Attr("Angle", new Vector3(-90f, 0f, 0f));
        cracks.Attr("Size", 3.2f);
        cracks.Attr("Color", new Vector3(1.4f, 1.9f, 2.6f));
        cracks.Curve("Alpha", Curve((0f, 0.7f), (1f, 0f)));
        Set(cracks.output, "blendMode", "Additive");
        Val(cracks.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Cracks));

        // Sparkle burst.
        var sparks = new Sys(g, "Output Particle|Unlit|Quad", 32, new Vector3(6f, 5f, 6f), new Vector3(0f, 1f, 0f));
        sparks.Burst(22f);
        sparks.Rand("Lifetime", 0.7f, 1.3f, "Uniform");
        sparks.Rand("Position", new Vector3(-0.4f, 0.1f, -0.5f), new Vector3(0.4f, 0.8f, 0.5f), "PerComponent");
        sparks.Rand("Velocity", new Vector3(-1.6f, 0.4f, -1.6f), new Vector3(1.6f, 2.2f, 1.6f), "PerComponent");
        sparks.Rand("Size", 0.05f, 0.12f, "Uniform");
        sparks.Attr("Color", new Vector3(1.2f, 2.0f, 2.8f));
        sparks.Block(sparks.update, "Gravity", b => Val(b, "Force", new Vector3(0f, -2.5f, 0f)));
        sparks.Curve("Alpha", Curve((0f, 1f), (1f, 0f)));
        sparks.Block(sparks.output, "Orient|Face Camera Plane");
        Set(sparks.output, "blendMode", "Additive");
        Val(sparks.output, "mainTexture", Load<Texture2D>(SparkTexture));

        Save(g, path, true);
    }

    private static void BuildHeadOrb()
    {
        VFXGraph g = NewGraph(Dir + "/Ice Head Orb.vfx");

        // The orb that skims along the floor just ahead of the erupting spikes.
        var orb = new Sys(g, "Output Particle|Unlit|Quad", 2, new Vector3(2f, 2f, 2f), Vector3.zero);
        orb.Burst(1f);
        orb.Attr("Lifetime", 10f);
        orb.Attr("Position", new Vector3(0f, 0.28f, 0f));
        orb.Attr("Size", 0.7f);
        orb.Attr("Color", new Vector3(0.9f, 2.0f, 2.8f));
        orb.Block(orb.output, "Orient|Face Camera Plane");
        Set(orb.output, "blendMode", "Additive");
        Val(orb.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Glow));

        // Trail: world-space sparkles left behind the moving orb.
        var trail = new Sys(g, "Output Particle|Unlit|Quad", 96, new Vector3(30f, 4f, 30f), Vector3.zero);
        trail.Rate(90f);
        trail.Rand("Lifetime", 0.3f, 0.6f, "Uniform");
        trail.Rand("Position", new Vector3(-0.08f, 0.15f, -0.08f), new Vector3(0.08f, 0.4f, 0.08f), "PerComponent");
        trail.Rand("Velocity", new Vector3(-0.25f, 0.05f, -0.25f), new Vector3(0.25f, 0.5f, 0.25f), "PerComponent");
        trail.Rand("Size", 0.07f, 0.16f, "Uniform");
        trail.Attr("Color", new Vector3(0.7f, 1.7f, 2.5f));
        trail.Curve("Alpha", Curve((0f, 0f), (0.15f, 1f), (1f, 0f)));
        trail.Block(trail.output, "Orient|Face Camera Plane");
        Set(trail.output, "blendMode", "Additive");
        Val(trail.output, "mainTexture", Load<Texture2D>(SparkTexture));
        trail.init.space = VFXSpace.World;

        Save(g, Dir + "/Ice Head Orb.vfx");
    }

    private static void BuildCastBurst()
    {
        VFXGraph g = NewGraph(Dir + "/Ice Cast Burst.vfx");

        // Frost puff leaving the hand.
        var puff = new Sys(g, "Output Particle|Unlit|Quad", 16, new Vector3(5f, 3f, 5f), new Vector3(0f, 0f, 1f));
        puff.Burst(8f);
        puff.Rand("Lifetime", 0.5f, 0.85f, "Uniform");
        puff.Rand("Position", new Vector3(-0.12f, -0.08f, 0f), new Vector3(0.12f, 0.12f, 0.15f), "PerComponent");
        puff.Rand("Velocity", new Vector3(-0.3f, 0.05f, 0.8f), new Vector3(0.3f, 0.4f, 1.8f), "PerComponent");
        puff.Rand("Size", 0.25f, 0.4f, "Uniform");
        puff.Attr("Color", new Vector3(0.65f, 0.85f, 1.0f));
        puff.Curve("Alpha", Curve((0f, 0f), (0.12f, 0.5f), (1f, 0f)));
        puff.Curve("Size", Curve((0f, 0.15f), (1f, 0.65f)));
        puff.Block(puff.output, "Orient|Face Camera Plane");
        Val(puff.output, "mainTexture", Load<Texture2D>(MistTexture));

        // Snowflake sigils float ahead of the caster one after another.
        var flakes = new Sys(g, "Output Particle|Unlit|Quad", 8, new Vector3(6f, 4f, 6f), new Vector3(0f, 0.8f, 1.4f));
        flakes.Burst(1f, 0.00f);
        flakes.Burst(1f, 0.12f);
        flakes.Burst(1f, 0.24f);
        flakes.Burst(1f, 0.36f);
        flakes.Attr("Lifetime", 0.95f);
        flakes.Rand("Position", new Vector3(-0.15f, 0.05f, 0.7f), new Vector3(0.15f, 0.65f, 1.9f), "PerComponent");
        flakes.Attr("Velocity", new Vector3(0f, 0.12f, 1.0f));
        flakes.Attr("Size", 0.5f);
        flakes.Attr("Color", new Vector3(0.9f, 1.9f, 2.7f));
        flakes.Attr("Angular Velocity", new Vector3(0f, 0f, 70f));
        flakes.Curve("Alpha", Curve((0f, 0f), (0.15f, 1f), (0.7f, 1f), (1f, 0f)));
        flakes.Curve("Size", Curve((0f, 0.12f), (0.35f, 0.5f), (1f, 0.48f)));
        flakes.Block(flakes.output, "Orient|Face Camera Plane");
        Set(flakes.output, "blendMode", "Additive");
        Val(flakes.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Snowflake));

        // Cold motes trailing the sigils.
        var motes = new Sys(g, "Output Particle|Unlit|Quad", 40, new Vector3(6f, 4f, 6f), new Vector3(0f, 0.8f, 1.4f));
        motes.Burst(28f, 0.05f);
        motes.Rand("Lifetime", 0.5f, 1.0f, "Uniform");
        motes.Rand("Position", new Vector3(-0.2f, 0.05f, 0.3f), new Vector3(0.2f, 0.8f, 2.0f), "PerComponent");
        motes.Rand("Velocity", new Vector3(-0.15f, 0.0f, 0.4f), new Vector3(0.15f, 0.5f, 1.2f), "PerComponent");
        motes.Rand("Size", 0.04f, 0.09f, "Uniform");
        motes.Attr("Color", new Vector3(0.8f, 1.8f, 2.7f));
        motes.Curve("Alpha", Curve((0f, 0f), (0.2f, 1f), (1f, 0f)));
        motes.Block(motes.output, "Orient|Face Camera Plane");
        Set(motes.output, "blendMode", "Additive");
        Val(motes.output, "mainTexture", Load<Texture2D>(SparkTexture));

        Save(g, Dir + "/Ice Cast Burst.vfx", true);
    }

    // ---------------------------------------------------------------- system helper

    private sealed class Sys
    {
        public readonly VFXContext spawn, init, update, output;

        public Sys(VFXGraph g, string outputName, uint capacity, Vector3 boundsSize, Vector3 boundsCenter)
        {
            spawn = Context("Spawn");
            init = Context("Initialize Particle");
            update = Context("Update Particle");
            output = Context(outputName);
            g.AddChild(spawn);
            g.AddChild(init);
            g.AddChild(update);
            g.AddChild(output);
            spawn.LinkTo(init);
            init.LinkTo(update);
            update.LinkTo(output);
            Set(init, "capacity", capacity);
            Set(init, "boundsMode", "Manual");
            Val(init, "center", boundsCenter);
            Val(init, "size", boundsSize);
        }

        public void Burst(float count, float delay = 0f) =>
            Block(spawn, "Single Burst", b => { Val(b, "Count", count); Val(b, "Delay", delay); });

        public void Rate(float perSecond) => Block(spawn, "Constant Spawn Rate", b => Val(b, "Rate", perSecond));

        public void Attr(string attribute, object value) =>
            Block(init, "|Set|_" + attribute, b => Value(b, null, value));

        public void Rand(string attribute, object a, object b, string mode) =>
            Block(init, "|Set|_" + attribute, blk =>
            {
                Set(blk, "Random", mode);
                Value(blk, "A", a);
                Value(blk, "B", b);
            });

        public void Curve(string attribute, AnimationCurve curve) => Curve(attribute, Over, curve);

        public void Curve(string attribute, string composition, AnimationCurve curve) =>
            Block(update, "|Set|_" + attribute + "|Over Life", b =>
            {
                Set(b, "Composition", composition);
                Value(b, attribute, curve);
            });

        public void CurveXYZ(string attribute, string composition, AnimationCurve x, AnimationCurve y, AnimationCurve z) =>
            Block(update, "|Set|_" + attribute + "|Over Life", b =>
            {
                Set(b, "Composition", composition);
                Value(b, attribute + "_x", x);
                Value(b, attribute + "_y", y);
                Value(b, attribute + "_z", z);
            });

        public void Block(VFXContext ctx, string name, Action<VFXBlock> configure = null) =>
            IceVfxBuilder.Block(ctx, name, configure);
    }

    private const string Over = "Overwrite";
    private const string Mul = "Multiply";

    // ---------------------------------------------------------------- model helpers

    private static VFXContext Context(string name) =>
        VFXLibrary.GetContexts().First(d => d.name == name).CreateInstance();

    private static void Block(VFXContext ctx, string name, Action<VFXBlock> configure = null)
    {
        var descriptor = VFXLibrary.GetBlocks().FirstOrDefault(d => d.name == name);
        if (descriptor == null)
            throw new InvalidOperationException("No VFX block named " + name);
        VFXBlock block = descriptor.CreateInstance();
        ctx.AddChild(block);
        configure?.Invoke(block);
    }

    private static void Set(VFXModel model, string setting, object value)
    {
        VFXSetting s = model.GetSetting(setting);
        if (s.field == null)
            throw new InvalidOperationException("No setting " + setting + " on " + model.name);
        object v = value is string text ? Enum.Parse(s.field.FieldType, text) : value;
        model.SetSettingValue(setting, v);
    }

    private static void Val(IVFXSlotContainer model, string slotName, object value) =>
        Value(model, slotName, value);

    // Sets a slot by name. Position and Vector slots wrap a Vector3 child, so those are written through the child.
    private static void Value(IVFXSlotContainer model, string slotName, object value)
    {
        VFXSlot slot = slotName == null ? model.inputSlots[0] : model.inputSlots.SelectMany(Flatten).FirstOrDefault(s => s.name == slotName);
        if (slot == null)
            throw new InvalidOperationException("No slot " + slotName + " on " + ((VFXModel)model).name);

        if (value is Vector3 && slot.property.type != typeof(Vector3) && slot.children.Any())
            slot = slot.children.First();
        slot.value = value is float f && slot.property.type == typeof(float) ? f : value;
    }

    private static IEnumerable<VFXSlot> Flatten(VFXSlot slot)
    {
        yield return slot;
        foreach (VFXSlot child in slot.children)
            foreach (VFXSlot nested in Flatten(child))
                yield return nested;
    }

    private static AnimationCurve Curve(params (float t, float v)[] keys)
    {
        var curve = new AnimationCurve(keys.Select(k => new Keyframe(k.t, k.v)).ToArray());
        for (int i = 0; i < curve.length; i++)
            curve.SmoothTangents(i, 0.4f);
        return curve;
    }

    private static T Load<T>(string path) where T : UnityEngine.Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            throw new InvalidOperationException("Missing asset " + path);
        return asset;
    }

    private static VFXGraph NewGraph(string path)
    {
        VisualEffectAsset asset = VisualEffectAssetEditorUtility.CreateNewAsset(path);
        return asset.GetResource().GetGraph();
    }

    private static void Save(VFXGraph g, string path, bool clip = false)
    {
        if (clip)
            AddWallClip(g);
        g.GetResource().WriteAssetWithSubAssets();
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
    }
}
