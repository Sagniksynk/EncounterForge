using System.Linq;
using UnityEditor;
using UnityEngine;

// Renders Knight poses sampled from Rig_Medium clips into a contact sheet, for choosing and checking cast poses.
public static class IcePoseTool
{
    public const string FbxDir = "Assets/3D Assets/Anims/Animations/fbx/Rig_Medium/Rig_Medium_";

    public static AnimationClip Source(string file, string clip) =>
        AssetDatabase.LoadAllAssetsAtPath(FbxDir + file + ".fbx").OfType<AnimationClip>().First(c => c.name == clip);

    public static GameObject Visual() =>
        GameObject.Find("Player").GetComponentInChildren<Animator>().gameObject;

    // spec: "File:Clip:seconds;File:Clip:seconds;..." tiled left to right, four per row.
    public static string Sheet(string spec, string outPath, int tile = 300, bool side = false)
    {
        string[] items = spec.Split(';', System.StringSplitOptions.RemoveEmptyEntries);
        GameObject clone = Object.Instantiate(GameObject.Find("Player"), new Vector3(-4.5f, 0.05f, -4f), Quaternion.LookRotation(Vector3.right));
        GameObject visual = clone.GetComponentInChildren<Animator>().gameObject;
        Transform player = clone.transform;
        var camObject = new GameObject("PoseCam");
        Camera cam = camObject.AddComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.12f, 0.16f);
        var rt = new RenderTexture(tile, tile, 24);
        cam.targetTexture = rt;

        int cols = Mathf.Min(4, items.Length);
        int rows = (items.Length + cols - 1) / cols;
        var sheet = new Texture2D(cols * tile, rows * tile, TextureFormat.RGB24, false);
        for (int i = 0; i < items.Length; i++)
        {
            string[] p = items[i].Split(':');
            Source(p[0], p[1]).SampleAnimation(visual, float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture));
            Vector3 focus = player.position + Vector3.up * 1.0f;
            Vector3 dir = side ? player.right : (player.forward * 0.85f + player.right * 0.5f).normalized;
            camObject.transform.position = focus + dir * 4.4f + Vector3.up * 0.5f;
            camObject.transform.LookAt(focus);
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
            sheet.SetPixels((i % cols) * tile, (rows - 1 - i / cols) * tile, tile, tile, t.GetPixels());
            Object.DestroyImmediate(t);
        }

        System.IO.File.WriteAllBytes(outPath, sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camObject);
        Object.DestroyImmediate(clone);
        Object.DestroyImmediate(sheet);
        return outPath;
    }

    // Applies each variant ("bone:x,y,z|bone:x,y,z;...") on top of a base pose and renders them, to find rotation axes.
    public static string Variants(string baseSpec, string variants, string outPath, bool side = false, int tile = 280)
    {
        GameObject clone = Object.Instantiate(GameObject.Find("Player"), new Vector3(-4.5f, 0.05f, -4f), Quaternion.LookRotation(Vector3.right));
        GameObject visual = clone.GetComponentInChildren<Animator>().gameObject;
        string[] b = baseSpec.Split(':');
        AnimationClip source = Source(b[0], b[1]);
        float at = float.Parse(b[2], System.Globalization.CultureInfo.InvariantCulture);
        var camObject = new GameObject("PoseCam");
        Camera cam = camObject.AddComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.12f, 0.16f);
        var rt = new RenderTexture(tile, tile, 24);
        cam.targetTexture = rt;
        string[] sets = variants.Split(';');
        int cols = Mathf.Min(4, sets.Length);
        int rows = (sets.Length + cols - 1) / cols;
        var sheet = new Texture2D(cols * tile, rows * tile, TextureFormat.RGB24, false);
        for (int i = 0; i < sets.Length; i++)
        {
            source.SampleAnimation(visual, at);
            foreach (string tweak in sets[i].Split('|', System.StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = tweak.Split(':');
                Transform bone = visual.GetComponentsInChildren<Transform>().First(t => t.name == p[0]);
                float[] e = p[1].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                bone.localRotation *= Quaternion.Euler(e[0], e[1], e[2]);
            }

            Vector3 focus = clone.transform.position + Vector3.up * 1.15f;
            Vector3 dir = side ? -clone.transform.right : (clone.transform.forward * 0.85f + clone.transform.right * 0.5f).normalized;
            camObject.transform.position = focus + dir * 4.4f + Vector3.up * 0.4f;
            camObject.transform.LookAt(focus);
            cam.Render();
            RenderTexture.active = rt;
            var t2 = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            t2.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
            sheet.SetPixels((i % cols) * tile, (rows - 1 - i / cols) * tile, tile, tile, t2.GetPixels());
            Object.DestroyImmediate(t2);
        }

        System.IO.File.WriteAllBytes(outPath, sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camObject);
        Object.DestroyImmediate(clone);
        Object.DestroyImmediate(sheet);
        return outPath;
    }

    // Renders a close camera view of a world point (works in Play Mode) to a PNG, for checking effects.
    public static string Shot(Vector3 target, Vector3 offset, string outPath, int w = 640, int h = 400)
    {
        var camObject = new GameObject("ShotCam");
        Camera cam = camObject.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.05f, 0.08f);
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        camObject.transform.position = target + offset;
        camObject.transform.LookAt(target + Vector3.up * 0.6f);
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        System.IO.File.WriteAllBytes(outPath, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camObject);
        return outPath;
    }

    public static string SheetClip(AnimationClip clip, float[] times, string outPath, bool side = false, int tile = 280)
    {
        GameObject clone = Object.Instantiate(GameObject.Find("Player"), new Vector3(-4.5f, 0.05f, -4f), Quaternion.LookRotation(Vector3.right));
        GameObject visual = clone.GetComponentInChildren<Animator>().gameObject;
        var camObject = new GameObject("PoseCam");
        Camera cam = camObject.AddComponent<Camera>();
        cam.fieldOfView = 42f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.12f, 0.16f);
        var rt = new RenderTexture(tile, tile, 24);
        cam.targetTexture = rt;
        int cols = Mathf.Min(4, times.Length);
        int rows = (times.Length + cols - 1) / cols;
        var sheet = new Texture2D(cols * tile, rows * tile, TextureFormat.RGB24, false);
        for (int i = 0; i < times.Length; i++)
        {
            clip.SampleAnimation(visual, times[i]);
            Vector3 focus = clone.transform.position + Vector3.up * 1.15f;
            Vector3 dir = side ? -clone.transform.right : (clone.transform.forward * 0.85f + clone.transform.right * 0.5f).normalized;
            camObject.transform.position = focus + dir * 4.4f + Vector3.up * 0.4f;
            camObject.transform.LookAt(focus);
            cam.Render();
            RenderTexture.active = rt;
            var t = new Texture2D(tile, tile, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, tile, tile), 0, 0);
            sheet.SetPixels((i % cols) * tile, (rows - 1 - i / cols) * tile, tile, tile, t.GetPixels());
            Object.DestroyImmediate(t);
        }

        System.IO.File.WriteAllBytes(outPath, sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camObject);
        Object.DestroyImmediate(clone);
        Object.DestroyImmediate(sheet);
        return outPath;
    }
}
