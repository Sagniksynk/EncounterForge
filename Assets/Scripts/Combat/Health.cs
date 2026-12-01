using System;
using UnityEngine;

public sealed class Health : MonoBehaviour
{
    [SerializeField, Min(1)] private int max = 100;

    public int Max => max;
    public int Current { get; private set; }
    public bool IsDepleted => Current == 0;
    public event Action Changed;

    // Playtest tool: while set, damage is ignored (the Encounter Forge god-mode toggle).
    public bool Invulnerable { get; set; }

    private void Awake()
    {
        RestoreFull();
    }

    public bool TryApplyDamage(int amount)
    {
        if (amount <= 0 || IsDepleted || Invulnerable)
            return false;

        Current = Mathf.Max(0, Current - amount);
        Changed?.Invoke();
        return true;
    }

    public int Heal(int amount)
    {
        if (amount <= 0 || IsDepleted || Current >= Max)
            return 0;

        int before = Current;
        Current = Mathf.Min(Max, Current + amount);
        int restored = Current - before;
        if (restored > 0)
            Changed?.Invoke();
        return restored;
    }

    public void InitializeFull(int maxHealth)
    {
        int validMax = Mathf.Max(1, maxHealth);
        if (max == validMax && Current == validMax)
            return;

        max = validMax;
        Current = max;
        Changed?.Invoke();
    }

    public void RestoreFull()
    {
        if (Current == Max)
            return;

        Current = Max;
        Changed?.Invoke();
    }
}
