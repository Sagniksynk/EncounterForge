using System.Linq;
using UnityEditor.VFX;
using UnityEngine;
using UnityEngine.VFX;

// Adds an exposed "wall clip" box to a graph: every particle system kills particles that leave the box.
// Gameplay sets ClipCenter, ClipAngles and ClipSize per cast (ArenaSpellBoundary.ApplyClip) so effects stay inside the arena walls.
public static partial class IceVfxBuilder
{
    public const string ClipCenterName = "ClipCenter";
    public const string ClipAnglesName = "ClipAngles";
    public const string ClipSizeName = "ClipSize";
    public const string ClipMeshSizeName = "ClipMeshSize";
    public static string ClipMode = "Inverted";
    public static bool NovaClip = true;

    // Adds the wall clip to existing graphs (the Fire Rain effects). Safe to run again: graphs that already have it are skipped.
    public static string ClipExisting(string[] assetPaths)
    {
        var done = new System.Collections.Generic.List<string>();
        foreach (string path in assetPaths)
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(path);
            VFXGraph g = asset.GetResource().GetGraph();
            if (g.children.OfType<VFXParameter>().Any(p => p.exposedName == ClipCenterName))
                continue;

            Save(g, path, true);
            done.Add(path);
        }

        return "clipped " + string.Join(", ", done);
    }

    private static void AddWallClip(VFXGraph g)
    {
        VFXParameter center = Vector3Parameter(g, ClipCenterName, Vector3.zero);
        VFXParameter angles = Vector3Parameter(g, ClipAnglesName, Vector3.zero);
        VFXParameter size = Vector3Parameter(g, ClipSizeName, new Vector3(1000f, 1000f, 1000f));
        VFXParameter meshSize = Vector3Parameter(g, ClipMeshSizeName, new Vector3(1000f, 1000f, 1000f));
        foreach (VFXContext ctx in g.children.OfType<VFXContext>().Where(c => c.name == "Update Particle").ToArray())
        {
            Block(ctx, "Collision Shape|Plane", b =>
            {
                Set(b, "shape", "OrientedBox");
                Set(b, "behavior", "Kill");
                Set(b, "mode", ClipMode);
                VFXSlot box = b.inputSlots[0];
                center.outputSlots[0].Link(box.children.First(c => c.name == "center"));
                angles.outputSlots[0].Link(box.children.First(c => c.name == "angles"));
                bool mesh = ctx.outputContexts.Any(o => o.name.Contains("Mesh"));
                (mesh ? meshSize : size).outputSlots[0].Link(box.children.First(c => c.name == "size"));
            });
        }
    }

    private static VFXParameter Vector3Parameter(VFXGraph g, string name, Vector3 value)
    {
        VFXParameter parameter = VFXLibrary.GetParameters().First(d => d.name == "Vector 3").CreateInstance();
        g.AddChild(parameter);
        parameter.SetSettingValue("m_ExposedName", name);
        parameter.SetSettingValue("m_Exposed", true);
        parameter.value = value;
        return parameter;
    }
}
