using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

internal static class EncounterValidator
{
    public sealed class WaveMetrics
    {
        public int EnemyCount;
        public int MeleeCount;
        public int RangedCount;
        public int EffectiveHP;
        public float ThreatScore;
    }

    public sealed class EncounterMetrics
    {
        public int WaveCount;
        public int TotalEnemies;
        public int MeleeCount;
        public int RangedCount;
        public int TotalEffectiveHP;
        public float TotalThreatScore;
        public int ErrorCount;
        public int WarningCount;
        public readonly List<WaveMetrics> PerWave = new();
    }

    public static EncounterMetrics Evaluate(EncounterDefinition encounter, EncounterRunner runner)
    {
        var metrics = new EncounterMetrics();
        if (encounter == null)
            return metrics;

        metrics.WaveCount = encounter.Waves.Count;
        if (metrics.WaveCount == 0)
            metrics.WarningCount++;

        for (int w = 0; w < encounter.Waves.Count; w++)
        {
            var wave = encounter.Waves[w];
            var wm = new WaveMetrics();
            metrics.PerWave.Add(wm);

            if (wave == null || wave.Spawns.Count == 0)
            {
                metrics.WarningCount++;
                continue;
            }

            for (int s = 0; s < wave.Spawns.Count; s++)
            {
                var spawn = wave.Spawns[s];
                string issue = ValidateSpawn(spawn, w, s, runner, out bool isError);
                if (!string.IsNullOrEmpty(issue))
                {
                    if (isError) metrics.ErrorCount++;
                    else metrics.WarningCount++;
                }

                if (spawn == null || spawn.Prefab == null)
                    continue;

                int count = spawn.Count;
                wm.EnemyCount += count;

                var archetype = spawn.Prefab.Archetype;
                if (archetype != null && archetype.IsValid)
                {
                    int hp = Mathf.Max(1, Mathf.RoundToInt(archetype.MaxHealth * spawn.HealthMultiplier));
                    float dmg = archetype.Ability.Damage * spawn.DamageMultiplier;
                    float cycle = Mathf.Max(0.25f, archetype.Ability.Windup + archetype.Ability.Cooldown);
                    float dps = dmg / cycle;

                    wm.EffectiveHP += hp * count;
                    wm.ThreatScore += (hp * 0.12f + dps * 3.5f) * count;

                    if (archetype.Ability.Type == Ability.AttackType.Ranged)
                        wm.RangedCount += count;
                    else
                        wm.MeleeCount += count;
                }
            }

            metrics.TotalEnemies += wm.EnemyCount;
            metrics.MeleeCount += wm.MeleeCount;
            metrics.RangedCount += wm.RangedCount;
            metrics.TotalEffectiveHP += wm.EffectiveHP;
            metrics.TotalThreatScore += wm.ThreatScore;
        }

        return metrics;
    }

    public static string ValidateSpawn(EncounterDefinition.Spawn spawn, int waveIndex, int spawnIndex, EncounterRunner runner, out bool isError)
    {
        isError = false;
        string entry = $"Wave {waveIndex + 1}, Spawn {spawnIndex + 1}";
        if (spawn == null)
        {
            isError = true;
            return $"{entry} is empty.";
        }

        var messages = new List<string>();
        if (spawn.Prefab == null)
        {
            isError = true;
            messages.Add($"{entry} needs an enemy prefab.");
        }
        else if (!spawn.Prefab.HasValidConfiguration)
        {
            isError = true;
            messages.Add($"{entry}: '{spawn.Prefab.name}' has an invalid archetype/telegraph configuration.");
        }

        if (runner != null)
        {
            string markerId = spawn.EffectiveSpawnPointId;
            Transform marker = runner.GetSpawnMarker(markerId);
            if (marker == null)
            {
                isError = true;
                messages.Add($"{entry} uses '{markerId}', which is not assigned on '{runner.name}'.");
            }
            else if (!IsOnNavMesh(marker.position, spawn.Prefab))
            {
                isError = true;
                messages.Add($"{entry}: marker '{markerId}' is outside the baked NavMesh.");
            }
        }

        if (runner != null && spawn.HasSpawnRules && spawn.Prefab != null)
            ValidateRules(spawn, entry, runner, messages, ref isError);

        return string.Join("\n", messages);
    }

    // Smart spawn rules: the group must have markers, every marker must be able to reach the player, and the
    // minimum distance must be achievable.
    private static void ValidateRules(EncounterDefinition.Spawn spawn, string entry, EncounterRunner runner, List<string> messages, ref bool isError)
    {
        var markers = new List<(string Id, Transform Marker)>();
        foreach (var candidate in runner.GetAllSpawnMarkers())
        {
            if (candidate.Marker == null)
                continue;

            bool inGroup = spawn.SpawnGroup.Length == 0
                ? string.Equals(candidate.Id, spawn.EffectiveSpawnPointId, StringComparison.OrdinalIgnoreCase)
                : GroupOf(runner, candidate.Id).Equals(spawn.SpawnGroup, StringComparison.OrdinalIgnoreCase);
            if (inGroup)
                markers.Add(candidate);
        }

        if (spawn.SpawnGroup.Length > 0 && markers.Count == 0)
        {
            isError = true;
            messages.Add($"{entry}: spawn group '{spawn.SpawnGroup}' has no markers. Tag markers with this group on the Arena Spawns tab.");
            return;
        }

        Transform anchor = runner.PlayerAnchor;
        if (anchor == null)
            return;

        var agent = spawn.Prefab.GetComponent<NavMeshAgent>();
        var filter = agent != null
            ? new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask }
            : new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
        bool anyFarEnough = false;
        foreach (var (id, marker) in markers)
        {
            Vector3 flat = marker.position - anchor.position;
            flat.y = 0f;
            if (flat.magnitude >= spawn.MinPlayerDistance)
                anyFarEnough = true;

            if (spawn.RequirePathToPlayer && !EncounterSpawnSelector.HasPath(marker.position, anchor.position, filter))
            {
                isError = true;
                messages.Add($"{entry}: marker '{id}' has no complete NavMesh path to the player's start.");
            }
        }

        if (spawn.MinPlayerDistance > 0f && !anyFarEnough)
            messages.Add($"{entry}: min distance {spawn.MinPlayerDistance:0.#} m is larger than every marker's distance from the player's start. It will fall back to the farthest marker.");
    }

    private static string GroupOf(EncounterRunner runner, string id)
    {
        foreach (var point in runner.DynamicSpawnPoints)
        {
            if (string.Equals(point.id?.Trim(), id, StringComparison.OrdinalIgnoreCase))
                return point.group?.Trim() ?? "";
        }

        return "";
    }

    public static bool IsOnNavMesh(Vector3 position, EnemyController prefab = null)
    {
        if (prefab != null && prefab.TryGetComponent<NavMeshAgent>(out var agent))
        {
            var filter = new NavMeshQueryFilter { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
            return NavMesh.SamplePosition(position, out _, 0.5f, filter);
        }

        return NavMesh.SamplePosition(position, out _, 0.5f, NavMesh.AllAreas);
    }

    public static Dictionary<string, List<(int WaveNumber, int Count)>> GatherMarkerUsage(EncounterDefinition encounter)
    {
        var usage = new Dictionary<string, List<(int, int)>>(StringComparer.OrdinalIgnoreCase);
        if (encounter == null)
            return usage;

        for (int w = 0; w < encounter.Waves.Count; w++)
        {
            var wave = encounter.Waves[w];
            if (wave == null) continue;
            var perWave = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int s = 0; s < wave.Spawns.Count; s++)
            {
                var spawn = wave.Spawns[s];
                if (spawn == null) continue;
                string id = spawn.EffectiveSpawnPointId;
                perWave[id] = perWave.TryGetValue(id, out int existing) ? existing + spawn.Count : spawn.Count;
            }

            foreach (var kvp in perWave)
            {
                if (!usage.TryGetValue(kvp.Key, out var list))
                {
                    list = new List<(int, int)>();
                    usage[kvp.Key] = list;
                }
                list.Add((w + 1, kvp.Value));
            }
        }

        return usage;
    }
}
