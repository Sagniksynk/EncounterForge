using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-30)]
[RequireComponent(typeof(PlayerInput), typeof(Health))]
public sealed class PlayerElement : MonoBehaviour
{
    public enum Element { Fire, Ice }
    public enum IceAttack { Spikes, Nova }

    private PlayerFireRain fireRain;
    private PlayerIceSpikes iceSpikes;
    private PlayerIceNova iceNova;
    private Health health;
    private InputAction swap;
    private InputAction spikesKey;
    private InputAction novaKey;

    public Element Current { get; private set; }
    public IceAttack CurrentIce { get; private set; }
    public event Action Changed;

    internal bool IsCasting => (fireRain != null && fireRain.IsCasting) || (iceSpikes != null && iceSpikes.IsCasting) ||
                               (iceNova != null && iceNova.IsCasting);

    internal float ReadyAt => Current == Element.Fire
        ? (fireRain != null ? fireRain.ReadyAt : 0f)
        : CurrentIce == IceAttack.Spikes
            ? (iceSpikes != null ? iceSpikes.ReadyAt : 0f)
            : (iceNova != null ? iceNova.ReadyAt : 0f);

    private void Awake()
    {
        fireRain = GetComponent<PlayerFireRain>();
        iceSpikes = GetComponent<PlayerIceSpikes>();
        iceNova = GetComponent<PlayerIceNova>();
        health = GetComponent<Health>();
    }

    private void Start()
    {
        InputActionAsset actions = GetComponent<PlayerInput>().actions;
        swap = actions?.FindAction("Player/SwapElement");
        spikesKey = actions?.FindAction("Player/IceAttack1");
        novaKey = actions?.FindAction("Player/IceAttack2");
        if (swap != null && spikesKey != null && novaKey != null)
            return;

        Debug.LogError("Element swap requires the SwapElement, IceAttack1 and IceAttack2 input actions.", this);
        enabled = false;
    }

    private void Update()
    {
        if (health.IsDepleted || IsCasting)
            return;

        if (swap.enabled && swap.WasPressedThisFrame())
        {
            Current = Current == Element.Fire ? Element.Ice : Element.Fire;
            Changed?.Invoke();
        }
        else if (Current == Element.Ice)
        {
            IceAttack? pick = spikesKey.enabled && spikesKey.WasPressedThisFrame() ? IceAttack.Spikes
                : novaKey.enabled && novaKey.WasPressedThisFrame() ? IceAttack.Nova
                : null;
            if (pick.HasValue && pick.Value != CurrentIce)
            {
                CurrentIce = pick.Value;
                Changed?.Invoke();
            }
        }
    }
}
