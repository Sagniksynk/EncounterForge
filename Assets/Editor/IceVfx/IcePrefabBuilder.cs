using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;

// Wraps the Ice Spikes VFX Graphs in prefabs under Assets/Prefabs/Effects.
public static class IcePrefabBuilder
{
    private const string PrefabDir = "Assets/Prefabs/Effects";

    public static string BuildAll()
    {
        Make("IceSpikeSegment", "Ice Spikes", light: true, intensity: 3.2f, range: 3.6f);
        Make("IceShatter", "Ice Shatter", light: false, intensity: 0f, range: 0f);
        Make("IceHeadOrb", "Ice Head Orb", light: true, intensity: 2.2f, range: 3f);
        Make("IceCastBurst", "Ice Cast Burst", light: false, intensity: 0f, range: 0f);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "prefabs built";
    }

    private static void Make(string prefabName, string graphName, bool light, float intensity, float range)
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(IceVfxAssets.Dir + "/" + graphName + ".vfx");
        if (asset == null)
            throw new System.InvalidOperationException("Missing VFX " + graphName);

        var root = new GameObject(prefabName);
        var vfx = root.AddComponent<VisualEffect>();
        vfx.visualEffectAsset = asset;

        if (light)
        {
            var lightObject = new GameObject("ColdLight");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            var l = lightObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.55f, 0.82f, 1f);
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + prefabName + ".prefab");
        Object.DestroyImmediate(root);
    }
}
