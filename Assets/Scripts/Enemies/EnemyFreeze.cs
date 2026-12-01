using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;

// Ice Nova status on one enemy: the body frosts over from the feet, holds still, then shatters into ice chunks
// that pile on the floor. The shatter applies lethal damage, so the normal defeat flow (wave advance, cleanup) runs.
[RequireComponent(typeof(EnemyController), typeof(EnemyAnimation), typeof(Health))]
public sealed class EnemyFreeze : MonoBehaviour
{
    private const float FrostSeconds = 0.5f;
    private const float ShatterLifetime = 9f;
    private const string GlowMaterialName = "Glow";

    private EnemyController controller;
    private EnemyAnimation presentation;
    private Health health;
    private ArenaSpellBoundary boundary;
    private Material frozenMaterial;
    private GameObject freezeFx;
    private GameObject shatterFx;
    private readonly List<Material> instances = new();
    private readonly List<(Renderer renderer, Material[] original)> swapped = new();
    private Coroutine run;

    internal bool IsActive => run != null;

    private void Awake()
    {
        controller = GetComponent<EnemyController>();
        presentation = GetComponent<EnemyAnimation>();
        health = GetComponent<Health>();
    }

    // Starts the status: frost at freezeDelay seconds, shatter at shatterAt seconds (both from now).
    internal void Begin(ArenaSpellBoundary arena, float freezeDelay, float shatterAt, Material frozen, GameObject freezeEffect, GameObject shatterEffect)
    {
        if (IsActive || health.IsDepleted)
            return;

        boundary = arena;
        frozenMaterial = frozen;
        freezeFx = freezeEffect;
        shatterFx = shatterEffect;
        run = StartCoroutine(Run(freezeDelay, shatterAt));
    }

    private void OnDestroy()
    {
        foreach (Material material in instances)
        {
            if (material != null)
                Destroy(material);
        }
    }

    private IEnumerator Run(float freezeDelay, float shatterAt)
    {
        yield return new WaitForSeconds(freezeDelay);
        if (health.IsDepleted)
            yield break;

        // Freeze: stop AI and animation in place, then swap to frozen materials.
        controller.Freeze();
        presentation.Freeze();
        Bounds body = BodyBoundsLocal(out Vector3 lowest, out Vector3 highest);
        foreach (Renderer renderer in BodyRenderers())
            SwapToFrozen(renderer);

        GameObject aura = null;
        if (freezeFx != null)
        {
            aura = Instantiate(freezeFx, transform.position, transform.rotation, transform);
            SetBounds(aura, body);
        }

        // Frost climbs from the feet to above the head.
        float top = highest.y + 0.15f;
        float t = 0f;
        while (t < FrostSeconds && !health.IsDepleted)
        {
            t += Time.deltaTime;
            float eased = Smooth(Mathf.Clamp01(t / FrostSeconds));
            SetFrostLine(Mathf.Lerp(lowest.y - 0.15f, top, eased));
            yield return null;
        }

        // Hold still until the crown breaks.
        float holdUntil = Time.time + Mathf.Max(0f, shatterAt - freezeDelay - FrostSeconds);
        while (Time.time < holdUntil && !health.IsDepleted)
            yield return null;

        if (aura != null)
            Destroy(aura);

        if (health.IsDepleted)
        {
            // Killed by something else during the hold: the normal defeat animation takes over.
            RevertMaterials();
            yield break;
        }

        Shatter(body);
    }

    private void Shatter(Bounds body)
    {
        if (shatterFx != null)
        {
            GameObject shatter = Instantiate(shatterFx, transform.position, transform.rotation);
            shatter.transform.localScale = transform.lossyScale;
            SetBounds(shatter, body);
            boundary?.ApplyClip(shatter, 0.2f, 0.9f);
            Destroy(shatter, ShatterLifetime);
        }

        foreach (Renderer renderer in BodyRenderers())
            renderer.enabled = false;

        // Lethal damage through the normal path: death clip, collider and nav shutdown, wave advance.
        presentation.Resume();
        health.TryApplyDamage(health.Current);
    }

    private void SwapToFrozen(Renderer renderer)
    {
        if (frozenMaterial == null)
            return;

        Material[] original = renderer.sharedMaterials;
        var frozen = new Material[original.Length];
        for (int i = 0; i < original.Length; i++)
        {
            Material source = original[i];
            if (source == null || source.name.Contains(GlowMaterialName))
            {
                frozen[i] = source;
                continue;
            }

            var instance = new Material(frozenMaterial) { name = frozenMaterial.name + " (" + source.name + ")" };
            if (source.mainTexture != null)
                instance.SetTexture("_BaseMap", source.mainTexture);
            instance.SetFloat("_Freeze", 1f);
            instances.Add(instance);
            frozen[i] = instance;
        }

        swapped.Add((renderer, original));
        renderer.sharedMaterials = frozen;
    }

    // Every visible body part, including held gear and cloth that are plain mesh renderers on bones.
    private IEnumerable<Renderer> BodyRenderers()
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
        {
            if ((renderer is SkinnedMeshRenderer || renderer is MeshRenderer) && renderer.enabled)
                yield return renderer;
        }
    }

    private void SetFrostLine(float worldY)
    {
        foreach (Material material in instances)
            material.SetFloat("_FrostLine", worldY);
    }

    private void RevertMaterials()
    {
        foreach ((Renderer renderer, Material[] original) in swapped)
        {
            if (renderer != null)
                renderer.sharedMaterials = original;
        }
        swapped.Clear();
    }

    // Body extents in this object's local space, so the shatter effect (placed at the same transform) matches them.
    private Bounds BodyBoundsLocal(out Vector3 lowest, out Vector3 highest)
    {
        var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        var max = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach (Renderer renderer in BodyRenderers())
        {
            Bounds world = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    (i & 1) == 0 ? world.min.x : world.max.x,
                    (i & 2) == 0 ? world.min.y : world.max.y,
                    (i & 4) == 0 ? world.min.z : world.max.z);
                Vector3 local = transform.InverseTransformPoint(corner);
                min = Vector3.Min(min, local);
                max = Vector3.Max(max, local);
            }
        }

        if (min.x > max.x)
        {
            min = new Vector3(-0.5f, 0f, -0.5f);
            max = new Vector3(0.5f, 2f, 0.5f);
        }

        lowest = min;
        highest = max;
        var bounds = new Bounds();
        bounds.SetMinMax(min, max);
        return bounds;
    }

    private static void SetBounds(GameObject effect, Bounds body)
    {
        foreach (VisualEffect vfx in effect.GetComponentsInChildren<VisualEffect>())
        {
            if (vfx.HasVector3("BodyMin"))
                vfx.SetVector3("BodyMin", body.min);
            if (vfx.HasVector3("BodyMax"))
                vfx.SetVector3("BodyMax", body.max);
        }
    }

    private static float Smooth(float t) => t * t * (3f - 2f * t);
}
