using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class DungeonArenaEntrance : MonoBehaviour
{
    [SerializeField] private CharacterController player;
    [SerializeField] private EncounterRunner encounter;
    [SerializeField] private GameObject closedGate;
    [SerializeField] private GameObject arenaCamera;
    [SerializeField] private Transform playtestStart;

    private bool entered;

    private void Start()
    {
#if UNITY_EDITOR
        if (UnityEditor.SessionState.GetInt(EncounterRunner.PlaytestStartWaveKey, -1) >= 0)
        {
            player.enabled = false;
            player.transform.SetPositionAndRotation(playtestStart.position, playtestStart.rotation);
            player.enabled = true;
            BeginEncounter();
        }
#endif
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == player && !entered)
            BeginEncounter();
    }

    private void BeginEncounter()
    {
        entered = true;
        closedGate.SetActive(true);
        arenaCamera.SetActive(true);
        encounter.enabled = true;
    }

    private void LateUpdate()
    {
        if (!entered || !encounter.IsComplete)
            return;

        if (closedGate.activeSelf)
            closedGate.SetActive(false);

        bool inside = player.transform.position.z >= closedGate.transform.position.z;
        if (arenaCamera.activeSelf != inside)
            arenaCamera.SetActive(inside);
    }
}
