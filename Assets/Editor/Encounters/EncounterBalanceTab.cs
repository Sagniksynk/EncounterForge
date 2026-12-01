using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

// Balance tab: predicts time to clear and damage taken per wave from the data, draws the difficulty curve, flags
// spikes, and edits the Easy / Normal / Hard tiers. Uses the same EncounterForecast as the in-game showcase.
internal sealed class EncounterBalanceTab
{
    private readonly ScrollView container;
    private float playerHp = 100f;
    private float playerDps = 40f;
    private float engagement = 0.6f;
    private bool inputsFromScene = true;
    private EncounterDefinition.DifficultyLevel level = EncounterDefinition.DifficultyLevel.Normal;

    public EncounterBalanceTab(ScrollView container) => this.container = container;

    public EncounterDefinition.DifficultyLevel Level => level;
    public float PlayerHp => playerHp;
    public float PlayerDps => playerDps;
    public float Engagement => engagement;

    public EncounterForecast.Result Evaluate(EncounterDefinition encounter, EncounterRunner runner)
    {
        if (inputsFromScene)
            ResolveInputs(runner, out playerHp, out playerDps);
        return EncounterForecast.Evaluate(encounter, level, playerHp, playerDps, engagement);
    }

    // Reads the real player HP and melee DPS from the arena scene, so the forecast follows the game.
    public static void ResolveInputs(EncounterRunner runner, out float hp, out float dps)
    {
        hp = 100f;
        dps = 40f;
        Transform anchor = runner != null ? runner.PlayerAnchor : null;
        if (anchor == null)
            return;

        var health = anchor.GetComponent<Health>();
        if (health != null)
            hp = health.Max;
        var attack = anchor.GetComponent<PlayerMeleeAttack>();
        if (attack != null)
            dps = attack.EstimatedDps;
    }

    public void Build(EncounterDefinition encounter, EncounterRunner runner, SerializedObject serializedEncounter)
    {
        container.Clear();
        if (encounter == null)
        {
            container.Add(new HelpBox("Select an encounter to forecast its balance.", HelpBoxMessageType.Info));
            return;
        }

        // Inputs
        var inputs = new VisualElement();
        inputs.AddToClassList("spawn-marker-card");
        container.Add(inputs);
        var title = new Label("Forecast inputs");
        title.AddToClassList("heading");
        inputs.Add(title);

        var fromScene = new Toggle("Read from scene player") { value = inputsFromScene };
        fromScene.tooltip = "Use the arena player's Health and melee damage. Turn off to type your own numbers.";
        fromScene.RegisterValueChangedCallback(evt => { inputsFromScene = evt.newValue; Build(encounter, runner, serializedEncounter); });
        inputs.Add(fromScene);

        var forecast = Evaluate(encounter, runner);
        var hpField = new FloatField("Player HP") { value = playerHp };
        hpField.SetEnabled(!inputsFromScene);
        hpField.RegisterValueChangedCallback(evt => { playerHp = Mathf.Max(1f, evt.newValue); Build(encounter, runner, serializedEncounter); });
        inputs.Add(hpField);
        var dpsField = new FloatField("Player DPS") { value = playerDps };
        dpsField.SetEnabled(!inputsFromScene);
        dpsField.RegisterValueChangedCallback(evt => { playerDps = Mathf.Max(1f, evt.newValue); Build(encounter, runner, serializedEncounter); });
        inputs.Add(dpsField);
        var engage = new Slider("Enemy engagement", 0.1f, 1f) { value = engagement, showInputField = true };
        engage.tooltip = "How much of the enemies' damage lands. Lower when they trickle in or miss.";
        engage.RegisterValueChangedCallback(evt => { engagement = evt.newValue; Build(encounter, runner, serializedEncounter); });
        inputs.Add(engage);

        var tiers = new VisualElement();
        tiers.AddToClassList("actions");
        inputs.Add(tiers);
        foreach (EncounterDefinition.DifficultyLevel option in Enum.GetValues(typeof(EncounterDefinition.DifficultyLevel)))
        {
            var captured = option;
            var button = new Button(() => { level = captured; Build(encounter, runner, serializedEncounter); }) { text = option.ToString() };
            button.AddToClassList("compact-btn");
            button.EnableInClassList("primary-btn", option == level);
            tiers.Add(button);
        }

        // Curve
        var curve = new VisualElement();
        curve.AddToClassList("spawn-marker-card");
        container.Add(curve);
        var curveTitle = new Label($"Predicted difficulty curve ({level})");
        curveTitle.AddToClassList("heading");
        curve.Add(curveTitle);

        if (forecast.Waves.Count == 0)
        {
            curve.Add(new HelpBox("Nothing to forecast. Add waves with valid enemies.", HelpBoxMessageType.Info));
        }

        float maxDamage = 1f;
        foreach (var wave in forecast.Waves)
            maxDamage = Mathf.Max(maxDamage, wave.DamageTaken);

        foreach (var wave in forecast.Waves)
        {
            var row = new VisualElement();
            row.style.marginTop = 4f;
            curve.Add(row);

            string flags = (wave.Lethal ? "  LETHAL" : "") + (wave.Spike ? "  SPIKE" : "") + (wave.TooEasy ? "  too easy" : "");
            row.Add(new Label($"{wave.Name}: {wave.Enemies} enemies, {wave.EffectiveHP} HP{flags}"));

            var track = new VisualElement();
            track.style.height = 14f;
            track.style.backgroundColor = new Color(1f, 1f, 1f, 0.08f);
            track.style.marginTop = 2f;
            row.Add(track);
            var bar = new VisualElement();
            bar.style.height = 14f;
            bar.style.width = Length.Percent(Mathf.Clamp01(wave.DamageTaken / maxDamage) * 100f);
            bar.style.backgroundColor = wave.Lethal ? new Color(0.9f, 0.2f, 0.2f)
                : wave.Spike ? new Color(1f, 0.6f, 0.15f) : new Color(0.3f, 0.7f, 1f);
            track.Add(bar);

            var detail = new Label($"~{wave.ClearSeconds:0.0}s to clear, -{wave.DamageTaken:0} HP, player {wave.HpBefore:0} to {wave.HpAfter:0}");
            detail.AddToClassList("muted-label");
            row.Add(detail);
        }

        var summary = new Label($"Spikes {forecast.Spikes}  ·  Lethal waves {forecast.Lethal}  ·  Too easy {forecast.TooEasy}  ·  About {forecast.TotalSeconds:0}s total");
        summary.style.marginTop = 6f;
        curve.Add(summary);
        if (forecast.Lethal > 0)
            curve.Add(new HelpBox("At this player strength the forecast player dies. Lower enemy HP or damage, add healing, or lower the tier.", HelpBoxMessageType.Error));
        else if (forecast.Spikes > 0)
            curve.Add(new HelpBox($"A wave takes more than {EncounterForecast.SpikeFraction:P0} of the player's remaining HP. Smooth it out or add healing before it.", HelpBoxMessageType.Warning));

        // Tier multipliers
        if (serializedEncounter != null)
        {
            var tierCard = new VisualElement();
            tierCard.AddToClassList("spawn-marker-card");
            container.Add(tierCard);
            var tierTitle = new Label("Difficulty tiers (multipliers on top of per-spawn overrides)");
            tierTitle.AddToClassList("heading");
            tierCard.Add(tierTitle);
            var property = serializedEncounter.FindProperty("difficulty");
            var field = new PropertyField(property);
            field.Bind(serializedEncounter);
            tierCard.Add(field);
        }
    }

    // Warnings for the validation pill: spikes and lethal waves count as warnings.
    public int WarningCount(EncounterDefinition encounter, EncounterRunner runner)
    {
        var forecast = Evaluate(encounter, runner);
        return forecast.Spikes + forecast.Lethal;
    }
}
