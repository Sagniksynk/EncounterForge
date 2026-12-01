using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController), typeof(PlayerInput))]
public sealed class PlayerMeleeAttack : MonoBehaviour
{
    private const float SlashWindupDelay = 0.16f;
    private const float SlashEffectLifetime = 0.45f;
    private const float HitEffectLifetime = 0.5f;
    private static readonly Vector3 SlashLocalOffset = new(0.42f, 0.78f, 0.28f);
    private static readonly Quaternion SlashLocalRotation = Quaternion.Euler(0f, 0f, -10f);

    [SerializeField, Min(1)] private int damage = 25;
    [SerializeField, Min(0.1f)] private float range = 2f;
    [SerializeField, Range(1f, 180f)] private float arcDegrees = 100f;
    [SerializeField, Min(0f)] private float cooldown = 0.45f;
    [SerializeField] private GameObject slashEffect;

    // Rough sustained damage per second, used by the Encounter Forge balance forecast.
    public float EstimatedDps => damage / Mathf.Max(0.2f, cooldown + 0.3f);
    [SerializeField] private GameObject hitEffect;

    private CharacterController controller;
    private Health health;
    private PlayerGuard guard;
    private PlayerElement element;
    private InputAction attack;
    private float nextSwingTime;

    public event Action Swung;
    internal bool IsRecovering => Time.time < nextSwingTime;

    private void Start()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        guard = GetComponent<PlayerGuard>();
        element = GetComponent<PlayerElement>();
        attack = GetComponent<PlayerInput>().actions?.FindAction("Player/Attack");
        if (attack == null)
        {
            Debug.LogError("Player melee requires the Player/Attack input action.", this);
            enabled = false;
        }
    }

    private void LateUpdate()
    {
        if ((health != null && health.IsDepleted) || (guard != null && guard.IsHeld) ||
            (element != null && element.IsCasting))
            return;

        if (!attack.enabled || !attack.WasPressedThisFrame() || IsRecovering)
            return;

        nextSwingTime = Time.time + cooldown;
        SpawnSlashEffect();
        Health target = FindTarget();
        if (target != null && target.TryApplyDamage(damage))
            SpawnHitEffect(target);
        Swung?.Invoke();
    }

    private void SpawnSlashEffect()
    {
        if (slashEffect == null)
            return;

        StartCoroutine(SpawnSlashAfterWindup());
    }

    private IEnumerator SpawnSlashAfterWindup()
    {
        if (SlashWindupDelay > 0f)
            yield return new WaitForSeconds(SlashWindupDelay);

        if (slashEffect == null || (health != null && health.IsDepleted))
            yield break;

        var effect = Instantiate(slashEffect, transform);
        effect.transform.localPosition = SlashLocalOffset;
        effect.transform.localRotation = SlashLocalRotation;
        Destroy(effect, SlashEffectLifetime);
    }

    private void SpawnHitEffect(Health target)
    {
        if (hitEffect == null)
            return;

        Vector3 hitPos = target.TryGetComponent(out Collider col)
            ? col.bounds.center
            : target.transform.position + Vector3.up * 1.0f;
        Vector3 away = hitPos - transform.TransformPoint(controller.center);
        away.y = 0f;
        Quaternion rot = away.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(away) : transform.rotation;
        var effect = Instantiate(hitEffect, hitPos, rot);
        Destroy(effect, HitEffectLifetime);
    }

    private Health FindTarget()
    {
        Vector3 origin = transform.TransformPoint(controller.center);
        float minimumDot = Mathf.Cos(arcDegrees * 0.5f * Mathf.Deg2Rad);
        float nearestDistance = range * range;
        Health nearest = null;

        foreach (Collider candidate in Physics.OverlapSphere(
                     origin, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            Health health = candidate.GetComponentInParent<Health>();
            if (health == null || health.IsDepleted || candidate.transform.IsChildOf(transform))
                continue;

            Vector3 center = candidate.bounds.center;
            Vector3 heading = Vector3.ProjectOnPlane(center - origin, Vector3.up);
            if (Vector3.Dot(transform.forward, heading.normalized) < minimumDot)
                continue;

            float distance = (candidate.ClosestPoint(origin) - origin).sqrMagnitude;
            if (distance > nearestDistance || (nearest != null && distance == nearestDistance))
                continue;

            if (Physics.Linecast(origin, center, out RaycastHit obstruction,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                obstruction.collider.GetComponentInParent<Health>() != health)
                continue;

            nearest = health;
            nearestDistance = distance;
        }

        return nearest;
    }
}
