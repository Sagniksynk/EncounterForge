using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Ice attack 2: the Knight charges both hands, slams them into the floor, and a crown of ice spikes erupts outward.
[DefaultExecutionOrder(-25)]
[RequireComponent(typeof(CharacterController), typeof(PlayerInput), typeof(Health))]
public sealed class PlayerIceNova : MonoBehaviour
{
    internal const float SlamSeconds = 0.85f;
    internal const float RecoverySeconds = 0.55f;
    internal const float Cooldown = 6f;
    private const float Radius = 3f;
    private const float NovaLifetime = 5f;
    private const float ClipInset = 0.9f;
    private const float ClipMeshInset = 1.5f;
    private const float WaveSpeed = 16f;
    private const float ShatterAfterFreeze = 1.9f;

    [SerializeField] private EncounterRunner encounter;
    [SerializeField] private ArenaSpellBoundary boundary;
    [SerializeField] private Transform leftHand;
    [SerializeField] private Transform rightHand;
    [SerializeField] private GameObject chargePrefab;
    [SerializeField] private GameObject novaPrefab;
    [SerializeField] private AudioClip chargeSound;
    [SerializeField] private AudioClip slamSound;
    [SerializeField] private Material frozenMaterial;
    [SerializeField] private GameObject freezeFxPrefab;
    [SerializeField] private GameObject bodyShatterPrefab;

    private readonly List<GameObject> transient = new();
    private readonly List<Health> enemies = new();
    private CharacterController controller;
    private PlayerMeleeAttack melee;
    private PlayerGuard guard;
    private PlayerElement element;
    private Health health;
    private InputAction cast;
    private Coroutine sequence;
    private int lastHealth;
    private float readyAt;
    private bool slammed;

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
        if (cast != null && encounter != null && boundary != null && leftHand != null && rightHand != null &&
            chargePrefab != null && novaPrefab != null)
            return;

        Debug.LogError("Ice Nova requires its input action, arena references, hand bones and effect prefabs.", this);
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
            element == null || element.Current != PlayerElement.Element.Ice || element.CurrentIce != PlayerElement.IceAttack.Nova ||
            health.IsDepleted || !controller.isGrounded || encounter.Status != EncounterRunner.EncounterStatus.Active ||
            (guard != null && guard.IsHeld) || (melee != null && melee.IsRecovering))
            return;

        sequence = StartCoroutine(Cast());
    }

    private IEnumerator Cast()
    {
        IsCasting = true;
        slammed = false;
        CastStarted?.Invoke();
        Play(chargeSound, transform.position);
        foreach (Transform hand in new[] { leftHand, rightHand })
            transient.Add(Instantiate(chargePrefab, hand.position, hand.rotation, hand));

        yield return new WaitForSeconds(SlamSeconds);

        slammed = true;
        ClearTransient();
        if (boundary.TryFloor(transform.position, out Vector3 centre))
        {
            GameObject nova = Instantiate(novaPrefab, centre, Quaternion.identity);
            boundary.ApplyClip(nova, ClipInset, ClipMeshInset);
            Destroy(nova, NovaLifetime);
            Play(slamSound, centre);
            OnNovaImpact(centre, Radius);
        }

        readyAt = Time.time + Cooldown;
        yield return new WaitForSeconds(RecoverySeconds);
        IsCasting = false;
        sequence = null;
    }

    // Enemies inside the crown freeze as the wave reaches them, then shatter when the crown breaks (ShatterAfterFreeze).
    // Enemies behind the pillar are spared, the same cover rule as Ice Spikes.
    private void OnNovaImpact(Vector3 centre, float radius)
    {
        encounter.GetLivingEnemies(enemies);
        foreach (Health enemy in enemies)
        {
            Vector3 position = enemy.transform.position;
            Vector3 offset = position - centre;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > radius || !boundary.CanReach(centre, position))
                continue;

            var freeze = enemy.GetComponent<EnemyFreeze>();
            if (freeze == null)
                freeze = enemy.gameObject.AddComponent<EnemyFreeze>();
            float freezeAt = distance / WaveSpeed;
            freeze.Begin(boundary, freezeAt, freezeAt + ShatterAfterFreeze, frozenMaterial, freezeFxPrefab, bodyShatterPrefab);
        }

        enemies.Clear();
    }

    private void OnHealthChanged()
    {
        if (health.IsDepleted || (IsCasting && !slammed && health.Current < lastHealth))
            CancelCast();
        lastHealth = health.Current;
    }

    private void CancelCast()
    {
        StopAllCoroutines();
        sequence = null;
        IsCasting = false;
        ClearTransient();
    }

    private void ClearTransient()
    {
        foreach (GameObject effect in transient)
        {
            if (effect != null)
                Destroy(effect);
        }

        transient.Clear();
    }

    private static void Play(AudioClip clip, Vector3 position)
    {
        if (clip != null)
            AudioSource.PlayClipAtPoint(clip, position, 0.55f);
    }
}
