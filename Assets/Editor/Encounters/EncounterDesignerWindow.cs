using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public sealed class EncounterDesignerWindow : EditorWindow
{
    private const string Folder = "Assets/Editor/Encounters/";
    private enum ActiveTab { Waves = 0, Spawns = 1, Roster = 2, Balance = 3, Playtest = 4 }

    [SerializeField] private EncounterDefinition encounter;
    [SerializeField] private int activeTabIndex;
    [SerializeField] private bool showSceneGizmos = true;

    private SerializedObject serializedEncounter;
    private ObjectField picker;
    private Button newEncounterBtn;
    private Button duplicateEncounterBtn;
    private Button assignArenaBtn;
    private Button playtestBtn;
    private Button addWaveBtn;
    private DropdownField startWavePicker;
    private Toggle gizmosToggle;
    private Label assignmentStatus;
    private Label telemetrySummary;
    private Label validationPill;
    private Label waveCountLabel;
    private HelpBox sceneStatus;

    private Button tabWavesBtn;
    private Button tabSpawnsBtn;
    private Button tabRosterBtn;
    private VisualElement panelWaves;
    private ScrollView panelSpawns;
    private ScrollView panelRoster;
    private Button tabBalanceBtn;
    private Button tabPlaytestBtn;
    private ScrollView panelBalance;
    private ScrollView panelPlaytest;
    private EncounterBalanceTab balanceTab;
    private EncounterPlaytestTab playtestTab;

    private EncounterWavesTab wavesTab;
    private EncounterSpawnsTab spawnsTab;
    private EncounterRosterTab rosterTab;

    [MenuItem("Window/Encounter Forge/Encounter Designer")]
    public static void Open()
    {
        var window = GetWindow<EncounterDesignerWindow>("Encounter Designer");
        window.minSize = new Vector2(460f, 420f);
    }

    private void OnEnable()
    {
        ObjectChangeEvents.changesPublished += OnObjectsChanged;
        EditorSceneManager.activeSceneChangedInEditMode += OnActiveSceneChanged;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        Undo.undoRedoPerformed += OnUndoRedo;
        SceneView.duringSceneGui += OnSceneGUI;
    }

    private void OnDisable()
    {
        ObjectChangeEvents.changesPublished -= OnObjectsChanged;
        EditorSceneManager.activeSceneChangedInEditMode -= OnActiveSceneChanged;
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        Undo.undoRedoPerformed -= OnUndoRedo;
        SceneView.duringSceneGui -= OnSceneGUI;
    }

    public void CreateGUI()
    {
        var root = rootVisualElement;
        var layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Folder + "EncounterDesigner.uxml");
        layout.CloneTree(root);

        picker = root.Q<ObjectField>("encounter-asset");
        picker.objectType = typeof(EncounterDefinition);
        picker.allowSceneObjects = false;
        if (encounter == null && Selection.activeObject is EncounterDefinition selection)
            encounter = selection;
        picker.RegisterValueChangedCallback(change => Select((EncounterDefinition)change.newValue));

        newEncounterBtn = root.Q<Button>("new-encounter");
        newEncounterBtn.clicked += ChooseNewEncounterPath;

        duplicateEncounterBtn = root.Q<Button>("duplicate-encounter");
        duplicateEncounterBtn.clicked += DuplicateEncounter;

        assignArenaBtn = root.Q<Button>("assign-arena");
        assignArenaBtn.clicked += AssignToArena;

        gizmosToggle = root.Q<Toggle>("gizmos-toggle");
        gizmosToggle.SetValueWithoutNotify(showSceneGizmos);
        gizmosToggle.RegisterValueChangedCallback(evt =>
        {
            showSceneGizmos = evt.newValue;
            SceneView.RepaintAll();
        });

        startWavePicker = root.Q<DropdownField>("start-wave-picker");
        playtestBtn = root.Q<Button>("playtest-btn");
        playtestBtn.clicked += StartPlaytest;

        assignmentStatus = root.Q<Label>("assignment-status");
        sceneStatus = root.Q<HelpBox>("scene-status");
        telemetrySummary = root.Q<Label>("telemetry-summary");
        validationPill = root.Q<Label>("validation-pill");
        waveCountLabel = root.Q<Label>("wave-count");

        addWaveBtn = root.Q<Button>("add-wave");
        addWaveBtn.clicked += () => EditWaves("Add encounter wave", properties =>
        {
            int index = properties.arraySize;
            properties.InsertArrayElementAtIndex(index);
            var wave = properties.GetArrayElementAtIndex(index);
            wave.FindPropertyRelative("waveName").stringValue = "";
            wave.FindPropertyRelative("startDelay").floatValue = 0f;
            wave.FindPropertyRelative("advanceMode").enumValueIndex = 0;
            wave.FindPropertyRelative("remainingThreshold").intValue = 1;
            wave.FindPropertyRelative("timedAdvanceSeconds").floatValue = 12f;
            wave.FindPropertyRelative("healPlayerOnClear").intValue = 0;
            wave.FindPropertyRelative("spawns").arraySize = 0;
        });

        tabWavesBtn = root.Q<Button>("tab-waves");
        tabSpawnsBtn = root.Q<Button>("tab-spawns");
        tabRosterBtn = root.Q<Button>("tab-roster");
        panelWaves = root.Q<VisualElement>("panel-waves");
        panelSpawns = root.Q<ScrollView>("panel-spawns");
        panelRoster = root.Q<ScrollView>("panel-roster");

        var tabBar = root.Q<VisualElement>(className: "tab-bar");
        tabBalanceBtn = new Button { text = "Balance", name = "tab-balance" };
        tabBalanceBtn.AddToClassList("tab-btn");
        tabBar.Add(tabBalanceBtn);
        tabPlaytestBtn = new Button { text = "Playtest", name = "tab-playtest" };
        tabPlaytestBtn.AddToClassList("tab-btn");
        tabBar.Add(tabPlaytestBtn);
        panelBalance = new ScrollView { name = "panel-balance" };
        panelBalance.AddToClassList("tab-content");
        panelBalance.AddToClassList("hidden");
        panelRoster.parent.Add(panelBalance);
        panelPlaytest = new ScrollView { name = "panel-playtest" };
        panelPlaytest.AddToClassList("tab-content");
        panelPlaytest.AddToClassList("hidden");
        panelRoster.parent.Add(panelPlaytest);
        tabBalanceBtn.clicked += () => SwitchTab(ActiveTab.Balance);
        tabPlaytestBtn.clicked += () => SwitchTab(ActiveTab.Playtest);

        tabWavesBtn.clicked += () => SwitchTab(ActiveTab.Waves);
        tabSpawnsBtn.clicked += () => SwitchTab(ActiveTab.Spawns);
        tabRosterBtn.clicked += () => SwitchTab(ActiveTab.Roster);

        wavesTab = new EncounterWavesTab(root.Q<ScrollView>("waves-scroll"), EditWaves, OnInlinePropertyEdited);
        spawnsTab = new EncounterSpawnsTab(panelSpawns, RefreshAll);
        rosterTab = new EncounterRosterTab(panelRoster, OnRosterAssetEdited);
        balanceTab = new EncounterBalanceTab(panelBalance);
        playtestTab = new EncounterPlaytestTab(panelPlaytest, balanceTab);

        // The Playtest tab shows live Play Mode state, so refresh it about once a second while it is open.
        root.schedule.Execute(() =>
        {
            if ((ActiveTab)activeTabIndex == ActiveTab.Playtest && EditorApplication.isPlaying)
                RefreshAll();
        }).Every(1000);

        SwitchTab((ActiveTab)Mathf.Clamp(activeTabIndex, 0, 4));
        Select(encounter);
    }

    private void OnRosterAssetEdited()
    {
        // Only update telemetry/validation without rebuilding the Roster tab's PropertyFields while editing.
        RefreshAll(forceRebuildWaves: false, rebuildRoster: false);
    }

    private void SwitchTab(ActiveTab tab)
    {
        activeTabIndex = (int)tab;
        SetTabState(tabWavesBtn, panelWaves, tab == ActiveTab.Waves);
        SetTabState(tabSpawnsBtn, panelSpawns, tab == ActiveTab.Spawns);
        SetTabState(tabRosterBtn, panelRoster, tab == ActiveTab.Roster);
        SetTabState(tabBalanceBtn, panelBalance, tab == ActiveTab.Balance);
        SetTabState(tabPlaytestBtn, panelPlaytest, tab == ActiveTab.Playtest);
        RefreshAll();
    }

    private static void SetTabState(Button btn, VisualElement panel, bool active)
    {
        btn.EnableInClassList("tab-active", active);
        panel.EnableInClassList("hidden", !active);
    }

    private void Select(EncounterDefinition selection)
    {
        encounter = selection;
        picker.SetValueWithoutNotify(encounter);
        serializedEncounter = encounter != null ? new SerializedObject(encounter) : null;
        wavesTab.Clear();
        RefreshAll(forceRebuildWaves: true);
    }

    private void OnInlinePropertyEdited()
    {
        rootVisualElement.schedule.Execute(() =>
        {
            if (encounter != null && !EditorApplication.isPlayingOrWillChangePlaymode)
                AssetDatabase.SaveAssetIfDirty(encounter);
            RefreshAll(forceRebuildWaves: false, rebuildRoster: false);
        });
    }

    private void OnObjectsChanged(ref ObjectChangeEventStream changes) => RefreshAll();
    private void OnActiveSceneChanged(Scene previous, Scene next) => RefreshAll();

    private void OnPlayModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode)
        {
            SetEditableState(false);
            return;
        }
        RefreshAll();
    }

    private void OnUndoRedo()
    {
        if (encounter != null && !EditorApplication.isPlayingOrWillChangePlaymode)
            AssetDatabase.SaveAssetIfDirty(encounter);
        RefreshAll(forceRebuildWaves: true);
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        if (!showSceneGizmos)
            return;

        EncounterRunner runner = FindRunner(out _);
        EncounterSpawnsTab.DrawSceneGizmos(runner, encounter);
    }

    private void SetEditableState(bool canEdit)
    {
        newEncounterBtn?.SetEnabled(canEdit);
        duplicateEncounterBtn?.SetEnabled(canEdit && encounter != null);
        addWaveBtn?.SetEnabled(canEdit && encounter != null);
        panelWaves?.SetEnabled(canEdit);
    }

    private void RefreshAll() => RefreshAll(forceRebuildWaves: false, rebuildRoster: true);

    private void RefreshAll(bool forceRebuildWaves, bool rebuildRoster = true)
    {
        if (wavesTab == null)
            return;

        bool canEdit = !EditorApplication.isPlayingOrWillChangePlaymode;
        SetEditableState(canEdit);

        EncounterRunner runner = FindRunner(out bool ambiguous);

        if (encounter == null || serializedEncounter == null)
        {
            wavesTab.Clear();
            assignArenaBtn.SetEnabled(false);
            playtestBtn.SetEnabled(false);
            startWavePicker.choices = new List<string> { "Wave 1" };
            startWavePicker.SetValueWithoutNotify("Wave 1");
            startWavePicker.SetEnabled(false);
            assignmentStatus.text = "";
            waveCountLabel.text = "Waves";
            telemetrySummary.text = "Select an encounter asset or create one with New.";
            UpdateValidationPill(0, 0, hasEncounter: false);
            SetStatus("Select an encounter asset or create one with New.");
            if ((ActiveTab)activeTabIndex == ActiveTab.Spawns) spawnsTab.Build(runner, null, canEdit);
            if ((ActiveTab)activeTabIndex == ActiveTab.Roster) rosterTab.Build(canEdit);
            if ((ActiveTab)activeTabIndex == ActiveTab.Balance) balanceTab.Build(null, runner, null);
            if ((ActiveTab)activeTabIndex == ActiveTab.Playtest) playtestTab.Build(null, runner);
            SceneView.RepaintAll();
            return;
        }

        serializedEncounter.UpdateIfRequiredOrScript();
        var metrics = EncounterValidator.Evaluate(encounter, runner);

        if (forceRebuildWaves || !wavesTab.MatchesStructure(encounter))
            wavesTab.Build(serializedEncounter, encounter, runner, metrics);
        wavesTab.RefreshValidation(encounter, runner);

        bool assigned = runner != null && runner.Definition == encounter;
        assignArenaBtn.SetEnabled(canEdit && runner != null && !assigned);
        playtestBtn.SetEnabled(canEdit && runner != null && encounter.Waves.Count > 0);
        assignmentStatus.text = assigned
            ? $"Assigned to {runner.name} ({runner.gameObject.scene.name})"
            : runner != null ? "Click Assign to Arena (or ▶ Playtest)" : "";

        // Start Wave Picker for Playtest Jump
        var waveChoices = new List<string>(encounter.Waves.Count);
        for (int i = 0; i < encounter.Waves.Count; i++)
            waveChoices.Add($"Wave {i + 1}: {encounter.Waves[i].DisplayName(i)}");
        if (waveChoices.Count == 0)
            waveChoices.Add("Wave 1");

        int prevIdx = Mathf.Clamp(startWavePicker.index, 0, waveChoices.Count - 1);
        startWavePicker.choices = waveChoices;
        startWavePicker.SetValueWithoutNotify(waveChoices[prevIdx]);
        startWavePicker.SetEnabled(canEdit && encounter.Waves.Count > 0);

        waveCountLabel.text = encounter.Waves.Count == 1 ? "1 Wave" : $"{encounter.Waves.Count} Waves";
        telemetrySummary.text =
            $"{metrics.WaveCount}W · {metrics.TotalEnemies} Enemies ({metrics.MeleeCount}M / {metrics.RangedCount}R) · {metrics.TotalEffectiveHP} Total HP · Threat {Mathf.RoundToInt(metrics.TotalThreatScore)}";
        UpdateValidationPill(metrics.ErrorCount, metrics.WarningCount + balanceTab.WarningCount(encounter, runner), hasEncounter: true);

        SetStatus(ambiguous
            ? "Multiple arena runners match this selection. Use the runner Inspector to choose the assignment."
            : runner == null ? "Open an arena scene with an EncounterRunner to assign, manage spawns, and validate NavMesh."
            : null);

        if ((ActiveTab)activeTabIndex == ActiveTab.Spawns)
            spawnsTab.Build(runner, encounter, canEdit);
        else if ((ActiveTab)activeTabIndex == ActiveTab.Roster && rebuildRoster)
            rosterTab.Build(canEdit);
        else if ((ActiveTab)activeTabIndex == ActiveTab.Balance)
            balanceTab.Build(encounter, runner, serializedEncounter);
        else if ((ActiveTab)activeTabIndex == ActiveTab.Playtest)
            playtestTab.Build(encounter, runner);

        SceneView.RepaintAll();
    }

    private void UpdateValidationPill(int errors, int warnings, bool hasEncounter)
    {
        validationPill.RemoveFromClassList("pill-ok");
        validationPill.RemoveFromClassList("pill-warn");
        validationPill.RemoveFromClassList("pill-err");

        if (!hasEncounter)
        {
            validationPill.text = "No Asset";
            validationPill.AddToClassList("pill-warn");
            return;
        }

        if (errors > 0)
        {
            validationPill.text = errors == 1 ? "1 Error" : $"{errors} Errors";
            validationPill.AddToClassList("pill-err");
        }
        else if (warnings > 0)
        {
            validationPill.text = warnings == 1 ? "1 Warning" : $"{warnings} Warnings";
            validationPill.AddToClassList("pill-warn");
        }
        else
        {
            validationPill.text = "Valid";
            validationPill.AddToClassList("pill-ok");
        }
    }

    private void EditWaves(string undoName, Action<SerializedProperty> edit)
    {
        if (serializedEncounter == null || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        serializedEncounter.Update();
        Undo.SetCurrentGroupName(undoName);
        edit(serializedEncounter.FindProperty("waves"));
        if (serializedEncounter.ApplyModifiedProperties())
            AssetDatabase.SaveAssetIfDirty(encounter);

        RefreshAll(forceRebuildWaves: true);
    }

    private void ChooseNewEncounterPath()
    {
        string path = EditorUtility.SaveFilePanelInProject(
            "New Encounter", "NewEncounter", "asset",
            "Choose where to save the new encounter.", "Assets/Encounters");
        if (string.IsNullOrEmpty(path))
            return;

        if (AssetDatabase.LoadMainAssetAtPath(path) != null || System.IO.File.Exists(path))
        {
            EditorUtility.DisplayDialog("New Encounter", "Choose a path that does not already contain an asset.", "OK");
            return;
        }

        var asset = CreateInstance<EncounterDefinition>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssetIfDirty(asset);
        Select(asset);
    }

    private void DuplicateEncounter()
    {
        if (encounter == null) return;
        string sourcePath = AssetDatabase.GetAssetPath(encounter);
        string destPath = AssetDatabase.GenerateUniqueAssetPath(sourcePath);
        if (AssetDatabase.CopyAsset(sourcePath, destPath))
        {
            AssetDatabase.SaveAssets();
            var copy = AssetDatabase.LoadAssetAtPath<EncounterDefinition>(destPath);
            if (copy != null)
                Select(copy);
        }
    }

    private void AssignToArena()
    {
        if (encounter == null || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EncounterRunner runner = FindRunner(out _);
        if (runner == null || runner.Definition == encounter)
            return;

        using var serializedRunner = new SerializedObject(runner);
        Undo.SetCurrentGroupName("Assign encounter to arena");
        serializedRunner.FindProperty("encounter").objectReferenceValue = encounter;
        serializedRunner.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        RefreshAll();
    }

    private void StartPlaytest()
    {
        if (encounter == null || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EncounterRunner runner = FindRunner(out _);
        if (runner == null)
            return;

        if (runner.Definition != encounter)
            AssignToArena();

        int waveIndex = Mathf.Max(0, startWavePicker.index);
        SessionState.SetInt(EncounterRunner.PlaytestStartWaveKey, waveIndex);
        EditorApplication.isPlaying = true;
    }

    private EncounterRunner FindRunner(out bool ambiguous)
    {
        ambiguous = false;
        var scene = SceneManager.GetActiveScene();
        if (!scene.isLoaded)
            return null;

        EncounterRunner match = null;
        EncounterRunner soleRunner = null;
        int count = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (EncounterRunner runner in root.GetComponentsInChildren<EncounterRunner>(true))
            {
                soleRunner = runner;
                count++;
                if (runner.Definition != encounter)
                    continue;
                if (match != null)
                {
                    ambiguous = true;
                    return null;
                }
                match = runner;
            }
        }
        ambiguous = match == null && count > 1;
        return match != null ? match : count == 1 ? soleRunner : null;
    }

    private void SetStatus(string text)
    {
        sceneStatus.text = text ?? "";
        sceneStatus.style.display = text == null ? DisplayStyle.None : DisplayStyle.Flex;
    }
}
