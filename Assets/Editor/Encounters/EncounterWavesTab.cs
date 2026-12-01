using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class EncounterWavesTab
{
    private readonly ScrollView container;
    private readonly Action<string, Action<SerializedProperty>> editWaves;
    private readonly Action onPropertyChanged;
    private readonly List<EnemyRow> rows = new();
    private readonly List<int> spawnCounts = new();
    private readonly List<EnemyController> discoveredPrefabs = new();
    private readonly Dictionary<int, bool> collapsedWaves = new();
    private readonly HashSet<string> openOverrides = new();
    private bool isBinding;

    private sealed class EnemyRow
    {
        public int WaveIndex;
        public int SpawnIndex;
        public HelpBox Warning;
        public DropdownField MarkerDropdown;
    }

    public EncounterWavesTab(ScrollView container, Action<string, Action<SerializedProperty>> editWaves, Action onPropertyChanged)
    {
        this.container = container;
        this.editWaves = editWaves;
        this.onPropertyChanged = onPropertyChanged;
        RefreshDiscoveredPrefabs();
    }

    public void RefreshDiscoveredPrefabs()
    {
        discoveredPrefabs.Clear();
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null && go.TryGetComponent<EnemyController>(out var controller))
                discoveredPrefabs.Add(controller);
        }
        discoveredPrefabs.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
    }

    public bool MatchesStructure(EncounterDefinition encounter)
    {
        if (encounter == null || spawnCounts.Count != encounter.Waves.Count)
            return false;

        for (int i = 0; i < spawnCounts.Count; i++)
        {
            if (spawnCounts[i] != encounter.Waves[i].Spawns.Count)
                return false;
        }
        return true;
    }

    public void Clear()
    {
        container.Unbind();
        container.Clear();
        rows.Clear();
        spawnCounts.Clear();
    }

    public void Build(SerializedObject serializedEncounter, EncounterDefinition encounter, EncounterRunner runner, EncounterValidator.EncounterMetrics metrics)
    {
        isBinding = true;
        Clear();
        if (serializedEncounter == null || encounter == null)
        {
            isBinding = false;
            return;
        }

        // Encounter Notes
        var notesProp = serializedEncounter.FindProperty("notes");
        if (notesProp != null)
        {
            var notesFoldout = new Foldout { text = "Encounter Notes", value = !string.IsNullOrEmpty(encounter.Notes) };
            notesFoldout.AddToClassList("notes-foldout");
            var notesField = new PropertyField(notesProp, "") { name = "encounter-notes" };
            notesFoldout.Add(notesField);
            notesField.BindProperty(notesProp);
            notesField.RegisterValueChangeCallback(_ =>
            {
                if (!isBinding) onPropertyChanged?.Invoke();
            });
            container.Add(notesFoldout);
        }

        var waveProperties = serializedEncounter.FindProperty("waves");
        if (waveProperties.arraySize == 0)
        {
            container.Add(new HelpBox("This encounter has no waves. Click Add Wave to start.", HelpBoxMessageType.Info));
            return;
        }

        List<string> availableMarkers = CollectMarkerChoices(runner, encounter);

        for (int waveIndex = 0; waveIndex < waveProperties.arraySize; waveIndex++)
        {
            int wIdx = waveIndex;
            int number = wIdx + 1;
            var waveProp = waveProperties.GetArrayElementAtIndex(wIdx);
            var spawnsProp = waveProp.FindPropertyRelative("spawns");
            spawnCounts.Add(spawnsProp.arraySize);

            var card = new VisualElement();
            card.AddToClassList("wave-card");
            container.Add(card);

            // Wave Header
            var header = new VisualElement();
            header.AddToClassList("wave-header");
            card.Add(header);

            bool isCollapsed = collapsedWaves.TryGetValue(wIdx, out bool c) && c;
            var titleGroup = new VisualElement();
            titleGroup.AddToClassList("row-left");
            header.Add(titleGroup);

            var collapseBtn = new Button(() =>
            {
                collapsedWaves[wIdx] = !isCollapsed;
                onPropertyChanged?.Invoke();
            }) { text = isCollapsed ? "▸" : "▾" };
            collapseBtn.AddToClassList("icon-btn");
            titleGroup.Add(collapseBtn);

            var wm = metrics != null && wIdx < metrics.PerWave.Count ? metrics.PerWave[wIdx] : null;
            string waveTitle = encounter.Waves[wIdx].DisplayName(wIdx);
            var heading = new Label($"{waveTitle}");
            heading.AddToClassList("wave-title");
            titleGroup.Add(heading);

            if (wm != null)
            {
                var pill = new Label($"{wm.EnemyCount} units · {wm.EffectiveHP} HP · Threat {Mathf.RoundToInt(wm.ThreatScore)}");
                pill.AddToClassList("pill-badge");
                titleGroup.Add(pill);
            }

            var actions = new VisualElement();
            actions.AddToClassList("actions");
            header.Add(actions);

            var up = new Button(() => editWaves("Move encounter wave up", props => props.MoveArrayElement(wIdx, wIdx - 1)))
                { text = "↑", tooltip = "Move Wave Up", name = $"move-up-{number}" };
            up.AddToClassList("compact-btn");
            up.SetEnabled(wIdx > 0);
            actions.Add(up);

            var down = new Button(() => editWaves("Move encounter wave down", props => props.MoveArrayElement(wIdx, wIdx + 1)))
                { text = "↓", tooltip = "Move Wave Down", name = $"move-down-{number}" };
            down.AddToClassList("compact-btn");
            down.SetEnabled(wIdx + 1 < waveProperties.arraySize);
            actions.Add(down);

            var dup = new Button(() => editWaves("Duplicate encounter wave", props =>
            {
                props.InsertArrayElementAtIndex(wIdx);
                var copy = props.GetArrayElementAtIndex(wIdx + 1);
                var nameProp = copy.FindPropertyRelative("waveName");
                if (nameProp != null && !string.IsNullOrWhiteSpace(nameProp.stringValue))
                    nameProp.stringValue += " (Copy)";
            })) { text = "Duplicate", name = $"duplicate-wave-{number}" };
            dup.AddToClassList("compact-btn");
            actions.Add(dup);

            var removeWave = new Button(() => editWaves("Remove encounter wave", props => props.DeleteArrayElementAtIndex(wIdx)))
                { text = "Remove", name = $"remove-wave-{number}" };
            removeWave.AddToClassList("compact-btn");
            removeWave.AddToClassList("danger-btn");
            actions.Add(removeWave);

            if (isCollapsed)
                continue;

            // Wave Pacing & Settings
            var settingsRow = new VisualElement();
            settingsRow.AddToClassList("wave-settings");
            card.Add(settingsRow);

            AddBoundField(settingsRow, waveProp.FindPropertyRelative("waveName"), "Name", $"wave-name-{number}", "field-grow");
            AddBoundField(settingsRow, waveProp.FindPropertyRelative("startDelay"), "Start Delay (s)", $"wave-delay-{number}", "field-sm");
            AddBoundField(settingsRow, waveProp.FindPropertyRelative("healPlayerOnClear"), "Heal On Clear", $"wave-heal-{number}", "field-sm");

            var triggerRow = new VisualElement();
            triggerRow.AddToClassList("wave-settings");
            card.Add(triggerRow);

            var advModeProp = waveProp.FindPropertyRelative("advanceMode");
            AddBoundField(triggerRow, advModeProp, "Advance Trigger", $"wave-advance-{number}", "field-grow");

            var mode = (EncounterDefinition.WaveAdvanceMode)advModeProp.enumValueIndex;
            if (mode == EncounterDefinition.WaveAdvanceMode.RemainingAtOrBelow)
                AddBoundField(triggerRow, waveProp.FindPropertyRelative("remainingThreshold"), "Remaining ≤", $"wave-threshold-{number}", "field-sm");
            else if (mode == EncounterDefinition.WaveAdvanceMode.AfterSeconds)
                AddBoundField(triggerRow, waveProp.FindPropertyRelative("timedAdvanceSeconds"), "After (s)", $"wave-seconds-{number}", "field-sm");

            // Quick-Add Enemy Palette
            var palette = new VisualElement();
            palette.AddToClassList("palette-row");
            card.Add(palette);

            var paletteLabel = new Label("Quick Add:");
            paletteLabel.AddToClassList("muted-label");
            palette.Add(paletteLabel);

            string defaultMarker = availableMarkers.Count > 0 ? availableMarkers[0] : "Spawn A";
            for (int p = 0; p < discoveredPrefabs.Count; p++)
            {
                var prefab = discoveredPrefabs[p];
                var btn = new Button(() => AddSpawnEntry(wIdx, prefab, defaultMarker))
                    { text = $"+ {prefab.name}" };
                btn.AddToClassList("palette-btn");
                palette.Add(btn);
            }

            var addEmpty = new Button(() => AddSpawnEntry(wIdx, null, defaultMarker))
                { text = "+ Empty Spawn", name = $"add-enemy-{number}" };
            addEmpty.AddToClassList("palette-btn");
            palette.Add(addEmpty);

            if (spawnsProp.arraySize == 0)
                card.Add(new HelpBox($"Wave {number} needs at least one enemy spawn.", HelpBoxMessageType.Warning));

            // Spawn Rows
            for (int spawnIndex = 0; spawnIndex < spawnsProp.arraySize; spawnIndex++)
            {
                int sIdx = spawnIndex;
                var spawnProp = spawnsProp.GetArrayElementAtIndex(sIdx);
                var spawnData = encounter.Waves[wIdx].Spawns[sIdx];

                var rowCard = new VisualElement();
                rowCard.AddToClassList("spawn-row");
                card.Add(rowCard);

                // Row top: Label + Prefab + Marker Dropdown + Dup/Remove
                var rowTop = new VisualElement();
                rowTop.AddToClassList("spawn-top");
                rowCard.Add(rowTop);

                var idxLabel = new Label($"#{sIdx + 1}");
                idxLabel.AddToClassList("spawn-index");
                rowTop.Add(idxLabel);

                AddBoundField(rowTop, spawnProp.FindPropertyRelative("prefab"), "Prefab", $"prefab-{number}-{sIdx + 1}", "field-grow");

                string currentMarker = spawnData.EffectiveSpawnPointId;
                var choices = new List<string>(availableMarkers);
                if (!choices.Contains(currentMarker))
                    choices.Add(currentMarker);

                var markerDropdown = new DropdownField("Spawn", choices, currentMarker) { name = $"spawn-{number}-{sIdx + 1}" };
                markerDropdown.AddToClassList("field-md");
                markerDropdown.RegisterValueChangedCallback(evt =>
                {
                    editWaves("Change spawn marker", props =>
                    {
                        var sp = props.GetArrayElementAtIndex(wIdx).FindPropertyRelative("spawns").GetArrayElementAtIndex(sIdx);
                        sp.FindPropertyRelative("spawnPointId").stringValue = evt.newValue;
                        if (string.Equals(evt.newValue, "Spawn A", StringComparison.OrdinalIgnoreCase))
                            sp.FindPropertyRelative("marker").enumValueIndex = 0;
                        else if (string.Equals(evt.newValue, "Spawn B", StringComparison.OrdinalIgnoreCase))
                            sp.FindPropertyRelative("marker").enumValueIndex = 1;
                    });
                });
                rowTop.Add(markerDropdown);

                var dupSpawn = new Button(() => editWaves("Duplicate spawn entry", props =>
                {
                    var list = props.GetArrayElementAtIndex(wIdx).FindPropertyRelative("spawns");
                    list.InsertArrayElementAtIndex(sIdx);
                })) { text = "Dup", tooltip = "Duplicate Spawn" };
                dupSpawn.AddToClassList("compact-btn");
                rowTop.Add(dupSpawn);

                var delSpawn = new Button(() => editWaves("Remove encounter enemy", props =>
                {
                    props.GetArrayElementAtIndex(wIdx).FindPropertyRelative("spawns").DeleteArrayElementAtIndex(sIdx);
                })) { text = "✕", tooltip = "Remove Spawn", name = $"remove-enemy-{number}-{sIdx + 1}" };
                delSpawn.AddToClassList("compact-btn");
                delSpawn.AddToClassList("danger-btn");
                rowTop.Add(delSpawn);

                // Row mid: Count, Delay, Stagger, Spread
                var rowPacing = new VisualElement();
                rowPacing.AddToClassList("spawn-pacing");
                rowCard.Add(rowPacing);

                AddBoundField(rowPacing, spawnProp.FindPropertyRelative("count"), "Count", $"count-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(rowPacing, spawnProp.FindPropertyRelative("spawnDelay"), "Delay", $"delay-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(rowPacing, spawnProp.FindPropertyRelative("staggerInterval"), "Stagger", $"stagger-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(rowPacing, spawnProp.FindPropertyRelative("spreadRadius"), "Spread", $"spread-{number}-{sIdx + 1}", "field-xs");

                // Collapsible Elite / Stat Overrides
                string overrideKey = $"{wIdx}:{sIdx}";
                var useOverridesProp = spawnProp.FindPropertyRelative("useStatOverrides");
                bool isOverrideOn = useOverridesProp.boolValue;
                var overrideFoldout = new Foldout
                {
                    text = isOverrideOn
                        ? $"Stat Overrides ({spawnData.VariantLabel}: HP ×{spawnData.HealthMultiplier:0.##}, DMG ×{spawnData.DamageMultiplier:0.##}, Spd ×{spawnData.SpeedMultiplier:0.##}, Scale ×{spawnData.ScaleMultiplier:0.##})"
                        : "Stat Overrides (Default)",
                    value = isOverrideOn || openOverrides.Contains(overrideKey)
                };
                overrideFoldout.AddToClassList("override-foldout");
                overrideFoldout.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) openOverrides.Add(overrideKey);
                    else openOverrides.Remove(overrideKey);
                });
                rowCard.Add(overrideFoldout);

                var overrideGrid = new VisualElement();
                overrideGrid.AddToClassList("override-grid");
                overrideFoldout.Add(overrideGrid);

                AddBoundField(overrideGrid, useOverridesProp, "Enable", $"override-on-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(overrideGrid, spawnProp.FindPropertyRelative("variantLabel"), "Label", $"override-label-{number}-{sIdx + 1}", "field-sm");
                AddBoundField(overrideGrid, spawnProp.FindPropertyRelative("healthMultiplier"), "HP ×", $"override-hp-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(overrideGrid, spawnProp.FindPropertyRelative("damageMultiplier"), "DMG ×", $"override-dmg-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(overrideGrid, spawnProp.FindPropertyRelative("speedMultiplier"), "Spd ×", $"override-spd-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(overrideGrid, spawnProp.FindPropertyRelative("scaleMultiplier"), "Scale ×", $"override-scale-{number}-{sIdx + 1}", "field-xs");

                // Smart spawn rules: pick the marker at runtime by group, distance, sight and path.
                string rulesKey = $"rules:{wIdx}:{sIdx}";
                bool hasRules = spawnData.HasSpawnRules;
                var rulesFoldout = new Foldout
                {
                    text = hasRules
                        ? $"Spawn Rules ({(spawnData.SpawnGroup.Length > 0 ? "group " + spawnData.SpawnGroup : "fixed marker")}, min {spawnData.MinPlayerDistance:0.#} m{(spawnData.PreferOutOfSight ? ", out of sight" : "")})"
                        : "Spawn Rules (off)",
                    value = hasRules || openOverrides.Contains(rulesKey)
                };
                rulesFoldout.AddToClassList("override-foldout");
                rulesFoldout.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue) openOverrides.Add(rulesKey);
                    else openOverrides.Remove(rulesKey);
                });
                rowCard.Add(rulesFoldout);

                var rulesGrid = new VisualElement();
                rulesGrid.AddToClassList("override-grid");
                rulesFoldout.Add(rulesGrid);
                AddBoundField(rulesGrid, spawnProp.FindPropertyRelative("spawnGroup"), "Group", $"rule-group-{number}-{sIdx + 1}", "field-sm");
                AddBoundField(rulesGrid, spawnProp.FindPropertyRelative("minPlayerDistance"), "Min dist", $"rule-dist-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(rulesGrid, spawnProp.FindPropertyRelative("preferOutOfSight"), "Out of sight", $"rule-hidden-{number}-{sIdx + 1}", "field-xs");
                AddBoundField(rulesGrid, spawnProp.FindPropertyRelative("requirePathToPlayer"), "Needs path", $"rule-path-{number}-{sIdx + 1}", "field-xs");

                // Inline Validation Warning
                var warning = new HelpBox("", HelpBoxMessageType.Warning);
                rowCard.Add(warning);
                rows.Add(new EnemyRow
                {
                    WaveIndex = wIdx,
                    SpawnIndex = sIdx,
                    Warning = warning,
                    MarkerDropdown = markerDropdown
                });
            }
        }

        container.schedule.Execute(() => isBinding = false);
    }

    public void RefreshValidation(EncounterDefinition encounter, EncounterRunner runner)
    {
        if (encounter == null) return;
        List<string> availableMarkers = CollectMarkerChoices(runner, encounter);

        foreach (var row in rows)
        {
            if (row.WaveIndex >= encounter.Waves.Count || row.SpawnIndex >= encounter.Waves[row.WaveIndex].Spawns.Count)
                continue;

            var spawn = encounter.Waves[row.WaveIndex].Spawns[row.SpawnIndex];
            string msg = EncounterValidator.ValidateSpawn(spawn, row.WaveIndex, row.SpawnIndex, runner, out bool isError);
            row.Warning.text = msg;
            row.Warning.messageType = isError ? HelpBoxMessageType.Error : HelpBoxMessageType.Warning;
            row.Warning.style.display = string.IsNullOrEmpty(msg) ? DisplayStyle.None : DisplayStyle.Flex;

            if (row.MarkerDropdown != null)
            {
                string current = spawn.EffectiveSpawnPointId;
                var choices = new List<string>(availableMarkers);
                if (!choices.Contains(current))
                    choices.Add(current);
                row.MarkerDropdown.choices = choices;
                row.MarkerDropdown.SetValueWithoutNotify(current);
            }
        }
    }

    private void AddSpawnEntry(int waveIndex, EnemyController prefab, string defaultMarker)
    {
        editWaves("Add encounter enemy", props =>
        {
            var enemies = props.GetArrayElementAtIndex(waveIndex).FindPropertyRelative("spawns");
            int newIndex = enemies.arraySize;
            enemies.InsertArrayElementAtIndex(newIndex);
            var enemy = enemies.GetArrayElementAtIndex(newIndex);
            enemy.FindPropertyRelative("prefab").objectReferenceValue = prefab;
            enemy.FindPropertyRelative("marker").enumValueIndex = 0;
            enemy.FindPropertyRelative("spawnPointId").stringValue = defaultMarker;
            enemy.FindPropertyRelative("count").intValue = 1;
            enemy.FindPropertyRelative("spawnDelay").floatValue = 0f;
            enemy.FindPropertyRelative("staggerInterval").floatValue = 0f;
            enemy.FindPropertyRelative("spreadRadius").floatValue = 0.65f;
            enemy.FindPropertyRelative("useStatOverrides").boolValue = false;
            enemy.FindPropertyRelative("variantLabel").stringValue = "Elite";
            enemy.FindPropertyRelative("healthMultiplier").floatValue = 1f;
            enemy.FindPropertyRelative("damageMultiplier").floatValue = 1f;
            enemy.FindPropertyRelative("speedMultiplier").floatValue = 1f;
            enemy.FindPropertyRelative("scaleMultiplier").floatValue = 1f;
            enemy.FindPropertyRelative("spawnGroup").stringValue = "";
            enemy.FindPropertyRelative("minPlayerDistance").floatValue = 0f;
            enemy.FindPropertyRelative("preferOutOfSight").boolValue = false;
            enemy.FindPropertyRelative("requirePathToPlayer").boolValue = true;
        });
    }

    private void AddBoundField(VisualElement parent, SerializedProperty prop, string label, string name, string cssClass)
    {
        if (prop == null) return;
        var field = new PropertyField(prop, label) { name = name };
        if (!string.IsNullOrEmpty(cssClass))
            field.AddToClassList(cssClass);
        parent.Add(field);
        field.BindProperty(prop);
        field.RegisterValueChangeCallback(_ =>
        {
            if (!isBinding) onPropertyChanged?.Invoke();
        });
    }

    private static List<string> CollectMarkerChoices(EncounterRunner runner, EncounterDefinition encounter)
    {
        var choices = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (runner != null)
        {
            foreach (var (id, _) in runner.GetAllSpawnMarkers())
            {
                if (seen.Add(id))
                    choices.Add(id);
            }
        }

        if (seen.Add("Spawn A")) choices.Add("Spawn A");
        if (seen.Add("Spawn B")) choices.Add("Spawn B");

        if (encounter != null)
        {
            foreach (var wave in encounter.Waves)
            {
                if (wave == null) continue;
                foreach (var spawn in wave.Spawns)
                {
                    if (spawn == null) continue;
                    string id = spawn.EffectiveSpawnPointId;
                    if (seen.Add(id))
                        choices.Add(id);
                }
            }
        }

        return choices;
    }
}
