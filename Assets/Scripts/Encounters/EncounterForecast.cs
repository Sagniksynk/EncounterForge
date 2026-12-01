using System.Collections.Generic;
using UnityEngine;

// Predicts how an encounter plays out from the data alone, so balance problems show up before anyone replays it.
// The model: the player kills the weakest living enemy first at a steady DPS, and every living enemy deals its
// damage per second to the player, scaled by an engagement factor (enemies are not all attacking at once).
public static class EncounterForecast
{
    public const float SpikeFraction = 0.6f;
    public const float TooEasySeconds = 3f;

    public sealed class WaveForecast
    {
        public string Name;
        public int Enemies;
        public int EffectiveHP;
        public float ClearSeconds;
        public float DamageTaken;
        public float HpBefore;
        public float HpAfter;
        public bool Spike;
        public bool Lethal;
        public bool TooEasy;
    }

    public sealed class Result
    {
        public readonly List<WaveForecast> Waves = new();
        public int Spikes;
        public int Lethal;
        public int TooEasy;
        public float TotalSeconds;
    }

    private struct Foe
    {
        public float SpawnAt;
        public float Hp;
        public float Dps;
    }

    public static Result Evaluate(EncounterDefinition encounter, EncounterDefinition.DifficultyLevel level,
        float playerHp, float playerDps, float engagement = 0.6f)
    {
        var result = new Result();
        if (encounter == null || playerHp <= 0f || playerDps <= 0f)
            return result;

        var tier = encounter.Difficulty.Get(level);
        float hp = playerHp;
        for (int w = 0; w < encounter.Waves.Count; w++)
        {
            var wave = encounter.Waves[w];
            var forecast = new WaveForecast { Name = wave == null ? $"Wave {w + 1}" : wave.DisplayName(w), HpBefore = hp };
            result.Waves.Add(forecast);
            if (wave == null)
            {
                forecast.HpAfter = hp;
                continue;
            }

            var foes = BuildFoes(wave, tier);
            forecast.Enemies = foes.Count;
            foreach (Foe foe in foes)
                forecast.EffectiveHP += Mathf.RoundToInt(foe.Hp);

            Simulate(foes, playerDps, Mathf.Clamp01(engagement), out float seconds, out float damage);
            forecast.ClearSeconds = seconds;
            forecast.DamageTaken = damage;
            hp = Mathf.Min(playerHp, hp - damage + wave.HealPlayerOnClear);
            forecast.HpAfter = Mathf.Max(0f, hp);
            forecast.Lethal = hp <= 0f;
            forecast.Spike = !forecast.Lethal && forecast.HpBefore > 0f && damage > forecast.HpBefore * SpikeFraction;
            forecast.TooEasy = foes.Count > 0 && seconds < TooEasySeconds;

            result.TotalSeconds += seconds + wave.StartDelay;
            if (forecast.Lethal) result.Lethal++;
            if (forecast.Spike) result.Spikes++;
            if (forecast.TooEasy) result.TooEasy++;
            hp = Mathf.Max(hp, 0f);
        }

        return result;
    }

    private static List<Foe> BuildFoes(EncounterDefinition.Wave wave, EncounterDefinition.DifficultyTier tier)
    {
        var foes = new List<Foe>();
        foreach (var spawn in wave.Spawns)
        {
            var archetype = spawn?.Prefab != null ? spawn.Prefab.Archetype : null;
            if (archetype == null || !archetype.IsValid)
                continue;

            float hp = Mathf.Max(1f, archetype.MaxHealth * spawn.HealthMultiplier * tier.HealthMultiplier);
            float cycle = Mathf.Max(0.25f, archetype.Ability.Windup + archetype.Ability.Cooldown);
            float dps = archetype.Ability.Damage * spawn.DamageMultiplier * tier.DamageMultiplier / cycle;
            int count = TieredCount(spawn.Count, tier);
            for (int c = 0; c < count; c++)
                foes.Add(new Foe { SpawnAt = spawn.SpawnDelay + c * spawn.StaggerInterval, Hp = hp, Dps = dps });
        }

        return foes;
    }

    public static int TieredCount(int count, EncounterDefinition.DifficultyTier tier) =>
        Mathf.Max(1, Mathf.CeilToInt(count * (1f + tier.ExtraEnemyPercent / 100f) - 0.0001f));

    private static void Simulate(List<Foe> foes, float playerDps, float engagement, out float seconds, out float damage)
    {
        const float step = 0.1f;
        seconds = 0f;
        damage = 0f;
        if (foes.Count == 0)
            return;

        float t = 0f;
        int alive = foes.Count;
        var hp = new float[foes.Count];
        for (int i = 0; i < foes.Count; i++)
            hp[i] = foes[i].Hp;

        while (alive > 0 && t < 600f)
        {
            // The player hits the weakest spawned enemy; if none has spawned yet, the swing is wasted.
            int target = -1;
            for (int i = 0; i < foes.Count; i++)
            {
                if (hp[i] > 0f && foes[i].SpawnAt <= t && (target < 0 || hp[i] < hp[target]))
                    target = i;
            }

            if (target >= 0)
            {
                hp[target] -= playerDps * step;
                if (hp[target] <= 0f)
                    alive--;
            }

            for (int i = 0; i < foes.Count; i++)
            {
                if (hp[i] > 0f && foes[i].SpawnAt <= t)
                    damage += foes[i].Dps * engagement * step;
            }

            t += step;
        }

        seconds = t;
    }
}
