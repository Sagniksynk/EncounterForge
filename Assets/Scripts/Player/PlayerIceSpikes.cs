using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-25)]
[RequireComponent(typeof(CharacterController), typeof(PlayerInput), typeof(Health))]
public sealed class PlayerIceSpikes : MonoBehaviour
{
    private const int Segments = 7;
    private const float Spacing = 1.1f;
    private const float Interval = 0.17f;
    internal const float ImpactSeconds = 0.6f;
    internal const float Cooldown = 6f;
    private const int Damage = 12;
    private const float HitRadius = 1.1f;
    private const float FinaleScale = 2.2f;
    private const float SlowMultiplier = 0.5f;
    private const float SlowSeconds = 2f;
    private const float HoldSeconds = 1.2f;
    private const float ShatterStep = 0.05f;
    private const float ShatterLinger = 1.4f;

    [SerializeField] private EncounterRunner encounter;
    [SerializeField] private ArenaSpellBoundary boundary;
    [SerializeField] private Transform smashPoint;
    [SerializeField] private GameObject castPrefab;
    [SerializeField] private GameObject headPrefab;
    [SerializeField] private GameObject segmentPrefab;
    [SerializeField] private GameObject shatterPrefab;
    [SerializeField] private AudioClip castSound;
    [SerializeField] private AudioClip eruptSound;

    private readonly List<Health> enemies = new();
    private readonly List<Vector3> path = new(Segments);
    private readonly List<GameObject> spikes = new(Segments);
    private readonly HashSet<Health> struck = new();
    private readonly List<GameObject> transient = new();
    private CharacterController controller;
    private PlayerMeleeAttack melee;
    private PlayerGuard guard;
    private PlayerElement element;
    private Health health;
    private InputAction cast;
    private Coroutine sequence;
    private int lastHealth;
    private float readyAt;

    internal bool IsCasting { get; private set; }
    internal float ReadyAt => readyAt;
    internal event Action CastStarted;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        melee = GetComponent<PlayerMeleeAttack>();
        guard = GetComponent<PlayerGuard>();
        element = GetComponent<PlayerElement>();
        health = GetComponent<Health>();
    }

    private void Start()
    {
        cast = GetComponent<PlayerInput>().actions?.FindAction("Player/Spell");
        if (cast != null && encounter != null && boundary != null && smashPoint != null &&
            castPrefab != null && headPrefab != null && segmentPrefab != null && shatterPrefab != null)
            return;

        Debug.LogError("Ice Spikes requires its input action, arena references and effect prefabs.", this);
        enabled = false;
    }

    private void OnEnable()
    {
        lastHealth = health.Current;
        health.Changed += OnHealthChanged;
    }

    private void OnDisable()
    {
        health.Changed -= OnHealthChanged;
        CancelCast();
    }

    private void Update()
    {
        if (sequence != null || Time.time < readyAt || !cast.enabled || !cast.WasPressedThisFrame() ||
            element == null || element.Current != PlayerElement.Element.Ice || element.CurrentIce != PlayerElement.IceAttack.Spikes ||
            health.IsDepleted || !controller.isGrounded || encounter.Status != EncounterRunner.EncounterStatus.Active ||
            (guard != null && guard.IsHeld) || (melee != null && melee.IsRecovering))
            return;

        sequence = StartCoroutine(Cast());
    }

    private IEnumerator Cast()
    {
        Vector3 aim = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (aim.sqrMagnitude < 0.5f)
            aim = Vector3.forward;

        IsCasting = true;
        CastStarted?.Invoke();
        Play(castSound, transform.position);
        yield return new WaitForSeconds(ImpactSeconds);

        IsCasting = false;
        if (!boundary.TryFloor(smashPoint.position, out Vector3 origin))
            origin = transform.position + aim * 1.3f;
        RaycastHit contact = BuildPath(aim, origin);
        if (path.Count == 0)
        {
            if (contact.collider != null)
            {
                WallContact(contact);
                readyAt = Time.time + Cooldown;
            }
            sequence = null;
            yield break;
        }

        GameObject castBurst = Instantiate(castPrefab, path[0], Quaternion.LookRotation(aim));
        castBurst.transform.localScale = Vector3.one * boundary.FitCover(path[0], 3.7f);
        boundary.ApplyClip(castBurst);
        Track(castBurst, 1.6f);
        readyAt = Time.time + Cooldown;
        struck.Clear();
        spikes.Clear();
        GameObject head = Instantiate(headPrefab, path[0], Quaternion.LookRotation(aim));
        transient.Add(head);

        float eruptAt = Time.time;
        for (int i = 0; i < path.Count; i++)
        {
            while (Time.time < eruptAt)
                yield return null;

            Erupt(i, aim);
            if (i + 1 < path.Count)
            {
                float from = Time.time;
                eruptAt = from + Interval;
                while (Time.time < eruptAt)
                {
                    head.transform.position = Vector3.Lerp(path[i], path[i + 1], (Time.time - from) / Interval);
                    yield return null;
                }
            }
        }

        transient.Remove(head);
        Destroy(head);
        if (contact.collider != null)
            WallContact(contact);

        yield return new WaitForSeconds(HoldSeconds);
        for (int i = 0; i < spikes.Count; i++)
        {
            Shatter(i);
            yield return new WaitForSeconds(ShatterStep);
        }

        spikes.Clear();
        struck.Clear();
        sequence = null;
    }

    private void Erupt(int index, Vector3 aim)
    {
        bool finale = index == path.Count - 1;
        float scale = finale ? FinaleScale : Mathf.Lerp(0.85f, 1.35f, index / (float)Mathf.Max(1, path.Count - 2));
        Vector3 point = path[index];
        Quaternion facing = Quaternion.LookRotation(aim) * Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
        GameObject spike = Instantiate(segmentPrefab, point, facing);
        spike.transform.localScale = Vector3.one * scale;
        boundary.ApplyClip(spike, 0.2f, 1.2f);
        spikes.Add(spike);
        Play(eruptSound, point);

        float radius = HitRadius * (finale ? 1.6f : 1f);
        encounter.GetLivingEnemies(enemies);
        foreach (Health enemy in enemies)
        {
            if (enemy == null || struck.Contains(enemy) || Mathf.Abs(enemy.transform.position.y - point.y) > 2f)
                continue;

            float x = enemy.transform.position.x - point.x;
            float z = enemy.transform.position.z - point.z;
            if (x * x + z * z > radius * radius || !boundary.CanReach(point, enemy.transform.position))
                continue;

            struck.Add(enemy);
            if (enemy.TryApplyDamage(Damage))
                enemy.GetComponentInParent<EnemyController>()?.ApplySlow(SlowMultiplier, SlowSeconds);
        }
    }

    private void Shatter(int index)
    {
        GameObject spike = spikes[index];
        if (spike == null)
            return;

        Transform t = spike.transform;
        GameObject burst = Instantiate(shatterPrefab, t.position, t.rotation);
        burst.transform.localScale = t.localScale;
        boundary.ApplyClip(burst);
        Destroy(burst, ShatterLinger + 0.8f);
        Destroy(spike);
        spikes[index] = null;
    }

    private RaycastHit BuildPath(Vector3 aim, Vector3 origin)
    {
        path.Clear();
        Vector3 lift = Vector3.up * 0.45f;
        Vector3 start = transform.position + lift;
        Vector3 end = origin + aim * (Spacing * (Segments - 1)) + lift;
        boundary.Blocked(start, end, out RaycastHit contact);
        Vector3 previous = transform.position;
        for (int i = 0; i < Segments; i++)
        {
            Vector3 flat = origin + aim * (Spacing * i);
            if (!boundary.TryFloor(flat, out Vector3 ground) || boundary.Clearance(ground) < 0.42f ||
                !boundary.CanReach(previous, ground) ||
                (i > 0 && !boundary.CanSweepBetween(previous, ground, 0.35f)) ||
                (contact.collider != null && Vector3.Dot(ground - contact.point, aim) >= 0f))
                break;

            path.Add(ground);
            previous = ground;
        }
        return contact;
    }

    private void WallContact(RaycastHit contact)
    {
        Vector3 point = contact.point + contact.normal * 0.32f;
        GameObject burst = Instantiate(shatterPrefab, point, Quaternion.LookRotation(contact.normal));
        float width = boundary.FitCover(point, 5.3f, 0.18f);
        burst.transform.localScale = new Vector3(width, 0.42f, width);
        boundary.ApplyClip(burst);
        Track(burst, ShatterLinger);
    }

    private void OnHealthChanged()
    {
        if (health.IsDepleted || (IsCasting && health.Current < lastHealth))
            CancelCast();
        lastHealth = health.Current;
    }

    private void CancelCast()
    {
        StopAllCoroutines();
        sequence = null;
        IsCasting = false;
        foreach (GameObject effect in transient)
        {
            if (effect != null)
                Destroy(effect);
        }

        transient.Clear();
        for (int i = 0; i < spikes.Count; i++)
            Shatter(i);

        spikes.Clear();
        struck.Clear();
    }

    private void Track(GameObject effect, float lifetime)
    {
        transient.Add(effect);
        Destroy(effect, lifetime);
    }

    private static void Play(AudioClip clip, Vector3 position)
    {
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, position, 0.55f);
    }
}
