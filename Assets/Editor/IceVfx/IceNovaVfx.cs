using UnityEditor;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

// Authors the Ice Nova VFX Graphs: the hand charge glow and the radial crown of ice blades that erupts from the slam.
// The crown is built as concentric rings of blade systems with staggered spawn delays, so the eruption sweeps outward
// from the centre like the reference, and the same delays plus the hold time make it shatter from the centre outward.
// Each ring is split into sectors so every sector can lean its blades along its own azimuth.
public static partial class IceVfxBuilder
{
    public const string NovaDir = IceVfxAssets.NovaDir;
    private const float NovaHold = 1.9f;
    private const float NovaRadius = 3.4f;
    private const float NovaFrostRadius = 4.0f;
    private const float NovaFrostTile = 2.0f;
    private const int NovaSectors = 8;
    public static float NovaLeanOffset = 0f;

    private static readonly (float radius, float perSector, float delay, float lenMin, float lenMax, float tilt)[] NovaRings =
    {
        (0.8f, 3f, 0.00f, 2.2f, 3.0f, 15f),
        (1.6f, 4f, 0.07f, 1.8f, 2.6f, 28f),
        (2.4f, 5f, 0.14f, 1.4f, 2.1f, 40f),
    };

    public static string BuildNova()
    {
        IceVfxAssets.BuildNovaAssets();
        BuildNovaCrown();
        BuildNovaCharge();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "nova graphs built";
    }

    private static void BuildNovaCrown()
    {
        string path = NovaDir + "/Ice Nova.vfx";
        VFXGraph g = NewGraph(path);
        var bounds = new Vector3(13f, 7f, 13f);
        var center = new Vector3(0f, 1.2f, 0f);
        var iceColor = new Vector3(1.5f, 1.75f, 2.05f);
        var blade = Load<Mesh>(IceVfxAssets.SpikeCrystal);
        var frost = Load<Texture2D>(IceVfxAssets.BladeFrost);

        foreach (var ring in NovaRings)
        {
            float breakAt = ring.delay + NovaHold;

            // Blades: wide jagged slabs that snap up in a fan and lean outward, one system per sector so each
            // sector can lean along its own azimuth.
            for (int k = 0; k < NovaSectors; k++)
            {
                float yaw = k * 360f / NovaSectors;
                float lean = 67.5f + yaw + NovaLeanOffset;
                var shards = new Sys(g, "Output Particle|Unlit|Mesh", 16, bounds, center);
                shards.Burst(ring.perSector, ring.delay);
                shards.Attr("Lifetime", NovaHold);
                CirclePosition(shards, ring.radius, false, yaw, 360f / NovaSectors);
                Jitter(shards, new Vector3(-0.12f, 0.02f, -0.12f), new Vector3(0.12f, 0.02f, 0.12f));
                shards.Rand("Angle", new Vector3(ring.tilt - 9f, lean - 14f, -5f), new Vector3(ring.tilt + 9f, lean + 14f, 5f), "PerComponent");
                shards.Rand("Scale", new Vector3(0.26f, ring.lenMin, 0.26f), new Vector3(0.42f, ring.lenMax, 0.42f), "PerComponent");
                shards.Attr("Size", 1f);
                shards.Attr("Color", iceColor);
                shards.Curve("Size", Curve((0f, 0f), (0.03f, 1.2f), (0.07f, 1f), (0.9f, 1f), (1f, 0f)));
                Set(shards.output, "cullMode", "Off");
                Set(shards.output, "blendMode", "Opaque");
                Val(shards.output, "mesh", blade);
                Val(shards.output, "mainTexture", frost);
            }

            float total = ring.perSector * NovaSectors;

            // Frost puffs roll out with the wave.
            var mist = new Sys(g, "Output Particle|Unlit|Quad", 16, bounds, center);
            mist.Burst(5f, ring.delay);
            mist.Rand("Lifetime", 1.2f, 1.9f, "Uniform");
            CirclePosition(mist, ring.radius, false);
            Jitter(mist, new Vector3(-0.25f, 0.08f, -0.25f), new Vector3(0.25f, 0.35f, 0.25f));
            mist.Rand("Velocity", new Vector3(-0.3f, 0.05f, -0.3f), new Vector3(0.3f, 0.5f, 0.3f), "PerComponent");
            mist.Attr("Color", new Vector3(0.62f, 0.8f, 1.0f));
            mist.Curve("Alpha", Curve((0f, 0f), (0.12f, 0.5f), (1f, 0f)));
            mist.Curve("Size", Curve((0f, 0.5f), (1f, 0.9f + ring.radius * 0.55f)));
            mist.Block(mist.output, "Orient|Face Camera Plane");
            Val(mist.output, "mainTexture", Load<Texture2D>(MistTexture));

            // Break: when this ring's hold ends its blades vanish and fling debris and a mist pop.
            var debris = new Sys(g, "Output Particle|Unlit|Mesh", 64, new Vector3(13f, 9f, 13f), center);
            debris.Burst(total * 1.6f, breakAt - 0.04f);
            debris.Rand("Lifetime", 0.9f, 1.5f, "Uniform");
            CirclePosition(debris, ring.radius, false);
            Jitter(debris, new Vector3(-0.2f, 0.2f, -0.2f), new Vector3(0.2f, 1.0f, 0.2f));
            debris.Rand("Velocity", new Vector3(-2.6f, 1.4f, -2.6f), new Vector3(2.6f, 4.4f, 2.6f), "PerComponent");
            debris.Rand("Angle", new Vector3(0f, 0f, 0f), new Vector3(360f, 360f, 360f), "PerComponent");
            debris.Rand("Angular Velocity", new Vector3(-420f, -420f, -420f), new Vector3(420f, 420f, 420f), "PerComponent");
            debris.Rand("Scale", new Vector3(0.06f, 0.1f, 0.06f), new Vector3(0.16f, 0.28f, 0.16f), "PerComponent");
            debris.Attr("Size", 1f);
            debris.Attr("Color", new Vector3(1.3f, 1.6f, 2.0f));
            debris.Block(debris.update, "Gravity", b => Val(b, "Force", new Vector3(0f, -9.8f, 0f)));
            debris.Curve("Size", Curve((0f, 1f), (0.7f, 1f), (1f, 0f)));
            Set(debris.output, "cullMode", "Off");
            Set(debris.output, "blendMode", "Opaque");
            Val(debris.output, "mesh", blade);
            Val(debris.output, "mainTexture", frost);

            var pop = new Sys(g, "Output Particle|Unlit|Quad", 12, bounds, center);
            pop.Burst(4f, breakAt);
            pop.Rand("Lifetime", 0.8f, 1.2f, "Uniform");
            CirclePosition(pop, ring.radius, false);
            Jitter(pop, new Vector3(-0.2f, 0.2f, -0.2f), new Vector3(0.2f, 0.8f, 0.2f));
            pop.Attr("Color", new Vector3(0.7f, 0.86f, 1.0f));
            pop.Curve("Alpha", Curve((0f, 0f), (0.1f, 0.6f), (1f, 0f)));
            pop.Curve("Size", Curve((0f, 0.8f), (1f, 2.5f)));
            pop.Block(pop.output, "Orient|Face Camera Plane");
            Val(pop.output, "mainTexture", Load<Texture2D>(MistTexture));
        }

        // Frost sheet: dense white frost crystals cover the whole radius under the blades.
        var sheet = new Sys(g, "Output Particle|Unlit|Quad", 288, bounds, Vector3.zero);
        sheet.Burst(240f, 0.05f);
        sheet.Attr("Lifetime", NovaHold + 1.4f);
        CirclePosition(sheet, NovaFrostRadius, true);
        Jitter(sheet, new Vector3(0f, 0.03f, 0f), new Vector3(0f, 0.03f, 0f));
        sheet.Rand("Angle", new Vector3(-90f, 0f, 0f), new Vector3(-90f, 0f, 360f), "PerComponent");
        sheet.Attr("Size", NovaFrostTile);
        sheet.Attr("Color", new Vector3(1.15f, 1.3f, 1.5f));
        sheet.Curve("Alpha", Curve((0f, 0f), (0.03f, 1f), (0.75f, 0.92f), (1f, 0f)));
        Set(sheet.output, "vfxSystemSortPriority", -50);
        Val(sheet.output, "mainTexture", Load<Texture2D>(IceVfxAssets.FrostGround));

        // Cracks: bright branching lines flash across the frost.
        var cracks = new Sys(g, "Output Particle|Unlit|Quad", 4, bounds, Vector3.zero);
        cracks.Burst(1f);
        cracks.Attr("Lifetime", NovaHold + 0.9f);
        cracks.Attr("Position", new Vector3(0f, 0.04f, 0f));
        cracks.Attr("Angle", new Vector3(-90f, 0f, 0f));
        cracks.Attr("Size", 7.2f);
        cracks.Attr("Color", new Vector3(1.4f, 1.9f, 2.6f));
        cracks.Curve("Alpha", Curve((0f, 0f), (0.012f, 1f), (0.08f, 0.8f), (0.7f, 0.5f), (1f, 0f)));
        Set(cracks.output, "blendMode", "Additive");
        Set(cracks.output, "vfxSystemSortPriority", -40);
        Val(cracks.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Cracks));

        // Streaks: thin lines shoot out along the floor from the slam point.
        var streaks = new Sys(g, "Output Particle|Unlit|Quad", 32, bounds, Vector3.zero);
        streaks.Burst(14f);
        streaks.Rand("Lifetime", 0.4f, 0.65f, "Uniform");
        streaks.Attr("Position", new Vector3(0f, 0.06f, 0f));
        streaks.Rand("Angle", new Vector3(-90f, 0f, 0f), new Vector3(-90f, 0f, 360f), "PerComponent");
        streaks.Attr("Size", 1f);
        streaks.Attr("Color", new Vector3(1.4f, 2.1f, 3.0f));
        streaks.Block(streaks.init, "|Set|_Pivot", b => Value(b, null, new Vector3(0f, 0.5f, 0f)));
        streaks.CurveXYZ("Scale", Over,
            Curve((0f, 0.16f), (1f, 0.16f)),
            Curve((0f, 0.1f), (0.25f, 3.0f), (1f, 3.6f)),
            Curve((0f, 1f), (1f, 1f)));
        streaks.Curve("Alpha", Curve((0f, 0f), (0.06f, 1f), (1f, 0f)));
        Set(streaks.output, "blendMode", "Additive");
        Val(streaks.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Streak));

        // Flash: a bright cold bloom at the point of impact.
        var flash = new Sys(g, "Output Particle|Unlit|Quad", 4, bounds, center);
        flash.Burst(1f);
        flash.Attr("Lifetime", 0.5f);
        flash.Attr("Position", new Vector3(0f, 0.5f, 0f));
        flash.Attr("Size", 1f);
        flash.Attr("Color", new Vector3(0.8f, 1.5f, 2.2f));
        flash.Curve("Size", Curve((0f, 1.2f), (0.15f, 4f), (1f, 5.2f)));
        flash.Curve("Alpha", Curve((0f, 0f), (0.04f, 0.8f), (1f, 0f)));
        flash.Block(flash.output, "Orient|Face Camera Plane");
        Set(flash.output, "blendMode", "Additive");
        Val(flash.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Glow));

        // Sparks: a burst of cold sparkles scatters up and out, plus a low skim along the floor.
        var sparks = new Sys(g, "Output Particle|Unlit|Quad", 96, bounds, center);
        sparks.Burst(70f);
        sparks.Rand("Lifetime", 0.6f, 1.2f, "Uniform");
        sparks.Rand("Position", new Vector3(-0.4f, 0.05f, -0.4f), new Vector3(0.4f, 0.3f, 0.4f), "PerComponent");
        sparks.Rand("Velocity", new Vector3(-6f, 0.8f, -6f), new Vector3(6f, 4.2f, 6f), "PerComponent");
        sparks.Rand("Size", 0.05f, 0.13f, "Uniform");
        sparks.Attr("Color", new Vector3(1.2f, 2.2f, 3.0f));
        sparks.Block(sparks.update, "Gravity", b => Val(b, "Force", new Vector3(0f, -7f, 0f)));
        sparks.Curve("Alpha", Curve((0f, 1f), (1f, 0f)));
        sparks.Block(sparks.output, "Orient|Face Camera Plane");
        Set(sparks.output, "blendMode", "Additive");
        Val(sparks.output, "mainTexture", Load<Texture2D>(SparkTexture));

        var skim = new Sys(g, "Output Particle|Unlit|Quad", 64, bounds, center);
        skim.Burst(44f);
        skim.Rand("Lifetime", 0.3f, 0.6f, "Uniform");
        skim.Rand("Position", new Vector3(-0.3f, 0.05f, -0.3f), new Vector3(0.3f, 0.2f, 0.3f), "PerComponent");
        skim.Rand("Velocity", new Vector3(-9f, 0.1f, -9f), new Vector3(9f, 0.9f, 9f), "PerComponent");
        skim.Rand("Size", 0.04f, 0.1f, "Uniform");
        skim.Attr("Color", new Vector3(1.0f, 2.0f, 3.0f));
        skim.Curve("Alpha", Curve((0f, 1f), (1f, 0f)));
        skim.Block(skim.output, "Orient|Face Camera Plane");
        Set(skim.output, "blendMode", "Additive");
        Val(skim.output, "mainTexture", Load<Texture2D>(SparkTexture));

        // Glints: small ice sparkles drift upward while the crown holds.
        var glints = new Sys(g, "Output Particle|Unlit|Quad", 80, bounds, center);
        for (int i = 0; i < 7; i++)
            glints.Burst(9f, 0.2f + i * 0.25f);
        glints.Rand("Lifetime", 0.9f, 1.5f, "Uniform");
        CirclePosition(glints, NovaRadius, true);
        Jitter(glints, new Vector3(0f, 0.1f, 0f), new Vector3(0f, 1.6f, 0f));
        glints.Rand("Velocity", new Vector3(-0.05f, 0.3f, -0.05f), new Vector3(0.05f, 0.9f, 0.05f), "PerComponent");
        glints.Rand("Size", 0.05f, 0.11f, "Uniform");
        glints.Attr("Color", new Vector3(1.2f, 2.0f, 2.8f));
        glints.Curve("Alpha", Curve((0f, 0f), (0.2f, 1f), (1f, 0f)));
        glints.Block(glints.output, "Orient|Face Camera Plane");
        Set(glints.output, "blendMode", "Additive");
        Val(glints.output, "mainTexture", Load<Texture2D>(SparkTexture));

        Save(g, path, NovaClip);
    }

    private static void BuildNovaCharge()
    {
        string path = NovaDir + "/Ice Nova Charge.vfx";
        VFXGraph g = NewGraph(path);
        var local = new Vector3(2f, 2f, 2f);

        // Hand glow: a hot cyan core with a softer halo.
        var core = new Sys(g, "Output Particle|Unlit|Quad", 2, local, Vector3.zero);
        core.Burst(1f);
        core.Attr("Lifetime", 10f);
        core.Attr("Size", 0.5f);
        core.Attr("Color", new Vector3(1.1f, 2.4f, 3.4f));
        core.Block(core.output, "Orient|Face Camera Plane");
        Set(core.output, "blendMode", "Additive");
        Val(core.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Glow));

        var halo = new Sys(g, "Output Particle|Unlit|Quad", 2, local, Vector3.zero);
        halo.Burst(1f);
        halo.Attr("Lifetime", 10f);
        halo.Attr("Size", 1.3f);
        halo.Attr("Color", new Vector3(0.35f, 0.9f, 1.4f));
        halo.Block(halo.output, "Orient|Face Camera Plane");
        Set(halo.output, "blendMode", "Additive");
        Val(halo.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Glow));

        // A slow-turning snowflake sigil behind the glow.
        var sigil = new Sys(g, "Output Particle|Unlit|Quad", 2, local, Vector3.zero);
        sigil.Burst(1f);
        sigil.Attr("Lifetime", 10f);
        sigil.Attr("Size", 0.75f);
        sigil.Attr("Color", new Vector3(0.7f, 1.7f, 2.5f));
        sigil.Attr("Angular Velocity", new Vector3(0f, 0f, 80f));
        sigil.Block(sigil.output, "Orient|Face Camera Plane");
        Set(sigil.output, "blendMode", "Additive");
        Val(sigil.output, "mainTexture", Load<Texture2D>(IceVfxAssets.Snowflake));

        // Sparkles shed from the hand and hang in the air as it moves.
        var sparks = new Sys(g, "Output Particle|Unlit|Quad", 128, new Vector3(30f, 8f, 30f), Vector3.zero);
        sparks.Rate(80f);
        sparks.Rand("Lifetime", 0.4f, 0.8f, "Uniform");
        sparks.Rand("Position", new Vector3(-0.12f, -0.12f, -0.12f), new Vector3(0.12f, 0.12f, 0.12f), "PerComponent");
        sparks.Rand("Velocity", new Vector3(-0.5f, 0.2f, -0.5f), new Vector3(0.5f, 1.4f, 0.5f), "PerComponent");
        sparks.Rand("Size", 0.04f, 0.1f, "Uniform");
        sparks.Attr("Color", new Vector3(0.9f, 2.0f, 2.9f));
        sparks.Curve("Alpha", Curve((0f, 0f), (0.15f, 1f), (1f, 0f)));
        sparks.Block(sparks.output, "Orient|Face Camera Plane");
        Set(sparks.output, "blendMode", "Additive");
        Val(sparks.output, "mainTexture", Load<Texture2D>(SparkTexture));
        sparks.init.space = VFXSpace.World;

        Save(g, path);
    }

    // Places spawn positions on a flat circle (or its disc), optionally only on an arc starting at the given yaw.
    private static void CirclePosition(Sys s, float radius, bool disc, float yaw = 0f, float arcDegrees = 360f) =>
        Block(s.init, "|Set|_Position Shape|Sphere", b =>
        {
            Set(b, "shape", "Circle");
            Set(b, "applyOrientation", "None");
            Set(b, "positionMode", disc ? "Volume" : "Surface");
            Value(b, "radius", radius);
            Value(b, "angles", new Vector3(90f, yaw, 0f));
            if (arcDegrees < 359f)
                Value(b, "arc", arcDegrees * Mathf.Deg2Rad);
        });

    private static void Jitter(Sys s, Vector3 a, Vector3 b) =>
        Block(s.init, "|Set|_Position", blk =>
        {
            Set(blk, "Composition", "Add");
            Set(blk, "Random", "PerComponent");
            Value(blk, "A", a);
            Value(blk, "B", b);
        });
}
