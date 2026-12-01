using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;

public sealed class EncounterRunner : MonoBehaviour
{
    public const string PlaytestStartWaveKey = "EncounterForge.StartWaveIndex";

    public enum EncounterStatus { Active, Cleared, Failed, Waiting }
    public enum StartMode { OnSceneStart, OnPlayerEnterTrigger, Manual }

    [Serializable] public sealed class WaveEvent : UnityEvent<int> { }

    [Serializable]
    public struct SpawnPoint
    {
        public string id;
        public Transform transform;
        [Tooltip("Optional tag, so spawn rules can pick from a group such as Flank.")] public string group;
    }

    private struct PendingSpawn
    {
        public EncounterDefinition.Spawn Definition;
        public Vector3 Position;
        public string MarkerName;
        public float SpawnAt;
        public int SequenceNumber;
    }

    [SerializeField] private EncounterDefinition encounter;
    [SerializeField] private CharacterController player;
    [SerializeField] private Transform spawnA;
    [SerializeField] private Transform spawnB;
    [SerializeField] private List<SpawnPoint> spawnPoints = new();
    [SerializeField] private GameObject clearedMessage;

    [Header("Flow")]
    [SerializeField] private StartMode startMode = StartMode.OnSceneStart;
    [SerializeField, Tooltip("Active while the encounter runs: doors, barriers, arena locks.")] private GameObject[] gates = Array.Empty<GameObject>();
    [SerializeField] private UnityEvent onEncounterStarted = new();
    [SerializeField] private WaveEvent onWaveStarted = new();
    [SerializeField] private WaveEvent onWaveCleared = new();
    [SerializeField] private UnityEvent onEncounterCleared = new();
    [SerializeField] private UnityEvent onEncounterFailed = new();

    [Header("Difficulty and spawn rules")]
    [SerializeField] private EncounterDefinition.DifficultyLevel difficulty = EncounterDefinition.DifficultyLevel.Normal;
    [SerializeField] private bool smartSpawnsEnabled = true;

    private readonly List<(EnemyController Controller, Health Health, string Label)> activeEnemies = new();
    private readonly List<PendingSpawn> pendingSpawns = new();
    private Health playerHealth;
    private EncounterDebugLog debugLog;
    private int nextWaveIndex;
    private int activeWaveIndex = -1;
    private float waveStartedAt;
    private float nextWaveStartsAt = -1f;
    private int spawnedSerial;
    private bool begun;
    private bool initialized;
    private bool beginRequested;
    private readonly System.Random random = new();

    internal static bool DebugEnabled => Application.isEditor || Debug.isDebugBuild;
    internal IReadOnlyList<string> RecentEvents => debugLog?.Entries ?? Array.Empty<string>();
    internal int DebugRevision => debugLog?.Revision ?? 0;
    internal bool WaitingForDeathAnimations { get; private set; }
    internal string FailureReason { get; private set; }
    internal float PendingWaveDelay => nextWaveStartsAt > 0f ? Mathf.Max(0f, nextWaveStartsAt - Time.time) : 0f;
    internal int PendingSpawnsCount => pendingSpawns.Count;
    internal string CurrentWaveName =>
        encounter != null && activeWaveIndex >= 0 && activeWaveIndex < encounter.Waves.Count
            ? encounter.Waves[activeWaveIndex].DisplayName(activeWaveIndex)
            : "";

    public StartMode Mode => startMode;
    public bool HasBegun => begun;
    public bool GatesClosed { get; private set; }
    public EncounterTelemetry Telemetry { get; private set; }
    public EncounterDefinition.DifficultyLevel Difficulty { get => difficulty; set => difficulty = value; }
    public bool SmartSpawnsEnabled { get => smartSpawnsEnabled; set => smartSpawnsEnabled = value; }
    public Health PlayerHealth => playerHealth;
    public Transform PlayerAnchor => player != null ? player.transform : null;

    // Raised with a short description at each flow step, for in-game showcase panels and tools.
    public event Action<string> FlowEvent;

    public int CurrentWave { get; private set; }
    public int EnemiesRemaining { get; private set; }
    public EncounterStatus Status { get; private set; } = EncounterStatus.Waiting;
    public bool IsComplete => Status == EncounterStatus.Cleared;
    public EncounterDefinition Definition => encounter;
    public IReadOnlyList<SpawnPoint> DynamicSpawnPoints => spawnPoints;

    internal void GetLivingEnemies(List<Health> results)
    {
        results.Clear();
        foreach (var enemy in activeEnemies)
        {
            if (enemy.Controller != null && enemy.Health != null && !enemy.Health.IsDepleted)
                results.Add(enemy.Health);
        }
    }

    internal (string Label, EnemyController.CombatState State, int HP, int MaxHP) InspectEnemy()
    {
        (string, EnemyController.CombatState, int, int) dying = default;
        foreach (var enemy in activeEnemies)
        {
            if (enemy.Controller == null || enemy.Health == null)
                continue;

            var state = enemy.Controller.CurrentState;
            var inspection = (enemy.Label, state, enemy.Health.Current, enemy.Health.Max);
            if (!enemy.Health.IsDepleted)
                return inspection;
            if (state == EnemyController.CombatState.Dying && dying.Item1 == null)
                dying = inspection;
        }

        return dying;
    }

    public Transform GetSpawnMarker(EncounterDefinition.SpawnMarker marker) =>
        GetSpawnMarker(EncounterDefinition.LegacyMarkerId(marker));

    public Transform GetSpawnMarker(string id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            string trimmed = id.Trim();
            if (spawnPoints != null)
            {
                for (int i = 0; i < spawnPoints.Count; i++)
                {
                    if (string.Equals(spawnPoints[i].id?.Trim(), trimmed, StringComparison.OrdinalIgnoreCase) &&
                        spawnPoints[i].transform != null)
                        return spawnPoints[i].transform;
                }
            }

            if (string.Equals(trimmed, "Spawn A", StringComparison.OrdinalIgnoreCase))
                return spawnA;
            if (string.Equals(trimmed, "Spawn B", StringComparison.OrdinalIgnoreCase))
                return spawnB;
        }

        return null;
    }

    public List<(string Id, Transform Marker)> GetAllSpawnMarkers()
    {
        var result = new List<(string, Transform)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (spawnPoints != null)
        {
            for (int i = 0; i < spawnPoints.Count; i++)
            {
                string id = spawnPoints[i].id?.Trim();
                if (!string.IsNullOrEmpty(id) && seen.Add(id))
                    result.Add((id, spawnPoints[i].transform));
            }
        }

        if (spawnA != null && seen.Add("Spawn A"))
            result.Add(("Spawn A", spawnA));
        if (spawnB != null && seen.Add("Spawn B"))
            result.Add(("Spawn B", spawnB));

        return result;
    }

    private void Start()
    {
        if (DebugEnabled)
            debugLog = new EncounterDebugLog();

        if (clearedMessage != null)
            clearedMessage.SetActive(false);
        SetGates(false);

        playerHealth = player != null ? player.GetComponent<Health>() : null;
        if (encounter == null || encounter.Waves.Count == 0 || playerHealth == null)
        {
            Fail("An encounter requires waves and a player with Health.");
            return;
        }

        initialized = true;
        int startWave = 0;
        bool playtestJump = false;
#if UNITY_EDITOR
        int overrideWave = UnityEditor.SessionState.GetInt(PlaytestStartWaveKey, -1);
        if (overrideWave >= 0)
        {
            UnityEditor.SessionState.EraseInt(PlaytestStartWaveKey);
            startWave = Mathf.Clamp(overrideWave, 0, encounter.Waves.Count - 1);
            playtestJump = true;
            if (startWave > 0)
                debugLog?.Record($"Playtest jump: starting at Wave {startWave + 1}.");
        }
#endif

        nextWaveIndex = startWave;
        if (startMode == StartMode.OnSceneStart || playtestJump || beginRequested)
            BeginEncounter();
        else
            debugLog?.Record(startMode == StartMode.OnPlayerEnterTrigger
                ? "Waiting for the player to enter the start trigger."
                : "Waiting for Begin().");
    }

    // Starts the encounter. Safe to call early (before Start) or more than once.
    public void Begin()
    {
        if (begun)
            return;

        if (!initialized)
        {
            beginRequested = true;
            return;
        }

        if (Status != EncounterStatus.Failed)
            BeginEncounter();
    }

    private void BeginEncounter()
    {
        begun = true;
        Status = EncounterStatus.Active;
        Telemetry = new EncounterTelemetry(encounter.name, difficulty.ToString());
        debugLog?.Track(playerHealth, "Player");
        playerHealth.Changed += OnPlayerHealthChanged;
        lastPlayerHp = playerHealth.Current;
        SetGates(true);
        Flow("Encounter started.");
        onEncounterStarted.Invoke();
        BeginOrScheduleWave(nextWaveIndex);
    }

    private int lastPlayerHp;

    private void OnPlayerHealthChanged()
    {
        int lost = lastPlayerHp - playerHealth.Current;
        lastPlayerHp = playerHealth.Current;
        if (lost > 0)
            Telemetry?.AddPlayerDamage(lost);
    }

    private void SetGates(bool closed)
    {
        GatesClosed = closed;
        if (gates == null)
            return;

        foreach (GameObject gate in gates)
        {
            if (gate != null)
                gate.SetActive(closed);
        }
    }

    private void Flow(string message)
    {
        debugLog?.Record(message);
        FlowEvent?.Invoke(message);
    }

    private void Update()
    {
        if (!begun)
            return;

        if (playerHealth == null || playerHealth.IsDepleted)
        {
            Fail(playerHealth == null ? "Player is missing." : "Player defeated.", logError: false);
            return;
        }

        if (nextWaveStartsAt > 0f && Time.time >= nextWaveStartsAt)
        {
            nextWaveStartsAt = -1f;
            StartWaveNow(nextWaveIndex);
            if (Status == EncounterStatus.Failed)
                return;
        }

        ProcessPendingSpawns();

        int livingEnemies = 0;
        bool playingDeath = false;
        foreach (var enemy in activeEnemies)
        {
            if (enemy.Health != null && !enemy.Health.IsDepleted)
                livingEnemies++;
            if (enemy.Controller != null && enemy.Controller.IsPlayingDeath)
                playingDeath = true;
        }
        EnemiesRemaining = livingEnemies + pendingSpawns.Count;
        WaitingForDeathAnimations = EnemiesRemaining == 0 && playingDeath;

        if (nextWaveStartsAt > 0f)
            return;

        bool hasMoreWaves = nextWaveIndex < encounter.Waves.Count;
        if (hasMoreWaves && ShouldAdvanceEarly(livingEnemies))
        {
            var completedWave = encounter.Waves[activeWaveIndex];
            ApplyWaveClearHeal(completedWave);
            Flow($"{completedWave.DisplayName(activeWaveIndex)} advancing early.");
            Telemetry?.EndWave(skippedWave ? "skipped" : "advanced early", playerHealth.Current);
            skippedWave = false;
            onWaveCleared.Invoke(activeWaveIndex + 1);
            BeginOrScheduleWave(nextWaveIndex);
            return;
        }

        if (EnemiesRemaining > 0 || WaitingForDeathAnimations)
            return;

        CleanupDefeatedEnemies();
        if (activeWaveIndex >= 0 && activeWaveIndex < encounter.Waves.Count)
        {
            var finishedWave = encounter.Waves[activeWaveIndex];
            ApplyWaveClearHeal(finishedWave);
            Flow($"{finishedWave.DisplayName(activeWaveIndex)} completed.");
            Telemetry?.EndWave(skippedWave ? "skipped" : "cleared", playerHealth.Current);
            skippedWave = false;
            onWaveCleared.Invoke(activeWaveIndex + 1);
        }

        if (!hasMoreWaves)
        {
            Status = EncounterStatus.Cleared;
            if (clearedMessage != null)
                clearedMessage.SetActive(true);
            SetGates(false);
            Flow("Encounter cleared.");
            Telemetry?.Finish("cleared", playerHealth.Current);
            onEncounterCleared.Invoke();
            enabled = false;
            return;
        }

        BeginOrScheduleWave(nextWaveIndex);
    }

    private bool ShouldAdvanceEarly(int livingEnemies)
    {
        if (activeWaveIndex < 0 || activeWaveIndex >= encounter.Waves.Count || pendingSpawns.Count > 0)
            return false;

        var wave = encounter.Waves[activeWaveIndex];
        return wave.AdvanceMode switch
        {
            EncounterDefinition.WaveAdvanceMode.RemainingAtOrBelow => livingEnemies <= wave.RemainingThreshold,
            EncounterDefinition.WaveAdvanceMode.AfterSeconds => (Time.time - waveStartedAt) >= wave.TimedAdvanceSeconds,
            _ => false
        };
    }

    private void ApplyWaveClearHeal(EncounterDefinition.Wave wave)
    {
        if (wave == null || wave.HealPlayerOnClear <= 0 || playerHealth == null)
            return;

        int healed = playerHealth.Heal(wave.HealPlayerOnClear);
        if (healed > 0)
            debugLog?.Record($"Player recovered +{healed} HP.");
    }

    private void BeginOrScheduleWave(int waveIndex)
    {
        var wave = encounter.Waves[waveIndex];
        if (wave == null || wave.Spawns.Count == 0)
        {
            Fail($"Wave {waveIndex + 1} requires at least one enemy spawn.");
            return;
        }

        if (wave.StartDelay > 0f)
        {
            nextWaveStartsAt = Time.time + wave.StartDelay;
            debugLog?.Record($"{wave.DisplayName(waveIndex)} starting in {wave.StartDelay:0.0}s.");
            return;
        }

        StartWaveNow(waveIndex);
    }

    private void StartWaveNow(int waveIndex)
    {
        var wave = encounter.Waves[waveIndex];
        if (wave == null || wave.Spawns.Count == 0)
        {
            Fail($"Wave {waveIndex + 1} requires at least one enemy spawn.");
            return;
        }

        var scheduled = new List<PendingSpawn>();
        float now = Time.time;

        for (int i = 0; i < wave.Spawns.Count; i++)
        {
            var spawn = wave.Spawns[i];
            if (spawn?.Prefab == null)
            {
                Fail($"Wave {waveIndex + 1}, spawn {i + 1} needs an enemy prefab.");
                return;
            }

            if (!spawn.Prefab.HasValidConfiguration)
            {
                Fail($"Wave {waveIndex + 1}, spawn {i + 1} has an invalid enemy configuration on {spawn.Prefab.name}.");
                return;
            }

            string markerId = spawn.EffectiveSpawnPointId;
            Transform marker = GetSpawnMarker(markerId);
            var agent = spawn.Prefab.GetComponent<NavMeshAgent>();
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            if (smartSpawnsEnabled && spawn.HasSpawnRules)
            {
                Transform picked = PickRuledMarker(spawn, filter, markerId, out string pickedId);
                if (picked != null)
                {
                    marker = picked;
                    markerId = pickedId;
                }
            }

            if (marker == null)
            {
                Fail($"Wave {waveIndex + 1}, spawn {i + 1} has no assigned scene marker '{markerId}'.");
                return;
            }

            if (!NavMesh.SamplePosition(marker.position, out NavMeshHit baseHit, 0.5f, filter))
            {
                Fail($"Wave {waveIndex + 1}, {marker.name} is outside the baked NavMesh.");
                return;
            }

            int count = EncounterForecast.TieredCount(spawn.Count, encounter.Difficulty.Get(difficulty));
            for (int c = 0; c < count; c++)
            {
                Vector3 pos = baseHit.position;
                if (count > 1 && spawn.SpreadRadius > 0.01f)
                {
                    float angle = (Mathf.PI * 2f * c) / count;
                    Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * spawn.SpreadRadius;
                    if (NavMesh.SamplePosition(baseHit.position + offset, out NavMeshHit spreadHit, spawn.SpreadRadius + 0.5f, filter))
                        pos = spreadHit.position;
                }

                scheduled.Add(new PendingSpawn
                {
                    Definition = spawn,
                    Position = pos,
                    MarkerName = markerId,
                    SpawnAt = now + spawn.SpawnDelay + c * spawn.StaggerInterval,
                    SequenceNumber = ++spawnedSerial
                });
            }
        }

        activeWaveIndex = waveIndex;
        nextWaveIndex = waveIndex + 1;
        CurrentWave = waveIndex + 1;
        waveStartedAt = now;
        Telemetry?.BeginWave(wave.DisplayName(waveIndex));
        Flow($"{wave.DisplayName(waveIndex)} started.");
        onWaveStarted.Invoke(waveIndex + 1);

        pendingSpawns.AddRange(scheduled);
        ProcessPendingSpawns();
        EnemiesRemaining = CountLivingEnemies() + pendingSpawns.Count;
    }

    private void ProcessPendingSpawns()
    {
        if (pendingSpawns.Count == 0)
            return;

        float now = Time.time;
        for (int i = pendingSpawns.Count - 1; i >= 0; i--)
        {
            if (pendingSpawns[i].SpawnAt > now)
                continue;

            SpawnEnemy(pendingSpawns[i]);
            pendingSpawns.RemoveAt(i);
        }
    }

    private void SpawnEnemy(PendingSpawn entry)
    {
        var spawn = entry.Definition;
        var prefab = spawn.Prefab;
        var enemy = Instantiate(prefab, entry.Position, transform.rotation * prefab.transform.localRotation, transform);
        enemy.Initialize(player);
        var tier = encounter.Difficulty.Get(difficulty);
        bool tiered = !Mathf.Approximately(tier.HealthMultiplier, 1f) || !Mathf.Approximately(tier.DamageMultiplier, 1f);
        if (spawn.UseStatOverrides || tiered)
        {
            enemy.ApplySpawnOverrides(
                spawn.HealthMultiplier * tier.HealthMultiplier,
                spawn.DamageMultiplier * tier.DamageMultiplier,
                spawn.SpeedMultiplier,
                spawn.ScaleMultiplier,
                spawn.UseStatOverrides ? spawn.VariantLabel : null);
        }

        var health = enemy.GetComponent<Health>();
        string label = null;
        if (debugLog != null)
        {
            label = $"{enemy.DebugLabel(prefab.name)} #{entry.SequenceNumber}";
            debugLog.Track(health, label);
            debugLog.Record($"{label} spawned at {entry.MarkerName}.");
        }
        activeEnemies.Add((enemy, health, label));
        Telemetry?.AddSpawned();
        health.Changed += () =>
        {
            if (health.IsDepleted)
                Telemetry?.AddKill();
        };
    }

    private int CountLivingEnemies()
    {
        int living = 0;
        foreach (var enemy in activeEnemies)
        {
            if (enemy.Health != null && !enemy.Health.IsDepleted)
                living++;
        }
        return living;
    }

    private void CleanupDefeatedEnemies()
    {
        for (int i = activeEnemies.Count - 1; i >= 0; i--)
        {
            var enemy = activeEnemies[i];
            debugLog?.Untrack(enemy.Health);
            if (enemy.Controller != null)
            {
                enemy.Controller.gameObject.SetActive(false);
                Destroy(enemy.Controller.gameObject);
            }
            activeEnemies.RemoveAt(i);
        }
    }

    private void OnDisable()
    {
        debugLog?.StopTracking();
        if (playerHealth != null)
            playerHealth.Changed -= OnPlayerHealthChanged;
        // Leaving Play Mode mid-run still saves what was recorded.
        if (begun && Status == EncounterStatus.Active)
            Telemetry?.Finish("aborted", playerHealth != null ? playerHealth.Current : 0);
    }

    private bool skippedWave;

    // Playtest controls. They only act on a running encounter and are meant for Editor and development builds.
    public void DebugKillAll()
    {
        if (!begun || Status != EncounterStatus.Active)
            return;

        pendingSpawns.Clear();
        foreach (var enemy in activeEnemies)
        {
            if (enemy.Health != null && !enemy.Health.IsDepleted)
                enemy.Health.TryApplyDamage(enemy.Health.Current);
        }
        Flow("Playtest: killed all enemies.");
    }

    public void DebugSkipWave()
    {
        if (!begun || Status != EncounterStatus.Active)
            return;

        skippedWave = true;
        nextWaveStartsAt = -1f;
        DebugKillAll();
        Flow("Playtest: skipped wave.");
    }

    public void DebugRestartWave()
    {
        if (!begun || Status != EncounterStatus.Active || activeWaveIndex < 0)
            return;

        pendingSpawns.Clear();
        nextWaveStartsAt = -1f;
        CleanupDefeatedEnemies();
        Telemetry?.EndWave("restarted", playerHealth.Current);
        Flow("Playtest: restarted wave.");
        StartWaveNow(activeWaveIndex);
    }

    public void DebugSetGodMode(bool on)
    {
        if (playerHealth != null)
            playerHealth.Invulnerable = on;
    }

    public bool GodMode => playerHealth != null && playerHealth.Invulnerable;

    // Chooses a marker for a spawn that has rules: a group (or the fixed marker) filtered by distance, path and sight.
    private Transform PickRuledMarker(EncounterDefinition.Spawn spawn, NavMeshQueryFilter filter, string fallbackId, out string pickedId)
    {
        pickedId = fallbackId;
        var candidates = new List<EncounterSpawnSelector.Candidate>();
        var markers = new List<Transform>();
        var ids = new List<string>();
        foreach (var entry in GetAllSpawnMarkers())
        {
            if (entry.Marker == null)
                continue;

            bool inGroup = spawn.SpawnGroup.Length == 0
                ? string.Equals(entry.Id, fallbackId, StringComparison.OrdinalIgnoreCase)
                : MarkerInGroup(entry.Id, spawn.SpawnGroup);
            if (!inGroup)
                continue;

            candidates.Add(new EncounterSpawnSelector.Candidate { Id = entry.Id, Position = entry.Marker.position });
            markers.Add(entry.Marker);
            ids.Add(entry.Id);
        }

        if (candidates.Count == 0)
            return null;

        var result = EncounterSpawnSelector.Pick(candidates, player.transform.position, spawn, filter, random);
        if (result.Index < 0)
            return null;

        pickedId = ids[result.Index];
        Flow($"Smart spawn: {pickedId} ({result.Reason}).");
        return markers[result.Index];
    }

    private bool MarkerInGroup(string id, string group)
    {
        if (spawnPoints == null)
            return false;

        foreach (var point in spawnPoints)
        {
            if (string.Equals(point.id?.Trim(), id, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(point.group?.Trim(), group, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    private void Fail(string reason, bool logError = true)
    {
        Status = EncounterStatus.Failed;
        FailureReason = reason;
        WaitingForDeathAnimations = false;
        nextWaveStartsAt = -1f;
        pendingSpawns.Clear();
        debugLog?.Record($"Encounter failed: {reason}");
        if (logError)
            Debug.LogError(reason, this);
        if (begun)
        {
            SetGates(false);
            Telemetry?.Finish("failed", playerHealth != null ? playerHealth.Current : 0);
            FlowEvent?.Invoke($"Encounter failed: {reason}");
            onEncounterFailed.Invoke();
        }
        enabled = false;
    }
}
