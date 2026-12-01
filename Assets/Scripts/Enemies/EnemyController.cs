using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent), typeof(Health))]
public sealed class EnemyController : MonoBehaviour
{
    private const float ClashBlendSeconds = 0.12f;
    private const float MeleeStrikeEffectLifetime = 0.55f;
    public enum CombatState { Inactive, Chasing, WindingUp, Recovering, Dying, Defeated }

    [SerializeField] private EnemyArchetype archetype;
    [SerializeField] private GameObject warningDisc;
    [SerializeField] private LineRenderer aimLine;
    [SerializeField] private Transform muzzle;
    [SerializeField] private EnemyArrow arrowPrefab;
    [SerializeField] private EnemyAnimation presentation;
    [SerializeField] private GameObject meleeStrikeEffect;

    private enum Phase { Chase, Windup, Cooldown }

    private NavMeshAgent agent;
    private Health health;
    private CharacterController target;
    private Health targetHealth;
    private PlayerGuard targetGuard;
    private Ability ability;
    private Phase phase;
    private float phaseEndsAt;
    private float nextPathTime;
    private int previousHealth;
    private float deathEndsAt;
    private float clashEndsAt;
    private Vector3 clashPoint;
    private float damageMultiplier = 1f;
    private string variantLabel;
    private float slowUntil;
    private float unslowedSpeed;
    private bool frozen;

    public EnemyArchetype Archetype => archetype;
    public bool IsFrozen => frozen;

    // Ice Nova: stop the enemy where it stands. Movement, windups and hit reactions stop until it is defeated.
    public void Freeze()
    {
        if (frozen || health == null || health.IsDepleted)
            return;

        frozen = true;
        if (phase == Phase.Windup)
            presentation?.CancelWindup();
        StopAttacking();
    }

    public void ApplySlow(float multiplier, float seconds)
    {
        if (agent == null || !agent.enabled || health == null || health.IsDepleted)
            return;

        if (slowUntil <= 0f)
            unslowedSpeed = agent.speed;
        agent.speed = unslowedSpeed * Mathf.Clamp(multiplier, 0.05f, 1f);
        slowUntil = Mathf.Max(slowUntil, Time.time + seconds);
    }

    private void EndSlowIfDue()
    {
        if (slowUntil <= 0f || Time.time < slowUntil)
            return;

        slowUntil = 0f;
        if (agent != null && agent.enabled)
            agent.speed = unslowedSpeed;
    }
    public bool IsPlayingDeath => Time.time < deathEndsAt;

    internal string DebugLabel(string prefabName)
    {
        string baseName = presentation != null ? presentation.ModelName ?? prefabName : prefabName;
        return string.IsNullOrWhiteSpace(variantLabel) ? baseName : $"[{variantLabel}] {baseName}";
    }

    public void ApplySpawnOverrides(float healthMult, float damageMult, float speedMult, float scaleMult, string variant = null)
    {
        if (health != null && float.IsFinite(healthMult) && healthMult > 0.01f && !Mathf.Approximately(healthMult, 1f))
            health.InitializeFull(Mathf.Max(1, Mathf.RoundToInt(archetype.MaxHealth * healthMult)));

        if (float.IsFinite(damageMult) && damageMult > 0.01f)
            damageMultiplier = damageMult;

        if (agent != null && float.IsFinite(speedMult) && speedMult > 0.01f && !Mathf.Approximately(speedMult, 1f))
            agent.speed = Mathf.Max(0.1f, archetype.MoveSpeed * speedMult);

        if (float.IsFinite(scaleMult) && scaleMult > 0.1f && !Mathf.Approximately(scaleMult, 1f))
            transform.localScale *= scaleMult;

        variantLabel = string.IsNullOrWhiteSpace(variant) ? null : variant.Trim();
    }

    public CombatState CurrentState
    {
        get
        {
            if (health == null)
                return CombatState.Inactive;
            if (health.IsDepleted)
                return IsPlayingDeath ? CombatState.Dying : CombatState.Defeated;
            if (!isActiveAndEnabled || targetHealth == null || targetHealth.IsDepleted)
                return CombatState.Inactive;

            return phase switch
            {
                Phase.Windup => CombatState.WindingUp,
                Phase.Cooldown => CombatState.Recovering,
                _ => CombatState.Chasing
            };
        }
    }

    public bool HasValidConfiguration => archetype != null && archetype.IsValid &&
        (archetype.Ability.Type switch
        {
            Ability.AttackType.Melee => warningDisc != null,
            Ability.AttackType.Ranged => aimLine != null && muzzle != null && arrowPrefab != null,
            _ => false
        });

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        health = GetComponent<Health>();
        HideWarning();
        if (!HasValidConfiguration)
        {
            Debug.LogError("Enemy requires a valid archetype and telegraph. Ranged enemies also require a muzzle and arrow prefab.", this);
            enabled = false;
            return;
        }

        ability = archetype.Ability;
        agent.speed = archetype.MoveSpeed;
        health.InitializeFull(archetype.MaxHealth);
    }

    public void Initialize(CharacterController player)
    {
        target = player;
        targetHealth = player.GetComponent<Health>();
        targetGuard = player.GetComponent<PlayerGuard>();
    }

    private void OnEnable()
    {
        previousHealth = health.Current;
        health.Changed += OnHealthChanged;
    }

    private void OnDisable()
    {
        health.Changed -= OnHealthChanged;
        StopAttacking();
    }

    private void StopAttacking()
    {
        HideWarning();
        StopAgent();
        presentation?.SetMovementSpeed(0f);
        phase = Phase.Chase;
        nextPathTime = 0f;
    }

    private void StopAgent()
    {
        if (agent != null && agent.isOnNavMesh)
        {
            agent.ResetPath();
            agent.velocity = Vector3.zero;
            agent.isStopped = true;
        }
    }

    private void OnHealthChanged()
    {
        bool tookDamage = health.Current < previousHealth;
        previousHealth = health.Current;
        if (!tookDamage)
            return;

        if (!health.IsDepleted)
        {
            if (phase == Phase.Chase && !frozen)
                presentation?.PlayHit();
            return;
        }

        StopAttacking();
        agent.enabled = false;
        foreach (Collider bodyCollider in GetComponentsInChildren<Collider>())
            bodyCollider.enabled = false;
        deathEndsAt = Time.time + (presentation != null ? presentation.PlayDeath() : 0f);
    }

    private void LateUpdate()
    {
        EndSlowIfDue();
        if (frozen || health.IsDepleted || targetHealth == null)
            return;
        if (targetHealth.IsDepleted)
        {
            if (phase == Phase.Windup)
                presentation?.CancelWindup();
            StopAttacking();
            targetHealth = null;
            return;
        }

        if (phase == Phase.Windup)
        {
            FaceTarget();
            if (Time.time >= phaseEndsAt)
            {
                HideWarning();
                phase = Phase.Cooldown;
                phaseEndsAt = Time.time + ability.Cooldown;
                ResolveAttack();
            }
            else if (ability.Type == Ability.AttackType.Ranged)
                UpdateAimLine();
            else if (presentation != null && phaseEndsAt - Time.time < ClashBlendSeconds &&
                     CanHitTarget(AttackOrigin) && TryGetMeleeContact(out var contact))
                presentation.ReachShield(contact.Point, Mathf.SmoothStep(0f, 1f, 1f - (phaseEndsAt - Time.time) / ClashBlendSeconds));
            return;
        }

        if (phase == Phase.Cooldown)
        {
            if (Time.time < clashEndsAt)
                presentation?.ReachShield(clashPoint, Mathf.SmoothStep(0f, 1f, (clashEndsAt - Time.time) / ClashBlendSeconds));

            if (Time.time < phaseEndsAt)
                return;

            phase = Phase.Chase;
        }

        if (!agent.isOnNavMesh)
            return;

        if (CanHitTarget(AttackOrigin))
        {
            StopAgent();
            FaceTarget();
            phase = Phase.Windup;
            phaseEndsAt = Time.time + ability.Windup;
            presentation?.BeginWindup(ability.Windup);
            ShowWarning();
            return;
        }

        presentation?.SetMovementSpeed(Vector3.ProjectOnPlane(agent.velocity, Vector3.up).magnitude);
        if (Time.time < nextPathTime)
            return;

        agent.isStopped = false;
        nextPathTime = Time.time + 0.15f;
        var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
        if (!NavMesh.SamplePosition(target.transform.position, out NavMeshHit destination, 1.5f, filter) ||
            !agent.SetDestination(destination.position))
            agent.ResetPath();
    }

    private void FaceTarget()
    {
        Vector3 direction = target.transform.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(direction);
    }

    private void ResolveAttack()
    {
        if (ability.Type == Ability.AttackType.Melee)
        {
            if (!CanHitTarget(AttackOrigin))
                return;

            if (TryGetMeleeContact(out var contact))
            {
                presentation?.ReachShield(contact.Point, 1f);
                clashPoint = contact.Point;
                clashEndsAt = Time.time + ClashBlendSeconds;
                targetGuard.ConfirmBlock(contact);
            }
            else
            {
                int scaledDamage = Mathf.Max(1, Mathf.RoundToInt(ability.Damage * damageMultiplier));
                targetHealth.TryApplyDamage(scaledDamage);
                if (meleeStrikeEffect != null)
                {
                    var effect = Instantiate(meleeStrikeEffect, TargetCenter, transform.rotation);
                    Destroy(effect, MeleeStrikeEffectLifetime);
                }
            }
            return;
        }

        Vector3 origin = muzzle.position;
        if (!CanHitTarget(origin))
        {
            presentation?.CancelWindup();
            return;
        }

        Vector3 direction = TargetCenter - origin;
        Quaternion rotation = direction.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(direction)
            : transform.rotation;
        EnemyArrow arrow = Instantiate(arrowPrefab, origin, rotation);
        int arrowDamage = Mathf.Max(1, Mathf.RoundToInt(ability.Damage * damageMultiplier));
        arrow.Launch(transform, target, targetHealth, ability, arrowDamage);
        presentation?.PlayShot();
    }

    private bool TryGetMeleeContact(out PlayerGuard.Contact contact)
    {
        contact = default;
        Vector3 threat = AttackOrigin - TargetCenter;
        Vector3 strike = presentation != null ? presentation.StrikePoint : AttackOrigin;
        if (targetGuard == null || !targetGuard.TryGetMeleeContact(threat, strike, out contact))
            return false;

        if (presentation != null)
        {
            float extension = presentation.StrikeExtension(contact.Point, out Vector3 shoulder);
            if (extension > 0f && targetGuard.TryGetMeleeContact(threat, shoulder, out var nearer))
                contact = new PlayerGuard.Contact(Vector3.Lerp(contact.Point, nearer.Point, extension), contact.Normal);
        }

        return true;
    }

    private bool CanHitTarget(Vector3 origin)
    {
        Vector3 delta = target.transform.position - transform.position;
        delta.y = 0f;
        if (delta.sqrMagnitude > ability.Range * ability.Range)
            return false;

        return TraceAim(origin, out _);
    }

    private Vector3 AttackOrigin => transform.position + Vector3.up * (agent.height * 0.5f);
    private Vector3 TargetCenter => target.transform.TransformPoint(target.center);

    private void ShowWarning()
    {
        if (ability.Type == Ability.AttackType.Ranged)
        {
            UpdateAimLine();
            aimLine.enabled = true;
            return;
        }

        var scale = warningDisc.transform.localScale;
        warningDisc.transform.localScale = new Vector3(2f * ability.Range, scale.y, 2f * ability.Range);
        warningDisc.SetActive(true);
    }

    private void UpdateAimLine()
    {
        Vector3 origin = muzzle.position;
        TraceAim(origin, out Vector3 end);
        aimLine.SetPosition(0, origin);
        aimLine.SetPosition(1, end);
    }

    private bool TraceAim(Vector3 origin, out Vector3 end)
    {
        end = TargetCenter;
        Vector3 delta = end - origin;
        float distance = delta.magnitude;
        if (distance <= 0.0001f)
            return true;

        Collider closest = null;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, delta / distance, distance,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance >= distance || hit.collider.transform.IsChildOf(transform))
                continue;

            closest = hit.collider;
            distance = hit.distance;
            end = hit.point;
        }
        return closest == null || closest == target;
    }

    private void HideWarning()
    {
        if (warningDisc != null)
            warningDisc.SetActive(false);
        if (aimLine != null)
            aimLine.enabled = false;
    }
}
