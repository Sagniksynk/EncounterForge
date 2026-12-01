using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

// Playtest tab: Play Mode controls (skip, restart, kill all, god mode) and a report of the last runs, with the
// forecast next to what really happened. Runs are saved by EncounterTelemetry in Library/EncounterForge/Runs.json.
internal sealed class EncounterPlaytestTab
{
    private readonly ScrollView container;
    private readonly EncounterBalanceTab balance;
    private int selectedRun = -1;

    public EncounterPlaytestTab(ScrollView container, EncounterBalanceTab balance)
    {
        this.container = container;
        this.balance = balance;
    }

    public void Build(EncounterDefinition encounter, EncounterRunner runner)
    {
        container.Clear();

        // Controls
        var controls = new VisualElement();
        controls.AddToClassList("spawn-marker-card");
        container.Add(controls);
        var title = new Label("Play Mode controls");
        title.AddToClassList("heading");
        controls.Add(title);

        bool live = EditorApplication.isPlaying && runner != null && runner.HasBegun;
        if (!live)
        {
            controls.Add(new HelpBox(
                "Press Play (or the Playtest button above) and start the encounter. These controls then act on the running encounter. In the game, F1 shows the same tools.",
                HelpBoxMessageType.Info));
        }

        var row = new VisualElement();
        row.AddToClassList("actions");
        controls.Add(row);
        AddButton(row, "Skip wave", live, () => runner.DebugSkipWave());
        AddButton(row, "Restart wave", live, () => runner.DebugRestartWave());
        AddButton(row, "Kill all", live, () => runner.DebugKillAll());
        var god = new Toggle("God mode") { value = live && runner.GodMode };
        god.SetEnabled(live);
        god.RegisterValueChangedCallback(evt => runner.DebugSetGodMode(evt.newValue));
        controls.Add(god);

        // Report
        var report = new VisualElement();
        report.AddToClassList("spawn-marker-card");
        container.Add(report);
        var reportTitle = new Label("Run report");
        reportTitle.AddToClassList("heading");
        report.Add(reportTitle);

        var runs = EncounterTelemetry.LoadRuns();
        if (runs.Count == 0)
        {
            report.Add(new HelpBox("No runs recorded yet. Play the encounter; the report appears when it ends or Play Mode stops.", HelpBoxMessageType.Info));
            return;
        }

        if (selectedRun < 0 || selectedRun >= runs.Count)
            selectedRun = runs.Count - 1;

        var choices = new List<string>();
        for (int i = runs.Count - 1; i >= 0; i--)
            choices.Add($"{runs[i].saved}  {runs[i].encounter}  {runs[i].difficulty}  {runs[i].outcome}");
        int shown = runs.Count - 1 - selectedRun;
        var picker = new DropdownField("Run", choices, shown);
        picker.RegisterValueChangedCallback(evt =>
        {
            selectedRun = runs.Count - 1 - picker.index;
            Build(encounter, runner);
        });
        report.Add(picker);

        var run = runs[selectedRun];
        report.Add(new Label($"{run.outcome}  ·  {run.seconds:0.0}s  ·  {run.difficulty}"));

        EncounterForecast.Result forecast = null;
        if (encounter != null && encounter.name == run.encounter &&
            System.Enum.TryParse(run.difficulty, out EncounterDefinition.DifficultyLevel runLevel))
        {
            balance.Evaluate(encounter, runner);
            forecast = EncounterForecast.Evaluate(encounter, runLevel, balance.PlayerHp, balance.PlayerDps, balance.Engagement);
        }

        for (int i = 0; i < run.waves.Count; i++)
        {
            var wave = run.waves[i];
            var line = new Label($"{wave.name}: {wave.outcome}, {wave.Seconds:0.0}s, spawned {wave.spawned}, killed {wave.killed}, took {wave.playerDamage} dmg, HP left {wave.playerHpAtEnd}");
            line.style.marginTop = 4f;
            report.Add(line);
            if (forecast != null && i < forecast.Waves.Count)
            {
                var predicted = forecast.Waves[i];
                var compare = new Label($"   forecast {predicted.ClearSeconds:0.0}s, -{predicted.DamageTaken:0} HP  ({Delta(wave.Seconds, predicted.ClearSeconds)} time, {Delta(wave.playerDamage, predicted.DamageTaken)} damage)");
                compare.AddToClassList("muted-label");
                report.Add(compare);
            }
        }

        var refresh = new Button(() => Build(encounter, runner)) { text = "Refresh" };
        refresh.AddToClassList("compact-btn");
        report.Add(refresh);
    }

    private static string Delta(float measured, float predicted)
    {
        if (predicted < 0.01f)
            return "n/a";
        float change = (measured - predicted) / predicted;
        return $"{(change >= 0f ? "+" : "")}{change * 100f:0}%";
    }

    private static void AddButton(VisualElement parent, string text, bool enabled, System.Action action)
    {
        var button = new Button(action) { text = text };
        button.AddToClassList("compact-btn");
        button.SetEnabled(enabled);
        parent.Add(button);
    }
}
