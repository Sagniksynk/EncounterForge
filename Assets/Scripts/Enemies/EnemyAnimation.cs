using UnityEngine;
using UnityEngine.AI;

public sealed class EnemyAnimation : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Canvas healthBar;
    [SerializeField, Min(0f)] private float windupContact;
    [SerializeField, Min(0f)] private float shotContact;
    [SerializeField] private AnimationClip deathClip;
    [SerializeField] private Transform strikePoint;
    [SerializeField] private Transform strikeWrist;
    [SerializeField] private Transform strikeElbow;
    [SerializeField] private Transform strikeShoulder;

    private static readonly int Moving = Animator.StringToHash("Moving");
    private static readonly int StrideScale = Animator.StringToHash("StrideScale");
    private static readonly int WindupSpeed = Animator.StringToHash("WindupSpeed");
    private static readonly int Windup = Animator.StringToHash("Base Layer.Windup");
    private static readonly int Idle = Animator.StringToHash("Base Layer.Idle");
    private static readonly int Shoot = Animator.StringToHash("Base Layer.Shoot");
    private static readonly int Hit = Animator.StringToHash("Base Layer.Hit");
    private static readonly int Death = Animator.StringToHash("Base Layer.Death");

    private NavMeshAgent agent;
    private LocomotionFootPlant footPlant;
    private float movementSpeed;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator != null)
            footPlant = new LocomotionFootPlant(animator, "Walk", 0.14f);
    }

    private void LateUpdate() =>
        footPlant?.Apply(agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh, movementSpeed, 0.41f);

    internal string ModelName => animator != null ? animator.gameObject.name.Replace('_', ' ') : null;
    internal Vector3 StrikePoint => strikePoint != null ? strikePoint.position : transform.position;
    private bool HasStrikeRig => strikePoint != null && strikeWrist != null && strikeElbow != null && strikeShoulder != null;

    internal float StrikeExtension(Vector3 preferredContact, out Vector3 shoulder)
    {
        shoulder = Vector3.zero;
        if (!HasStrikeRig)
            return 0f;

        shoulder = strikeShoulder.position;
        float reach = Vector3.Distance(shoulder, strikeElbow.position) +
            Vector3.Distance(strikeElbow.position, strikeWrist.position) +
            Vector3.Distance(strikeWrist.position, strikePoint.position);
        float distance = Vector3.Distance(shoulder, preferredContact);
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(reach - 0.09f, reach + 0.03f, distance));
    }

    internal void ReachShield(Vector3 contact, float weight)
    {
        if (!HasStrikeRig || weight <= 0f)
            return;

        Vector3 upper = strikeElbow.position - strikeShoulder.position;
        Vector3 lower = strikeWrist.position - strikeElbow.position;
        float upperLength = upper.magnitude;
        float lowerLength = lower.magnitude;
        Vector3 weapon = strikePoint.position - strikeWrist.position;
        Vector3 aim = contact - strikeWrist.position;
        if (upperLength < 0.01f || lowerLength < 0.01f || aim.sqrMagnitude < 0.0001f)
            return;

        // Point the striking end toward the shield while keeping the wrist attached to the arm.
        Vector3 shoulderToContact = contact - strikeShoulder.position;
        Quaternion wristAim = Quaternion.FromToRotation(weapon, aim);
        float reachDemand = (shoulderToContact - wristAim * weapon).magnitude;
        float maxReach = upperLength + lowerLength;
        float extension = Mathf.InverseLerp(maxReach - 0.04f, maxReach + 0.04f, reachDemand);
        Quaternion extendedAim = Quaternion.FromToRotation(weapon, shoulderToContact);
        Quaternion wristTurn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Slerp(wristAim, extendedAim, extension), 90f);
        Quaternion heldRotation = Quaternion.Slerp(Quaternion.identity, wristTurn, weight) * strikeWrist.rotation;
        Vector3 wristGoal = Vector3.Lerp(strikeWrist.position, contact - wristTurn * weapon, weight);
        Vector3 reach = wristGoal - strikeShoulder.position;
        if (reach.sqrMagnitude < 0.0001f)
            return;

        Vector3 direction = reach.normalized;
        float length = Mathf.Clamp(reach.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f,
            maxReach - 0.001f);
        Vector3 bend = Vector3.ProjectOnPlane(upper, direction);
        if (bend.sqrMagnitude < 0.0001f)
            bend = Vector3.ProjectOnPlane(transform.right, direction);
        if (bend.sqrMagnitude < 0.0001f)
            bend = Vector3.ProjectOnPlane(transform.up, direction);

        float along = (upperLength * upperLength - lowerLength * lowerLength + length * length) / (2f * length);
        float height = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 elbowGoal = direction * along + bend.normalized * height;
        strikeShoulder.rotation = Quaternion.FromToRotation(upper, elbowGoal) * strikeShoulder.rotation;
        wristGoal = strikeShoulder.position + direction * length;
        strikeElbow.rotation = Quaternion.FromToRotation(strikeWrist.position - strikeElbow.position,
            wristGoal - strikeElbow.position) * strikeElbow.rotation;
        strikeWrist.rotation = heldRotation;
    }

    public void SetMovementSpeed(float speed)
    {
        if (animator.isActiveAndEnabled)
        {
            movementSpeed = speed;
            animator.SetBool(Moving, speed > 0.12f);
            animator.SetFloat(StrideScale, Mathf.Max(0.12f, speed / 0.72f));
        }
    }

    public void BeginWindup(float duration)
    {
        SetMovementSpeed(0f);
        float speed = duration > 0f ? windupContact / duration : 1f;
        animator.SetFloat(WindupSpeed, speed);
        animator.Play(Windup, 0, 0f);
    }

    // Ice Nova: the pose holds while frozen. Resume before the death clip, which needs the Animator running.
    internal void Freeze()
    {
        if (animator != null)
            animator.speed = 0f;
    }

    internal void Resume()
    {
        if (animator != null)
            animator.speed = 1f;
    }

    public void PlayShot() => animator.CrossFadeInFixedTime(Shoot, 0.035f, 0, shotContact);

    public void CancelWindup() => animator.CrossFadeInFixedTime(Idle, 0.08f);

    public void PlayHit() => animator.CrossFadeInFixedTime(Hit, 0.05f, 0, 0f);

    public float PlayDeath()
    {
        if (healthBar != null)
            healthBar.enabled = false;
        animator.Play(Death, 0, 0f);
        return deathClip.length;
    }
}
