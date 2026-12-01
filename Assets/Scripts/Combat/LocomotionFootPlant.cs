using UnityEngine;

internal sealed class LocomotionFootPlant
{
    private sealed class Leg
    {
        internal Transform Foot;
        internal Transform Knee;
        internal Transform Hip;
        internal Vector3 Anchor;
        internal Vector3 Facing;
        internal Quaternion Ankle;
        internal float Weight;
        internal bool Planted;
        internal bool Released;
    }

    private readonly Animator animator;
    private readonly ArenaSpellBoundary floor;
    private readonly Leg left;
    private readonly Leg right;
    private readonly Transform pelvis;
    private readonly int locomotionState;
    private readonly float ankleHeight;
    private readonly float referenceScale;
    private Vector3 lastFacing;

    internal LocomotionFootPlant(Animator animator, string state, float ankleHeight)
    {
        this.animator = animator;
        this.ankleHeight = ankleHeight;
        referenceScale = animator.transform.lossyScale.y;
        locomotionState = Animator.StringToHash(state);
        floor = Object.FindAnyObjectByType<ArenaSpellBoundary>();
        foreach (Transform bone in animator.GetComponentsInChildren<Transform>(true))
        {
            if (bone.name == "foot.l")
                left = new Leg { Foot = bone, Knee = bone.parent, Hip = bone.parent.parent };
            if (bone.name == "foot.r")
                right = new Leg { Foot = bone, Knee = bone.parent, Hip = bone.parent.parent };
        }
        pelvis = left?.Hip.parent;
        lastFacing = animator.transform.forward;
    }

    internal void Apply(bool grounded, float speed, float stanceLength)
    {
        if (floor == null || left == null || right == null || !animator.isActiveAndEnabled)
            return;

        var state = animator.GetCurrentAnimatorStateInfo(0);
        Vector3 facing = animator.transform.forward;
        bool turning = Vector3.Dot(lastFacing, facing) < 0.9f;
        lastFacing = facing;
        if (!grounded || state.shortNameHash != locomotionState)
        {
            Reset(left);
            Reset(right);
            return;
        }

        bool active = speed > 0.15f && !turning && !animator.IsInTransition(0);
        if (turning)
        {
            Reset(left);
            Reset(right);
            return;
        }

        float phase = Mathf.Repeat(state.normalizedTime, 1f);
        SetPlant(left, active && phase < stanceLength);
        SetPlant(right, active && phase >= 0.5f && phase < 0.5f + stanceLength);
        if (pelvis != null)
        {
            float drop = Mathf.Max(RequiredDrop(left), RequiredDrop(right));
            pelvis.position -= Vector3.up * Mathf.Min(0.12f, drop);
        }
        ApplyLeg(left);
        ApplyLeg(right);
    }

    private static void Reset(Leg leg)
    {
        leg.Planted = false;
        leg.Released = false;
        leg.Weight = 0f;
    }

    private void SetPlant(Leg leg, bool stance)
    {
        Vector3 animated = leg.Foot.position;
        if (!stance)
        {
            leg.Planted = false;
            leg.Released = false;
        }
        else if (leg.Planted &&
                 (Vector3.Dot(leg.Facing, lastFacing) < 0.90f || (leg.Anchor - animated).sqrMagnitude > 0.30f * 0.30f))
        {
            // A sharp turn or a skipped pose can put the old contact behind the moving leg.
            leg.Planted = false;
            leg.Released = true;
        }
        else if (!leg.Planted && !leg.Released && floor.TryFloor(animated, out Vector3 ground))
        {
            float height = ankleHeight * animator.transform.lossyScale.y / referenceScale;
            leg.Anchor = new Vector3(animated.x, ground.y - 0.026f + height, animated.z);
            leg.Facing = lastFacing;
            leg.Ankle = leg.Foot.rotation;
            leg.Planted = true;
        }

        leg.Weight = Mathf.MoveTowards(leg.Weight, leg.Planted ? 1f : 0f,
            Time.deltaTime / (leg.Planted ? 0.04f : 0.075f));
    }

    private static float RequiredDrop(Leg leg)
    {
        if (leg.Weight <= 0f)
            return 0f;

        Vector3 reach = leg.Hip.position - leg.Anchor;
        float length = Vector3.Distance(leg.Hip.position, leg.Knee.position) +
                       Vector3.Distance(leg.Knee.position, leg.Foot.position) - 0.006f;
        float height = Mathf.Sqrt(Mathf.Max(0f, length * length - reach.x * reach.x - reach.z * reach.z));
        return Mathf.Max(0f, reach.y - height) * leg.Weight;
    }

    private static void ApplyLeg(Leg leg)
    {
        if (leg.Weight <= 0f)
            return;

        Vector3 animated = leg.Foot.position;
        Vector3 target = animated + Vector3.ClampMagnitude(leg.Anchor - animated, 0.36f) * leg.Weight;
        float legLength = Vector3.Distance(leg.Hip.position, leg.Knee.position) +
                          Vector3.Distance(leg.Knee.position, leg.Foot.position);
        if (leg.Planted && Vector3.Distance(leg.Hip.position, target) > legLength + 0.05f)
        {
            leg.Planted = false;
            leg.Released = true;
        }
        Solve(leg, target);
    }

    private static void Solve(Leg leg, Vector3 target)
    {
        Vector3 upper = leg.Knee.position - leg.Hip.position;
        Vector3 lower = leg.Foot.position - leg.Knee.position;
        Vector3 reach = target - leg.Hip.position;
        float upperLength = upper.magnitude;
        float lowerLength = lower.magnitude;
        if (reach.sqrMagnitude < 0.0001f || upperLength < 0.01f || lowerLength < 0.01f)
            return;

        Vector3 direction = reach.normalized;
        float distance = Mathf.Clamp(reach.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f,
            upperLength + lowerLength - 0.001f);
        Vector3 bend = Vector3.ProjectOnPlane(upper, direction).normalized;
        if (bend.sqrMagnitude < 0.01f)
            return;

        float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
        float height = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Quaternion ankle = Quaternion.Slerp(leg.Foot.rotation, leg.Ankle, leg.Weight * 0.75f);
        Vector3 kneeTarget = leg.Hip.position + direction * along + bend * height;
        leg.Hip.rotation = Quaternion.FromToRotation(upper, kneeTarget - leg.Hip.position) * leg.Hip.rotation;
        leg.Knee.rotation = Quaternion.FromToRotation(leg.Foot.position - leg.Knee.position,
            leg.Hip.position + direction * distance - leg.Knee.position) * leg.Knee.rotation;
        leg.Foot.rotation = ankle;
    }
}
