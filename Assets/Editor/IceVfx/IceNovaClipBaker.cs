using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Bakes "Ice Nova Slam.anim": the Knight hovers with both arms raised, drops into a ground slam, and stands back up.
// Each key samples a pose from a Rig_Medium clip and adds hand-tuned bone offsets, so the result is a plain
// Transform-curve clip like Fire Rain Cast.anim.
public static class IceNovaClipBaker
{
    public const string ClipPath = "Assets/Animations/Player/Ice Nova Slam.anim";
    private const float Length = 1.6f;

    private sealed class Key
    {
        public float time;
        public string file, clip;
        public float at;
        public Vector3 hips;
        public (string bone, Vector3 euler)[] tweaks = new (string, Vector3)[0];
    }

    private static readonly (string bone, Vector3 euler)[] ArmsUp =
    {
        ("upperarm.l", new Vector3(150f, 0f, 0f)),
        ("upperarm.r", new Vector3(0f, 0f, 150f)),
    };

    private static List<Key> Keys() => new()
    {
        new Key { time = 0f, file = "General", clip = "Idle_A", at = 0f },
        new Key { time = 0.14f, file = "MovementBasic", clip = "Jump_Land", at = 0.2f },
        new Key { time = 0.30f, file = "MovementBasic", clip = "Jump_Idle", at = 0.2f, hips = new Vector3(0f, 0.85f, 0f), tweaks = ArmsUp },
        new Key { time = 0.50f, file = "MovementBasic", clip = "Jump_Idle", at = 0.5f, hips = new Vector3(0f, 1.45f, 0f), tweaks = ArmsUp },
        new Key { time = 0.74f, file = "MovementBasic", clip = "Jump_Idle", at = 0.7f, hips = new Vector3(0f, 1.5f, 0f), tweaks = ArmsUp },
        new Key { time = 0.85f, file = "CombatMelee", clip = "Melee_2H_Attack_Chop", at = 0.95f },
        new Key { time = 1.05f, file = "CombatMelee", clip = "Melee_2H_Attack_Chop", at = 1.1f },
        new Key { time = 1.35f, file = "MovementBasic", clip = "Jump_Land", at = 0.35f },
        new Key { time = Length, file = "General", clip = "Idle_A", at = 0f },
    };

    public static string Bake()
    {
        GameObject clone = Object.Instantiate(GameObject.Find("Player"), new Vector3(-4.5f, 0.05f, -4f), Quaternion.identity);
        try
        {
            GameObject visual = clone.GetComponentInChildren<Animator>().gameObject;
            AnimationClip reference = IcePoseTool.Source("General", "Idle_A");
            string[] paths = AnimationUtility.GetCurveBindings(reference)
                .Where(b => b.propertyName.StartsWith("m_LocalRotation")).Select(b => b.path).Distinct().ToArray();
            var bones = paths.Select(p => (path: p, t: visual.transform.Find(p))).Where(b => b.t != null).ToArray();

            List<Key> keys = Keys();
            var rot = new Dictionary<string, List<Quaternion>>();
            var pos = new List<Vector3>();
            string hipsPath = paths.First(p => p.EndsWith("/hips"));
            foreach ((string path, Transform t) in bones)
                rot[path] = new List<Quaternion>();

            foreach (Key key in keys)
            {
                IcePoseTool.Source(key.file, key.clip).SampleAnimation(visual, key.at);
                foreach ((string path, Transform t) in bones)
                {
                    Quaternion q = t.localRotation;
                    foreach (var tweak in key.tweaks)
                        if (path.EndsWith("/" + tweak.bone))
                            q *= Quaternion.Euler(tweak.euler);
                    List<Quaternion> list = rot[path];
                    if (list.Count > 0 && Quaternion.Dot(list[^1], q) < 0f)
                        q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                    list.Add(q);
                }
                pos.Add(visual.transform.Find(hipsPath).localPosition + key.hips);
            }

            var clip = new AnimationClip { name = "Ice Nova Slam", frameRate = 60f };
            string[] props = { "localRotation.x", "localRotation.y", "localRotation.z", "localRotation.w" };
            foreach ((string path, Transform t) in bones)
            {
                for (int c = 0; c < 4; c++)
                {
                    int component = c;
                    string bonePath = path;
                    clip.SetCurve(bonePath, typeof(Transform), props[c], Curve(keys, i => rot[bonePath][i][component]));
                }
            }

            string[] pp = { "localPosition.x", "localPosition.y", "localPosition.z" };
            for (int c = 0; c < 3; c++)
            {
                int component = c;
                clip.SetCurve(hipsPath, typeof(Transform), pp[c], Curve(keys, i => pos[i][component]));
            }

            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
            if (existing == null)
                AssetDatabase.CreateAsset(clip, ClipPath);
            else
            {
                EditorUtility.CopySerialized(clip, existing);
                EditorUtility.SetDirty(existing);
            }

            AssetDatabase.SaveAssets();
            return "baked " + bones.Length + " bones, " + keys.Count + " keys";
        }
        finally
        {
            Object.DestroyImmediate(clone);
        }
    }

    private static AnimationCurve Curve(List<Key> keys, System.Func<int, float> value)
    {
        var curve = new AnimationCurve();
        for (int i = 0; i < keys.Count; i++)
            curve.AddKey(new Keyframe(keys[i].time, value(i)));
        for (int i = 0; i < curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.ClampedAuto);
        }
        return curve;
    }

    // Renders the baked clip at the given times into a contact sheet for review.
    public static string Preview(string times, string outPath, bool side = false)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath);
        float[] t = times.Split(';').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        return IcePoseTool.SheetClip(clip, t, outPath, side);
    }
}
