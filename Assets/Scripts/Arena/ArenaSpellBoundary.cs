using UnityEngine;
using UnityEngine.VFX;

public sealed class ArenaSpellBoundary : MonoBehaviour
{
    [SerializeField] private Collider floor;
    [SerializeField] private Collider[] walls;
    [SerializeField] private Collider pillar;
    [SerializeField] private Collider entranceGate;

    internal Bounds Interior
    {
        get
        {
            Bounds bounds = floor.bounds;
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            foreach (Collider wall in walls)
            {
                Bounds box = wall.bounds;
                if (box.size.x < box.size.z)
                {
                    if (box.center.x < bounds.center.x) min.x = box.max.x;
                    else max.x = box.min.x;
                }
                else
                {
                    if (box.center.z < bounds.center.z) min.z = box.max.z;
                    else max.z = box.min.z;
                }
            }
            bounds.SetMinMax(min, max);
            return bounds;
        }
    }

    internal bool TryFloor(Vector3 point, out Vector3 ground)
    {
        Ray ray = new(point + Vector3.up * 2f, Vector3.down);
        if (EdgeClearance(point, Interior) >= 0f && floor.Raycast(ray, out RaycastHit hit, 5f))
        {
            ground = hit.point + hit.normal * 0.026f;
            return true;
        }
        ground = default;
        return false;
    }

    internal Vector3 Inset(Vector3 point, float margin)
    {
        Bounds bounds = Interior;
        point.x = Mathf.Clamp(point.x, bounds.min.x + margin, bounds.max.x - margin);
        point.z = Mathf.Clamp(point.z, bounds.min.z + margin, bounds.max.z - margin);
        return point;
    }

    internal bool TryDrop(Vector3 point, out RaycastHit hit)
    {
        Ray ray = new(point + Vector3.up * 5.5f, Vector3.down);
        hit = default;
        return EdgeClearance(point, Interior) >= 0f && FirstHit(ray, 6f, true, out hit);
    }

    internal bool Blocked(Vector3 from, Vector3 to, out RaycastHit hit)
    {
        Vector3 delta = to - from;
        return FirstHit(new Ray(from, delta.normalized), delta.magnitude, false, out hit);
    }

    internal bool CanReach(Vector3 from, Vector3 to)
    {
        Vector3 lift = Vector3.up * 0.4f;
        return EdgeClearance(to, Interior) >= 0f && !Blocked(from + lift, to + lift, out _);
    }

    internal bool CanSweepBetween(Vector3 from, Vector3 to, float radius)
    {
        if (EdgeClearance(from, Interior) < radius || EdgeClearance(to, Interior) < radius)
            return false;

        Bounds box = pillar.bounds;
        box.Expand(new Vector3(radius * 2f, 0f, radius * 2f));
        Vector3 delta = to - from;
        return !box.IntersectRay(new Ray(from, delta.normalized), out float distance) ||
               distance > delta.magnitude;
    }

    internal float Clearance(Vector3 point)
    {
        float clearance = EdgeClearance(point, Interior);
        Bounds box = pillar.bounds;
        if (point.y < box.max.y && point.y + 1.8f > box.min.y)
        {
            float x = Mathf.Max(box.min.x - point.x, 0f, point.x - box.max.x);
            float z = Mathf.Max(box.min.z - point.z, 0f, point.z - box.max.z);
            clearance = Mathf.Min(clearance, Mathf.Sqrt(x * x + z * z));
        }
        return clearance;
    }

    internal Bounds SurfaceBounds(Vector3 point)
    {
        Bounds cap = pillar.bounds;
        return point.y >= cap.max.y && EdgeClearance(point, cap) >= 0f ? cap : Interior;
    }

    internal float Fit(Vector3 point, float radius, float desiredScale = 1f) =>
        Mathf.Clamp(Clearance(point) / radius, 0.01f, desiredScale);

    internal float FitWalls(Vector3 point, float radius) =>
        Mathf.Clamp(EdgeClearance(point, Interior) / radius, 0.01f, 1f);

    // Size fit against the pillar only: walls are handled by ApplyClip, which cuts effects off at the wall at full size.
    internal float FitCover(Vector3 point, float radius, float desiredScale = 1f)
    {
        Bounds box = pillar.bounds;
        float clearance = float.MaxValue;
        if (point.y < box.max.y && point.y + 1.8f > box.min.y)
        {
            float x = Mathf.Max(box.min.x - point.x, 0f, point.x - box.max.x);
            float z = Mathf.Max(box.min.z - point.z, 0f, point.z - box.max.z);
            clearance = Mathf.Sqrt(x * x + z * z);
        }
        return Mathf.Clamp(clearance / radius, 0.01f, desiredScale);
    }

    // Tells every VFX Graph in an effect to kill particles outside the arena interior, so nothing shows through the walls.
    // The graphs expose ClipCenter, ClipAngles and ClipSize (see IceWallClip.cs); this converts the interior box to the
    // effect's local space, so call it after the effect has its final position, rotation and scale.
    internal void ApplyClip(GameObject effect, float inset = 0.2f, float meshInset = -1f)
    {
        if (meshInset < 0f)
            meshInset = inset;
        Bounds area = Interior;
        Transform t = effect.transform;
        Vector3 scale = t.lossyScale;
        Vector3 center = t.InverseTransformPoint(new Vector3(area.center.x, t.position.y + 8f, area.center.z));
        var size = new Vector3(
            Mathf.Max(0.1f, area.size.x - 2f * inset) / Mathf.Max(0.0001f, scale.x),
            40f / Mathf.Max(0.0001f, scale.y),
            Mathf.Max(0.1f, area.size.z - 2f * inset) / Mathf.Max(0.0001f, scale.z));
        var meshSize = new Vector3(
            Mathf.Max(0.1f, area.size.x - 2f * meshInset) / Mathf.Max(0.0001f, scale.x),
            size.y,
            Mathf.Max(0.1f, area.size.z - 2f * meshInset) / Mathf.Max(0.0001f, scale.z));
        Vector3 angles = Quaternion.Inverse(t.rotation).eulerAngles;
        foreach (VisualEffect vfx in effect.GetComponentsInChildren<VisualEffect>())
        {
            if (!vfx.HasVector3("ClipCenter"))
                continue;

            vfx.SetVector3("ClipCenter", center);
            vfx.SetVector3("ClipAngles", angles);
            vfx.SetVector3("ClipSize", size);
            if (vfx.HasVector3("ClipMeshSize"))
                vfx.SetVector3("ClipMeshSize", meshSize);
        }

        // Lights have no clip: keep them far enough inside that their glow does not spill over the wall.
        foreach (Light light in effect.GetComponentsInChildren<Light>())
        {
            Vector3 position = light.transform.position;
            float margin = Mathf.Min(light.range * 0.5f, 2.5f);
            position.x = Mathf.Clamp(position.x, area.min.x + margin, area.max.x - margin);
            position.z = Mathf.Clamp(position.z, area.min.z + margin, area.max.z - margin);
            light.transform.position = position;
        }
    }

    private bool FirstHit(Ray ray, float distance, bool includeFloor, out RaycastHit hit)
    {
        hit = default;
        if (includeFloor && floor.Raycast(ray, out RaycastHit floorHit, distance))
            hit = floorHit;
        if (pillar.Raycast(ray, out RaycastHit pillarHit, hit.collider != null ? hit.distance : distance))
            hit = pillarHit;
        foreach (Collider wall in walls)
        {
            if (wall.Raycast(ray, out RaycastHit wallHit, hit.collider != null ? hit.distance : distance))
                hit = wallHit;
        }
        if (entranceGate != null && entranceGate.enabled && entranceGate.gameObject.activeInHierarchy &&
            entranceGate.Raycast(ray, out RaycastHit gateHit, hit.collider != null ? hit.distance : distance))
            hit = gateHit;
        return hit.collider != null;
    }

    private static float EdgeClearance(Vector3 point, Bounds bounds) =>
        Mathf.Min(Mathf.Min(point.x - bounds.min.x, bounds.max.x - point.x),
                  Mathf.Min(point.z - bounds.min.z, bounds.max.z - point.z));
}
