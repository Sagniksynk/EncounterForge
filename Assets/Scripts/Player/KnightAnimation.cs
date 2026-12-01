using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(ArenaPlayerController), typeof(PlayerMeleeAttack), typeof(Health))]
public sealed class KnightAnimation : MonoBehaviour
{
    [SerializeField] private Animator animator;

    private static readonly int Speed = Animator.StringToHash("Speed");
    private static readonly int StrideScale = Animator.StringToHash("StrideScale");
    private static readonly int Grounded = Animator.StringToHash("Grounded");
    private static readonly int Rising = Animator.StringToHash("Rising");
    private static readonly int Attack = Animator.StringToHash("Attack");
    private static readonly int Hit = Animator.StringToHash("Hit");
    private static readonly int Defeated = Animator.StringToHash("Defeated");
    private static readonly int GuardImpact = Animator.StringToHash("Shield Guard.Guard Impact");
    private static readonly int FireRain = Animator.StringToHash("FireRain");
    private static readonly int IceSpikes = Animator.StringToHash("IceSpikes");
    private static readonly int IceNova = Animator.StringToHash("IceNova");

    private CharacterController controller;
    private ArenaPlayerController movement;
    private PlayerMeleeAttack melee;
    private Health health;
    private PlayerGuard guard;
    private PlayerFireRain fireRain;
    private PlayerIceSpikes iceSpikes;
    private PlayerIceNova iceNova;
    private int guardLayer;
    private float guardBlend;
    private int previousHealth;
    private LocomotionFootPlant footPlant;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        movement = GetComponent<ArenaPlayerController>();
        melee = GetComponent<PlayerMeleeAttack>();
        health = GetComponent<Health>();
        guard = GetComponent<PlayerGuard>();
        fireRain = GetComponent<PlayerFireRain>();
        iceSpikes = GetComponent<PlayerIceSpikes>();
        iceNova = GetComponent<PlayerIceNova>();
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            Debug.LogError("Knight animation requires an assigned Animator and controller.", this);
            enabled = false;
            return;
        }
        guardLayer = animator.GetLayerIndex("Shield Guard");
        footPlant = new LocomotionFootPlant(animator, "Locomotion", 0.103f);
    }

    private void OnEnable()
    {
        previousHealth = health.Current;
        animator.SetBool(Defeated, health.IsDepleted);
        health.Changed += OnHealthChanged;
        melee.Swung += OnSwung;
        if (fireRain != null)
            fireRain.CastStarted += OnCastStarted;
        if (iceSpikes != null)
            iceSpikes.CastStarted += OnIceCastStarted;
        if (iceNova != null)
            iceNova.CastStarted += OnIceNovaStarted;
        if (guard != null)
            guard.Blocked += OnBlocked;
    }

    private void OnDisable()
    {
        health.Changed -= OnHealthChanged;
        melee.Swung -= OnSwung;
        if (fireRain != null)
            fireRain.CastStarted -= OnCastStarted;
        if (iceSpikes != null)
            iceSpikes.CastStarted -= OnIceCastStarted;
        if (iceNova != null)
            iceNova.CastStarted -= OnIceNovaStarted;
        if (guard != null)
            guard.Blocked -= OnBlocked;
        if (guardLayer >= 0 && animator != null && animator.isActiveAndEnabled)
            animator.SetLayerWeight(guardLayer, 0f);
        guardBlend = 0f;
    }

    private void Update()
    {
        float speed = movement.AnimationSpeed;
        animator.SetFloat(Speed, speed, 0.055f, Time.deltaTime);
        animator.SetFloat(StrideScale, Mathf.Max(1f, speed / 4.5f));
        animator.SetBool(Grounded, controller.isGrounded);
        animator.SetBool(Rising, controller.velocity.y > 0.1f);
        if (guardLayer < 0)
            return;

        bool held = guard != null && guard.IsHeld;
        float duration = held ? PlayerGuard.RaiseSeconds : 0.18f;
        guardBlend = health.IsDepleted ? 0f : Mathf.MoveTowards(guardBlend, held ? 1f : 0f, Time.deltaTime / duration);
        animator.SetLayerWeight(guardLayer, Mathf.SmoothStep(0f, 1f, guardBlend));
    }

    private void LateUpdate()
    {
        float speed = movement.AnimationSpeed;
        float stance = Mathf.Lerp(0.43f, 0.32f, Mathf.InverseLerp(1.35f, 4.5f, speed));
        footPlant.Apply(controller.isGrounded && !health.IsDepleted, speed, stance);
    }

    private void OnBlocked()
    {
        if (guardLayer >= 0)
            animator.CrossFadeInFixedTime(GuardImpact, 0.04f, guardLayer, 0f);
    }

    private void OnSwung()
    {
        animator.ResetTrigger(Hit);
        animator.SetTrigger(Attack);
    }

    private void OnCastStarted()
    {
        animator.ResetTrigger(Hit);
        animator.ResetTrigger(Attack);
        animator.SetTrigger(FireRain);
    }

    private void OnIceCastStarted()
    {
        animator.ResetTrigger(Hit);
        animator.ResetTrigger(Attack);
        animator.SetTrigger(IceSpikes);
    }

    private void OnIceNovaStarted()
    {
        animator.ResetTrigger(Hit);
        animator.ResetTrigger(Attack);
        animator.SetTrigger(IceNova);
    }

    private void OnHealthChanged()
    {
        animator.SetBool(Defeated, health.IsDepleted);
        if (health.Current < previousHealth)
        {
            animator.ResetTrigger(Attack);
            if (fireRain != null)
                animator.ResetTrigger(FireRain);
            if (iceSpikes != null)
                animator.ResetTrigger(IceSpikes);
            if (iceNova != null)
                animator.ResetTrigger(IceNova);
            if (health.IsDepleted)
                animator.ResetTrigger(Hit);
            else
                animator.SetTrigger(Hit);
        }
        previousHealth = health.Current;
    }
}
