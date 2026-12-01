using UnityEditor;
using UnityEngine;
using UnityEngine.VFX;

// Wraps the Ice Nova VFX Graphs in prefabs. The crown prefab carries a cold light that flashes and fades with a
// legacy Animation clip, so no runtime script is needed.
public static class IceNovaPrefabBuilder
{
    private const string PrefabDir = "Assets/Prefabs/Effects";
    private const string LightClipPath = PrefabDir + "/IceNovaLight.anim";

    public static string BuildAll()
    {
        Make("IceNovaCharge", "Ice Nova Charge", new Vector3(0f, 0f, 0f), 1.6f, 2.6f, false);
        Make("IceNova", "Ice Nova", new Vector3(0f, 1.2f, 0f), 1f, 6f, true);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        return "nova prefabs built";
    }

    private static void Make(string prefabName, string graphName, Vector3 lightPosition, float intensity, float range, bool fade)
    {
        var asset = AssetDatabase.LoadAssetAtPath<VisualEffectAsset>(IceVfxAssets.NovaDir + "/" + graphName + ".vfx");
        if (asset == null)
            throw new System.InvalidOperationException("Missing VFX " + graphName);

        var root = new GameObject(prefabName);
        root.AddComponent<VisualEffect>().visualEffectAsset = asset;

        var lightObject = new GameObject("ColdLight");
        lightObject.transform.SetParent(root.transform, false);
        lightObject.transform.localPosition = lightPosition;
        var light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.55f, 0.82f, 1f);
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;

        if (fade)
        {
            var clip = new AnimationClip { legacy = true, name = "IceNovaLight", wrapMode = WrapMode.Once };
            var curve = new AnimationCurve(
                new Keyframe(0f, 0f), new Keyframe(0.04f, 14f), new Keyframe(0.4f, 6f),
                new Keyframe(1.8f, 4f), new Keyframe(2.3f, 0f));
            clip.SetCurve("ColdLight", typeof(Light), "m_Intensity", curve);
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(LightClipPath);
            if (existing == null)
                AssetDatabase.CreateAsset(clip, LightClipPath);
            else
            {
                EditorUtility.CopySerialized(clip, existing);
                clip = existing;
            }

            var animation = root.AddComponent<Animation>();
            animation.clip = clip;
            animation.AddClip(clip, clip.name);
            animation.playAutomatically = true;
        }

        PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + prefabName + ".prefab");
        Object.DestroyImmediate(root);
    }
}
