using System.Text;
using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class EncounterDebugOverlay : MonoBehaviour
{
    [SerializeField] private EncounterRunner runner;
    [SerializeField] private GameObject panel;
    [SerializeField] private UnityEngine.UI.Text readout;

    private int previousWave = -1;
    private int previousTotal = -1;
    private int previousRemaining = -1;
    private int previousPendingSpawns = -1;
    private int previousDelayTenths = -1;
    private int previousRevision = -1;
    private EncounterRunner.EncounterStatus previousStatus;
    private bool previouslyWaiting;
    private (string, EnemyController.CombatState, int, int) previousEnemy;
    private readonly StringBuilder text = new();
    private RectTransform panelRect;

    private void Awake()
    {
        if (!EncounterRunner.DebugEnabled)
        {
            if (panel != null)
                panel.SetActive(false);
            enabled = false;
            return;
        }

        if (runner == null || panel == null || readout == null)
        {
            Debug.LogError("The encounter debug overlay requires a runner, panel, and text readout.", this);
            enabled = false;
            return;
        }

        panelRect = panel.GetComponent<RectTransform>();
        panel.SetActive(true);
    }

    private void LateUpdate()
    {
        int wave = runner.CurrentWave;
        int total = runner.Definition?.Waves.Count ?? 0;
        int remaining = runner.EnemiesRemaining;
        int pendingSpawns = runner.PendingSpawnsCount;
        int delayTenths = Mathf.CeilToInt(runner.PendingWaveDelay * 10f);
        var status = runner.Status;
        int revision = runner.DebugRevision;
        bool waiting = runner.WaitingForDeathAnimations;
        var enemy = runner.InspectEnemy();
        if (wave == previousWave && total == previousTotal && remaining == previousRemaining &&
            pendingSpawns == previousPendingSpawns && delayTenths == previousDelayTenths &&
            status == previousStatus && revision == previousRevision && waiting == previouslyWaiting &&
            enemy == previousEnemy)
            return;

        previousWave = wave;
        previousTotal = total;
        previousRemaining = remaining;
        previousPendingSpawns = pendingSpawns;
        previousDelayTenths = delayTenths;
        previousStatus = status;
        previousRevision = revision;
        previouslyWaiting = waiting;
        previousEnemy = enemy;

        string progress = status switch
        {
            EncounterRunner.EncounterStatus.Failed => runner.FailureReason,
            EncounterRunner.EncounterStatus.Cleared => "All waves complete.",
            EncounterRunner.EncounterStatus.Waiting => "Waiting for the player to enter the arena.",
            _ when delayTenths > 0 => $"Next wave in {delayTenths / 10f:0.0}s.",
            _ when waiting => "Waiting for death animations.",
            _ when pendingSpawns > 0 => $"Spawning {pendingSpawns} reinforcement(s) ({remaining} total).",
            _ when remaining == 1 => "Waiting for 1 living enemy.",
            _ when remaining > 1 => $"Waiting for {remaining} living enemies.",
            _ => "Preparing the wave."
        };
        text.Clear();
        string waveLabel = runner.CurrentWaveName;
        string header = string.IsNullOrEmpty(waveLabel) || waveLabel == $"Wave {wave}"
            ? $"Wave {wave} / {total}"
            : $"Wave {wave} / {total} · {waveLabel}";
        text.AppendLine(header);
        text.AppendLine($"Enemies remaining: {remaining}");
        text.AppendLine($"Status: {status}");
        text.AppendLine($"Wave progress: {progress}");
        if (enemy.Label == null)
        {
            text.AppendLine("Inspecting: None");
        }
        else
        {
            string state = enemy.State == EnemyController.CombatState.WindingUp ? "Winding up" : enemy.State.ToString();
            text.AppendLine($"Inspecting: {enemy.Label} | {enemy.HP}/{enemy.MaxHP} HP | {state}");
        }
        text.AppendLine();
        text.Append("Recent events");
        foreach (string entry in runner.RecentEvents)
            text.Append('\n').Append(entry);

        readout.text = text.ToString();
        panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Ceil(readout.preferredHeight) + readout.rectTransform.offsetMin.y - readout.rectTransform.offsetMax.y);
    }
}
