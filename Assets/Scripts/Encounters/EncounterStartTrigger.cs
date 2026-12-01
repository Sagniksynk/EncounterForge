using UnityEngine;

// Starts an EncounterRunner (Start Mode: On Player Enter Trigger) when the player walks into this trigger volume.
[RequireComponent(typeof(Collider))]
public sealed class EncounterStartTrigger : MonoBehaviour
{
    [SerializeField] private EncounterRunner runner;
    [SerializeField] private CharacterController player;

    private void Reset() => GetComponent<Collider>().isTrigger = true;

    private void OnTriggerEnter(Collider other)
    {
        if (runner == null || runner.HasBegun)
            return;

        if (player != null ? other == player : other.GetComponentInParent<PlayerMeleeAttack>() != null)
            runner.Begin();
    }
}
