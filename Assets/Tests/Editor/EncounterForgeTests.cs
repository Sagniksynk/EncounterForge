using NUnit.Framework;
using UnityEngine;

public class EncounterForgeTests
{
    [Test]
    public void TieredCount_RoundsUpAndNeverDropsBelowOne()
    {
        var hard = new EncounterDefinition.DifficultyTier(1f, 1f, 25f);
        var normal = new EncounterDefinition.DifficultyTier(1f, 1f, 0f);
        Assert.AreEqual(2, EncounterForecast.TieredCount(1, hard));
        Assert.AreEqual(5, EncounterForecast.TieredCount(4, hard));
        Assert.AreEqual(3, EncounterForecast.TieredCount(3, normal));
        Assert.AreEqual(1, EncounterForecast.TieredCount(0, normal));
    }

    [Test]
    public void Forecast_WithoutEncounterOrPlayer_IsEmpty()
    {
        var level = EncounterDefinition.DifficultyLevel.Normal;
        Assert.AreEqual(0, EncounterForecast.Evaluate(null, level, 100f, 30f).Waves.Count);

        var encounter = ScriptableObject.CreateInstance<EncounterDefinition>();
        Assert.AreEqual(0, EncounterForecast.Evaluate(encounter, level, 0f, 30f).Waves.Count);
        Assert.AreEqual(0, EncounterForecast.Evaluate(encounter, level, 100f, 0f).Waves.Count);
        Object.DestroyImmediate(encounter);
    }

    [Test]
    public void SpawnRules_DropClosePointsAndUnreachableOnes()
    {
        Assert.IsTrue(EncounterSpawnSelector.Passes(8f, true, 6f, true));
        Assert.IsFalse(EncounterSpawnSelector.Passes(4f, true, 6f, true));
        Assert.IsFalse(EncounterSpawnSelector.Passes(8f, false, 6f, true));
        Assert.IsTrue(EncounterSpawnSelector.Passes(8f, false, 6f, false));
    }

    [Test]
    public void SpawnScore_PrefersHiddenOnlyWhenAsked()
    {
        Assert.Greater(EncounterSpawnSelector.Score(7f, true, true, 0f), EncounterSpawnSelector.Score(12f, false, true, 0f));
        Assert.Less(EncounterSpawnSelector.Score(7f, true, false, 0f), EncounterSpawnSelector.Score(12f, false, false, 0f));
    }

    [Test]
    public void Health_IgnoresDamageWhileInvulnerable()
    {
        var go = new GameObject("test health");
        var health = go.AddComponent<Health>();
        health.RestoreFull();
        health.Invulnerable = true;
        Assert.IsFalse(health.TryApplyDamage(10));
        Assert.AreEqual(health.Max, health.Current);
        health.Invulnerable = false;
        Assert.IsTrue(health.TryApplyDamage(10));
        Object.DestroyImmediate(go);
    }
}
