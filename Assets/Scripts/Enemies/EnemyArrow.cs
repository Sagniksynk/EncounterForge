using System;
using UnityEngine;

[DefaultExecutionOrder(110)]
public sealed class EnemyArrow : MonoBehaviour
{
    private const float Speed = 10f;
    private const float Radius = 0.045f;
    private const float HalfVisualLength = 0.34f;
    private const float DeflectSeconds = 0.25f;
    private const float TrailFadeLifetime = 0.55f;
    private const float ImpactEffectLifetime = 0.55f;

    [SerializeField] private Component trailEffect;
    [SerializeField] private GameObject impactEffect;

    private Transform shooter;
    private CharacterController target;
    private Health targetHealth;
    private PlayerGuard guard;
    private int damage;
    private float distanceRemaining;
    private float deflectUntil;
    private Vector3 deflectCenter;
    private Vector3 deflectVelocity;

    public void Launch(Transform owner, CharacterController player, Health playerHealth, Ability ability, int damageOverride = -1)
    {
        shooter = owner;
        target = player;
        targetHealth = playerHealth;
        guard = player.GetComponent<PlayerGuard>();
        damage = damageOverride > 0 ? damageOverride : ability.Damage;
        distanceRemaining = ability.Range;
        enabled = true;
        Advance(0f);
    }

    private void LateUpdate()
    {
        if (deflectUntil > 0f)
        {
            UpdateDeflection();
            return;
        }

        float distance = Mathf.Min(distanceRemaining, Speed * Time.deltaTime);
        if (distance > 0f)
            Advance(distance);
    }

    private void Advance(float distance)
    {
        Vector3 origin = transform.position;
        Vector3 heading = transform.forward;
        Collider closest = FindOverlap(origin);
        float closestDistance = closest != null ? 0f : float.PositiveInfinity;
        foreach (RaycastHit hit in Physics.SphereCastAll(transform.position, Radius, transform.forward,
                     distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (shooter != null && hit.collider.transform.IsChildOf(shooter))
                continue;

            if (hit.distance < closestDistance || (hit.distance == closestDistance && hit.collider != target))
            {
                closest = hit.collider;
                closestDistance = hit.distance;
            }
        }

        if (guard != null && guard.TrySweepArrow(origin, heading, distance, Radius,
                out float shieldDistance, out PlayerGuard.Contact contact) &&
            (shieldDistance < closestDistance || (shieldDistance == closestDistance && closest == target)))
        {
            Deflect(contact);
            return;
        }

        if (closest != null)
        {
            Impact(closest);
            return;
        }

        transform.position += transform.forward * distance;
        distanceRemaining -= distance;
        if (distanceRemaining <= 0f)
        {
            DetachTrail();
            Destroy(gameObject);
        }
    }

    private Collider FindOverlap(Vector3 origin)
    {
        Collider player = null;
        foreach (Collider collider in Physics.OverlapSphere(origin, Radius,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (shooter != null && collider.transform.IsChildOf(shooter))
                continue;

            if (collider == target)
                player = collider;
            else
                return collider;
        }

        return player;
    }

    private void Impact(Collider collider)
    {
        if (collider == target && targetHealth != null)
            targetHealth.TryApplyDamage(damage);

        if (impactEffect != null)
        {
            Quaternion rot = transform.forward.sqrMagnitude > 0.0001f
                ? Quaternion.LookRotation(-transform.forward)
                : Quaternion.identity;
            var effect = Instantiate(impactEffect, transform.position, rot);
            Destroy(effect, ImpactEffectLifetime);
        }

        DetachTrail();
        enabled = false;
        Destroy(gameObject);
    }

    private void DetachTrail()
    {
        if (trailEffect == null)
            return;

        if (trailEffect is TrailRenderer trail)
            trail.emitting = false;
        else
            trailEffect.GetType().GetMethod("Stop", Type.EmptyTypes)?.Invoke(trailEffect, null);

        trailEffect.transform.SetParent(null, true);
        Destroy(trailEffect.gameObject, TrailFadeLifetime);
        trailEffect = null;
    }

    private void Deflect(PlayerGuard.Contact contact)
    {
        transform.position = contact.Point;
        deflectCenter = contact.Point - transform.forward * HalfVisualLength;
        deflectVelocity = Vector3.Reflect(transform.forward, contact.Normal) * 3.8f + Vector3.up * 1.2f;
        deflectUntil = Time.time + DeflectSeconds;
        guard.ConfirmBlock(contact);
    }

    private void UpdateDeflection()
    {
        if (Time.time >= deflectUntil)
        {
            DetachTrail();
            Destroy(gameObject);
            return;
        }

        float dt = Time.deltaTime;
        deflectVelocity += Physics.gravity * dt;
        deflectCenter += deflectVelocity * dt;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(deflectVelocity), 850f * dt);
        transform.position = deflectCenter + transform.forward * HalfVisualLength;
    }
}
