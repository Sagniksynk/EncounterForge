using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-25)]
[RequireComponent(typeof(CharacterController), typeof(PlayerInput), typeof(Health))]
public sealed class PlayerFireRain : MonoBehaviour
{
    private const int MaxZones = 3;
    private const float StormSeconds = 5.5f;
    private const int DamageTicks = 9;
    private const int DamagePerTick = 5;
    private const float DamageInterval = 0.6f;
    internal const float CastSeconds = 0.95f;
    private const float SealDelay = 0.4f;
    internal const float Cooldown = 8f;
    private const float RangeSquared = 14f * 14f;
    private const float RadiusSquared = 2.5f * 2.5f;
    private const float WarningSeconds = 0.55f;
    private const float FallSeconds = 0.28f;
    private static readonly int Visibility = Shader.PropertyToID("_Visibility");
    private static readonly int StartedAt = Shader.PropertyToID("_StartedAt");
    private static readonly int FloorClip = Shader.PropertyToID("_FloorClip");

    [SerializeField] private EncounterRunner encounter;
    [SerializeField] private ArenaSpellBoundary boundary;
    [SerializeField] private GameObject sealPrefab;
    [SerializeField] private GameObject warningPrefab;
    [SerializeField] private GameObject fallPrefab;
    [SerializeField] private GameObject impactPrefab;
    [SerializeField] private AudioClip ignitionSound;
    [SerializeField] private AudioClip releaseSound;
    [SerializeField] private AudioClip impactSound;

    private readonly List<Health> enemies = new();
    private readonly List<Vector3> zones = new(MaxZones);
    private readonly List<GameObject> warnings = new(MaxZones);
    private readonly Queue<(GameObject Effect, float ImpactAt)> falling = new();
    private MaterialPropertyBlock properties;
    private CharacterController controller;
    private PlayerMeleeAttack melee;
    private PlayerGuard guard;
    private PlayerElement element;
    private Health health;
    private InputAction cast;
    private Coroutine sequence;
    private GameObject seal;
    private int lastHealth;
    private float readyAt;

    internal bool IsCasting { get; private set; }
    internal float ReadyAt => readyAt;
    internal event Action CastStarted;

    private void Awake()
    {
        properties = new MaterialPropertyBlock();
        controller = GetComponent<CharacterController>();
        melee = GetComponent<PlayerMeleeAttack>();
        guard = GetComponent<PlayerGuard>();
        element = GetComponent<PlayerElement>();
        health = GetComponent<Health>();
    }

    private void Start()
    {
        cast = GetComponent<PlayerInput>().actions?.FindAction("Player/Spell");
        if (cast != null && encounter != null && boundary != null &&
            sealPrefab != null && warningPrefab != null && fallPrefab != null && impactPrefab != null)
            return;

        Debug.LogError("Fire Rain requires its input action, arena references and effect prefabs.", this);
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
            (element != null && element.Current != PlayerElement.Element.Fire) ||
            health.IsDepleted || !controller.isGrounded || encounter.Status != EncounterRunner.EncounterStatus.Active ||
            (guard != null && guard.IsHeld) || (melee != null && melee.IsRecovering) ||
            !boundary.TryFloor(transform.position, out Vector3 ground))
            return;

        sequence = StartCoroutine(Cast(ground));
    }

    private IEnumerator Cast(Vector3 ground)
    {
        IsCasting = true;
        CastStarted?.Invoke();
        yield return new WaitForSeconds(SealDelay);

        seal = SpawnSurface(sealPrefab, ground, boundary.FitCover(ground, 3.9f));
        Play(ignitionSound, ground);
        yield return new WaitForSeconds(CastSeconds - SealDelay);

        IsCasting = false;
        SelectZones();
        if (zones.Count == 0)
        {
            yield return FadeSeal();
            sequence = null;
            yield break;
        }

        readyAt = Time.time + Cooldown;
        Play(releaseSound, ground);
        foreach (Vector3 zone in zones)
            warnings.Add(SpawnSurface(warningPrefab, zone));
        StartCoroutine(FadeSeal());

        yield return Rain();

        ClearEffects(warnings);
        zones.Clear();
        sequence = null;
    }

    private IEnumerator Rain()
    {
        float start = Time.time + WarningSeconds - FallSeconds;
        float end = start + StormSeconds;
        float launchAt = start;
        float damageAt = start + FallSeconds + 0.08f;
        float cadence = 1f / Mathf.Sqrt(zones.Count);
        int strike = 0;
        int ticks = 0;
        bool dimmed = false;
        while (Time.time < end || falling.Count > 0 || ticks < DamageTicks)
        {
            float now = Time.time;
            if (now >= launchAt && now + FallSeconds <= end)
            {
                if (TryLandingPoint(zones[strike % zones.Count], strike, out Vector3 landing))
                {
                    var cinder = Instantiate(fallPrefab, landing, Quaternion.identity);
                    float width = boundary.FitCover(landing, 0.85f);
                    cinder.transform.localScale = new Vector3(width, 1f, width);
                    boundary.ApplyClip(cinder);
                    falling.Enqueue((cinder, now + FallSeconds));
                }
                float progress = (now - start) / StormSeconds;
                float pace = Mathf.Lerp(0.23f, 0.15f, Mathf.Sin(progress * Mathf.PI));
                float variation = 1f + 0.22f * Mathf.Sin(strike * 2.1f);
                launchAt = now + pace * variation * cadence;
                strike++;
            }

            while (falling.TryPeek(out var next) && now >= next.ImpactAt)
            {
                falling.Dequeue();
                Vector3 landing = next.Effect.transform.position;
                Destroy(SpawnSurface(impactPrefab, landing, boundary.FitCover(landing, 2.7f)), 0.85f);
                Destroy(next.Effect);
                Play(impactSound, landing);
                if (!dimmed)
                {
                    SetWarningVisibility(0.55f);
                    dimmed = true;
                }
            }

            if (ticks < DamageTicks && now >= damageAt)
            {
                ApplyStormDamage();
                ticks++;
                damageAt += DamageInterval;
            }

            if (dimmed && now > end - 0.3f)
                SetWarningVisibility(0.55f * Mathf.Clamp01((end - now) / 0.3f));

            yield return null;
        }
    }

    private bool TryLandingPoint(Vector3 zone, int strike, out Vector3 landing)
    {
        float radius = Mathf.Lerp(0.55f, 1.85f, Mathf.Repeat(strike * 0.618f, 1f));
        float angle = strike * 137.5f * Mathf.Deg2Rad;
        Vector3 point = boundary.Inset(zone + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius, 0.2f);
        bool found = boundary.TryDrop(point, out RaycastHit hit);
        landing = found ? hit.point + hit.normal * 0.026f : default;
        return found;
    }

    private void SetWarningVisibility(float visibility)
    {
        foreach (GameObject warning in warnings)
        {
            Renderer surface = warning.GetComponentInChildren<MeshRenderer>();
            if (surface == null)
                continue;

            surface.GetPropertyBlock(properties);
            properties.SetFloat(Visibility, visibility);
            surface.SetPropertyBlock(properties);
        }
    }

    private IEnumerator FadeSeal()
    {
        const float fadeSeconds = 0.24f;
        GameObject effect = seal;
        Renderer surface = effect.GetComponentInChildren<MeshRenderer>();
        float startedAt = Time.time;
        while (effect != null && Time.time - startedAt < fadeSeconds)
        {
            surface.GetPropertyBlock(properties);
            properties.SetFloat(Visibility, 1f - (Time.time - startedAt) / fadeSeconds);
            surface.SetPropertyBlock(properties);
            yield return null;
        }
        if (effect != null)
            Destroy(effect);
        seal = null;
    }

    private GameObject SpawnSurface(GameObject prefab, Vector3 position, float width = 1f)
    {
        GameObject effect = Instantiate(prefab, position, Quaternion.identity);
        effect.transform.localScale = new Vector3(width, 1f, width);
        boundary.ApplyClip(effect);
        Light light = effect.GetComponentInChildren<Light>();
        if (width < 1f && light != null)
            light.range *= width;
        Renderer surface = effect.GetComponentInChildren<MeshRenderer>();
        if (surface != null)
        {
            properties.Clear();
            properties.SetFloat(StartedAt, Time.timeSinceLevelLoad);
            Bounds floor = boundary.SurfaceBounds(position);
            Vector3 size = surface.transform.lossyScale;
            properties.SetVector(FloorClip, new Vector4(
                (floor.min.x - position.x) / size.x + 0.5f, (floor.min.z - position.z) / size.y + 0.5f,
                (floor.max.x - position.x) / size.x + 0.5f, (floor.max.z - position.z) / size.y + 0.5f));
            surface.SetPropertyBlock(properties);
        }
        return effect;
    }

    private void SelectZones()
    {
        encounter.GetLivingEnemies(enemies);
        zones.Clear();
        while (zones.Count < MaxZones)
        {
            float closest = RangeSquared;
            Vector3? center = null;
            foreach (Health enemy in enemies)
            {
                Vector3 position = enemy.transform.position;
                float distance = GroundDistanceSquared(transform.position, position);
                if (distance > closest || (center.HasValue && distance == closest) ||
                    IsCovered(position) || !boundary.TryFloor(position, out Vector3 ground))
                    continue;

                closest = distance;
                center = ground;
            }

            if (!center.HasValue)
                break;
            zones.Add(center.Value);
        }
    }

    private void ApplyStormDamage()
    {
        encounter.GetLivingEnemies(enemies);
        foreach (Health enemy in enemies)
        {
            if (enemy != null && IsCovered(enemy.transform.position))
                enemy.TryApplyDamage(DamagePerTick);
        }
    }

    private bool IsCovered(Vector3 position)
    {
        foreach (Vector3 zone in zones)
        {
            if (Mathf.Abs(zone.y - position.y) <= 2f &&
                GroundDistanceSquared(zone, position) <= RadiusSquared && boundary.CanReach(zone, position))
                return true;
        }
        return false;
    }

    private static float GroundDistanceSquared(Vector3 a, Vector3 b)
    {
        float x = a.x - b.x;
        float z = a.z - b.z;
        return x * x + z * z;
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
        if (seal != null)
            Destroy(seal);
        seal = null;
        ClearEffects(warnings);
        while (falling.TryDequeue(out var strike))
            Destroy(strike.Effect);
        zones.Clear();
    }

    private void ClearEffects(List<GameObject> effects)
    {
        foreach (GameObject effect in effects)
            Destroy(effect);
        effects.Clear();
    }

    private static void Play(AudioClip clip, Vector3 position)
    {
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, position, 0.55f);
    }
}
