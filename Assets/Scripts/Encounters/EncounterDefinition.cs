using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Encounter Forge/Encounter")]
public sealed class EncounterDefinition : ScriptableObject
{
    [SerializeField, TextArea(2, 4)] private string notes = "";
    [SerializeField] private Wave[] waves = Array.Empty<Wave>();

    public string Notes => notes;
    public IReadOnlyList<Wave> Waves => waves;

    [SerializeField] private DifficultyProfile difficulty = new();
    public DifficultyProfile Difficulty => difficulty;

    public enum DifficultyLevel { Easy = 0, Normal = 1, Hard = 2 }

    // Multipliers applied at spawn time on top of per-spawn overrides. Normal is neutral by default.
    [Serializable]
    public sealed class DifficultyTier
    {
        [SerializeField, Min(0.1f)] private float healthMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float damageMultiplier = 1f;
        [SerializeField, Min(0f)] private float extraEnemyPercent;

        public DifficultyTier() { }
        public DifficultyTier(float health, float damage, float extraPercent)
        {
            healthMultiplier = health;
            damageMultiplier = damage;
            extraEnemyPercent = extraPercent;
        }

        public float HealthMultiplier => Mathf.Max(0.1f, healthMultiplier);
        public float DamageMultiplier => Mathf.Max(0.1f, damageMultiplier);
        public float ExtraEnemyPercent => Mathf.Max(0f, extraEnemyPercent);
    }

    [Serializable]
    public sealed class DifficultyProfile
    {
        [SerializeField] private DifficultyTier easy = new(0.75f, 0.7f, 0f);
        [SerializeField] private DifficultyTier normal = new(1f, 1f, 0f);
        [SerializeField] private DifficultyTier hard = new(1.35f, 1.3f, 25f);

        public DifficultyTier Get(DifficultyLevel tier) => tier switch
        {
            DifficultyLevel.Easy => easy,
            DifficultyLevel.Hard => hard,
            _ => normal
        };
    }

    public enum SpawnMarker
    {
        [InspectorName("Spawn A")] SpawnA = 0,
        [InspectorName("Spawn B")] SpawnB = 1
    }

    public enum WaveAdvanceMode
    {
        [InspectorName("All Enemies Defeated")] AllDefeated = 0,
        [InspectorName("Remaining Enemies At Or Below")] RemainingAtOrBelow = 1,
        [InspectorName("After Elapsed Seconds")] AfterSeconds = 2
    }

    public static string LegacyMarkerId(SpawnMarker marker) => marker switch
    {
        SpawnMarker.SpawnA => "Spawn A",
        SpawnMarker.SpawnB => "Spawn B",
        _ => "Spawn A"
    };

    [Serializable]
    public sealed class Wave
    {
        [SerializeField] private string waveName = "";
        [SerializeField, Min(0f)] private float startDelay;
        [SerializeField] private WaveAdvanceMode advanceMode = WaveAdvanceMode.AllDefeated;
        [SerializeField, Min(0)] private int remainingThreshold = 1;
        [SerializeField, Min(0.5f)] private float timedAdvanceSeconds = 12f;
        [SerializeField, Min(0)] private int healPlayerOnClear;
        [SerializeField] private Spawn[] spawns = Array.Empty<Spawn>();

        public string WaveName => waveName;
        public float StartDelay => Mathf.Max(0f, startDelay);
        public WaveAdvanceMode AdvanceMode => advanceMode;
        public int RemainingThreshold => Mathf.Max(0, remainingThreshold);
        public float TimedAdvanceSeconds => Mathf.Max(0.5f, timedAdvanceSeconds);
        public int HealPlayerOnClear => Mathf.Max(0, healPlayerOnClear);
        public IReadOnlyList<Spawn> Spawns => spawns;

        public string DisplayName(int index) =>
            string.IsNullOrWhiteSpace(waveName) ? $"Wave {index + 1}" : waveName.Trim();
    }

    [Serializable]
    public sealed class Spawn
    {
        [SerializeField] private EnemyController prefab;
        [SerializeField] private SpawnMarker marker;
        [SerializeField] private string spawnPointId = "";
        [SerializeField, Min(1)] private int count = 1;
        [SerializeField, Min(0f)] private float spawnDelay;
        [SerializeField, Min(0f)] private float staggerInterval;
        [SerializeField, Min(0f)] private float spreadRadius = 0.65f;

        // Smart spawn rules. Used only when a group, a minimum distance or out-of-sight is set.
        [SerializeField] private string spawnGroup = "";
        [SerializeField, Min(0f)] private float minPlayerDistance;
        [SerializeField] private bool preferOutOfSight;
        [SerializeField] private bool requirePathToPlayer = true;

        [SerializeField] private bool useStatOverrides;
        [SerializeField] private string variantLabel = "Elite";
        [SerializeField, Min(0.1f)] private float healthMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float damageMultiplier = 1f;
        [SerializeField, Min(0.1f)] private float speedMultiplier = 1f;
        [SerializeField, Min(0.25f)] private float scaleMultiplier = 1f;

        public EnemyController Prefab => prefab;
        public SpawnMarker Marker => marker;
        public string SpawnPointId => spawnPointId;
        public string EffectiveSpawnPointId =>
            string.IsNullOrWhiteSpace(spawnPointId) ? LegacyMarkerId(marker) : spawnPointId.Trim();
        public int Count => Mathf.Max(1, count);
        public float SpawnDelay => Mathf.Max(0f, spawnDelay);
        public float StaggerInterval => Mathf.Max(0f, staggerInterval);
        public float SpreadRadius => Mathf.Max(0f, spreadRadius);
        public string SpawnGroup => spawnGroup == null ? "" : spawnGroup.Trim();
        public float MinPlayerDistance => Mathf.Max(0f, minPlayerDistance);
        public bool PreferOutOfSight => preferOutOfSight;
        public bool RequirePathToPlayer => requirePathToPlayer;
        public bool HasSpawnRules => SpawnGroup.Length > 0 || MinPlayerDistance > 0f || preferOutOfSight;

        public bool UseStatOverrides => useStatOverrides;
        public string VariantLabel => variantLabel;
        public float HealthMultiplier => useStatOverrides ? Mathf.Max(0.1f, healthMultiplier) : 1f;
        public float DamageMultiplier => useStatOverrides ? Mathf.Max(0.1f, damageMultiplier) : 1f;
        public float SpeedMultiplier => useStatOverrides ? Mathf.Max(0.1f, speedMultiplier) : 1f;
        public float ScaleMultiplier => useStatOverrides ? Mathf.Max(0.25f, scaleMultiplier) : 1f;
    }
}
