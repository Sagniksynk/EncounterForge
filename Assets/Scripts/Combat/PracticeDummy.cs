using UnityEngine;

[RequireComponent(typeof(Health))]
public sealed class PracticeDummy : MonoBehaviour
{
    [SerializeField, Min(0f)] private float refillDelay = 2f;

    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        health.Changed += ScheduleRefill;
        ScheduleRefill();
    }

    private void OnDisable()
    {
        health.Changed -= ScheduleRefill;
        CancelInvoke(nameof(Refill));
    }

    private void ScheduleRefill()
    {
        CancelInvoke(nameof(Refill));
        if (health.IsDepleted)
            Invoke(nameof(Refill), refillDelay);
    }

    private void Refill()
    {
        health.RestoreFull();
    }
}
