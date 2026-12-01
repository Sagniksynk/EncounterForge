using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;

internal sealed class EncounterSpawnsTab
{
    private readonly ScrollView container;
    private readonly Action onChanged;

    public EncounterSpawnsTab(ScrollView container, Action onChanged)
    {
        this.container = container;
        this.onChanged = onChanged;
    }

    public void Build(EncounterRunner runner, EncounterDefinition encounter, bool canEdit)
    {
        container.Clear();

        if (runner == null)
        {
            container.Add(new HelpBox("Open an arena scene with an EncounterRunner to manage spawn markers.", HelpBoxMessageType.Info));
            return;
        }

        var topRow = new VisualElement();
        topRow.AddToClassList("section-header");
        container.Add(topRow);

        var info = new Label($"Active Runner: {runner.name}");
        info.AddToClassList("heading");
        topRow.Add(info);

        var addBtn = new Button(() => AddSpawnMarker(runner)) { text = "+ Add Spawn Marker", name = "add-spawn-marker" };
        addBtn.AddToClassList("primary-btn");
        addBtn.SetEnabled(canEdit);
        topRow.Add(addBtn);

        AddFlowSection(runner, canEdit);

        var usage = EncounterValidator.GatherMarkerUsage(encounter);
        var markers = runner.GetAllSpawnMarkers();

        if (markers.Count == 0)
        {
            container.Add(new HelpBox("No spawn markers found on this runner. Click '+ Add Spawn Marker' to create one.", HelpBoxMessageType.Warning));
            return;
        }

        var dynamicSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (runner.DynamicSpawnPoints != null)
        {
            for (int i = 0; i < runner.DynamicSpawnPoints.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(runner.DynamicSpawnPoints[i].id))
                    dynamicSet.Add(runner.DynamicSpawnPoints[i].id.Trim());
            }
        }

        for (int i = 0; i < markers.Count; i++)
        {
            var (id, markerTransform) = markers[i];
            bool isDynamic = dynamicSet.Contains(id);
            bool validNav = markerTransform != null && EncounterValidator.IsOnNavMesh(markerTransform.position);

            var card = new VisualElement();
            card.AddToClassList("spawn-marker-card");
            container.Add(card);

            var header = new VisualElement();
            header.AddToClassList("wave-header");
            card.Add(header);

            var left = new VisualElement();
            left.AddToClassList("row-left");
            header.Add(left);

            var nameField = new TextField { value = id, isDelayed = true };
            nameField.AddToClassList("marker-name-field");
            nameField.SetEnabled(canEdit && isDynamic);
            if (isDynamic)
            {
                string oldId = id;
                nameField.RegisterValueChangedCallback(evt => RenameDynamicMarker(runner, oldId, evt.newValue));
            }
            left.Add(nameField);

            if (isDynamic)
            {
                var groupField = new TextField("Group") { value = GetMarkerGroup(runner, id), isDelayed = true, tooltip = "Tag markers (for example Flank) so a spawn rule can pick among them." };
                groupField.AddToClassList("field-sm");
                groupField.SetEnabled(canEdit);
                string groupId = id;
                groupField.RegisterValueChangedCallback(evt => SetMarkerGroup(runner, groupId, evt.newValue));
                left.Add(groupField);
            }

            var badge = new Label(validNav ? "On NavMesh" : "Off NavMesh");
            badge.AddToClassList("status-pill");
            badge.AddToClassList(validNav ? "pill-ok" : "pill-err");
            left.Add(badge);

            if (!isDynamic)
            {
                var legacyTag = new Label("Legacy");
                legacyTag.AddToClassList("pill-badge");
                left.Add(legacyTag);
            }

            var actions = new VisualElement();
            actions.AddToClassList("actions");
            header.Add(actions);

            var frameBtn = new Button(() =>
            {
                if (markerTransform == null) return;
                Selection.activeGameObject = markerTransform.gameObject;
                SceneView.lastActiveSceneView?.FrameSelected();
            }) { text = "Frame" };
            frameBtn.AddToClassList("compact-btn");
            frameBtn.SetEnabled(markerTransform != null);
            actions.Add(frameBtn);

            var snapBtn = new Button(() => SnapToNavMesh(markerTransform)) { text = "Snap NavMesh" };
            snapBtn.AddToClassList("compact-btn");
            snapBtn.SetEnabled(canEdit && markerTransform != null);
            actions.Add(snapBtn);

            if (isDynamic)
            {
                string removeId = id;
                var delBtn = new Button(() => RemoveDynamicMarker(runner, removeId, markerTransform)) { text = "Remove" };
                delBtn.AddToClassList("compact-btn");
                delBtn.AddToClassList("danger-btn");
                delBtn.SetEnabled(canEdit);
                actions.Add(delBtn);
            }

            string posText = markerTransform != null
                ? $"Pos ({markerTransform.position.x:0.00}, {markerTransform.position.y:0.00}, {markerTransform.position.z:0.00})"
                : "Missing Transform";

            string usageText = "Unused in selected encounter";
            if (usage.TryGetValue(id, out var list) && list.Count > 0)
            {
                var parts = new List<string>(list.Count);
                foreach (var (wNum, cnt) in list)
                    parts.Add($"W{wNum} ×{cnt}");
                usageText = "Used in: " + string.Join(" | ", parts);
            }

            var detail = new Label($"{posText}  ·  {usageText}");
            detail.AddToClassList("muted-label");
            card.Add(detail);
        }
    }

    // Start mode, arena gates, events, difficulty and smart spawns, bound to the runner so edits save with the scene.
    private void AddFlowSection(EncounterRunner runner, bool canEdit)
    {
        var card = new VisualElement();
        card.AddToClassList("spawn-marker-card");
        container.Add(card);

        var title = new Label("Encounter Flow");
        title.AddToClassList("heading");
        card.Add(title);

        var so = new SerializedObject(runner);
        foreach (string name in new[] { "startMode", "gates", "difficulty", "smartSpawnsEnabled" })
        {
            var prop = so.FindProperty(name);
            if (prop == null) continue;
            var field = new PropertyField(prop);
            field.Bind(so);
            field.SetEnabled(canEdit);
            card.Add(field);
        }

        var hint = new Label("Wave and encounter events (doors, music) are on the runner in the Inspector.");
        hint.AddToClassList("muted-label");
        card.Add(hint);

        var buttons = new VisualElement();
        buttons.AddToClassList("actions");
        card.Add(buttons);
        var addTrigger = new Button(() => AddStartTrigger(runner)) { text = "+ Add Start Trigger" };
        addTrigger.AddToClassList("compact-btn");
        addTrigger.SetEnabled(canEdit);
        buttons.Add(addTrigger);
        var ping = new Button(() => Selection.activeGameObject = runner.gameObject) { text = "Select Runner" };
        ping.AddToClassList("compact-btn");
        buttons.Add(ping);
    }

    private static void AddStartTrigger(EncounterRunner runner)
    {
        var go = new GameObject("Encounter Start Trigger");
        Undo.RegisterCreatedObjectUndo(go, "Add encounter start trigger");
        var view = SceneView.lastActiveSceneView;
        go.transform.position = view != null ? view.pivot : runner.transform.position;
        var box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(4f, 3f, 1.5f);
        var trigger = go.AddComponent<EncounterStartTrigger>();
        var triggerSo = new SerializedObject(trigger);
        triggerSo.FindProperty("runner").objectReferenceValue = runner;
        var runnerSo = new SerializedObject(runner);
        triggerSo.FindProperty("player").objectReferenceValue = runnerSo.FindProperty("player").objectReferenceValue;
        triggerSo.ApplyModifiedProperties();
        runnerSo.FindProperty("startMode").enumValueIndex = (int)EncounterRunner.StartMode.OnPlayerEnterTrigger;
        runnerSo.ApplyModifiedProperties();
        Selection.activeGameObject = go;
    }

    private static string GetMarkerGroup(EncounterRunner runner, string id)
    {
        foreach (var point in runner.DynamicSpawnPoints)
        {
            if (string.Equals(point.id?.Trim(), id, StringComparison.OrdinalIgnoreCase))
                return point.group ?? "";
        }

        return "";
    }

    private static void SetMarkerGroup(EncounterRunner runner, string id, string group)
    {
        var so = new SerializedObject(runner);
        var points = so.FindProperty("spawnPoints");
        for (int i = 0; i < points.arraySize; i++)
        {
            var element = points.GetArrayElementAtIndex(i);
            if (!string.Equals(element.FindPropertyRelative("id").stringValue?.Trim(), id, StringComparison.OrdinalIgnoreCase))
                continue;

            Undo.RecordObject(runner, "Change spawn marker group");
            element.FindPropertyRelative("group").stringValue = group?.Trim() ?? "";
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(runner);
            return;
        }
    }

    public static void DrawSceneGizmos(EncounterRunner runner, EncounterDefinition encounter)
    {
        if (runner == null)
            return;

        var usage = EncounterValidator.GatherMarkerUsage(encounter);
        var markers = runner.GetAllSpawnMarkers();

        foreach (var (id, marker) in markers)
        {
            if (marker == null) continue;
            bool onNav = EncounterValidator.IsOnNavMesh(marker.position);
            Vector3 pos = marker.position;

            Handles.color = onNav ? new Color(0.25f, 0.90f, 0.55f, 0.9f) : new Color(0.95f, 0.30f, 0.25f, 0.95f);
            Handles.DrawWireDisc(pos + Vector3.up * 0.06f, Vector3.up, 0.55f);
            Handles.DrawWireDisc(pos + Vector3.up * 0.06f, Vector3.up, 0.22f);
            Handles.DrawLine(pos, pos + Vector3.up * 1.15f);

            string label = id;
            if (usage.TryGetValue(id, out var list) && list.Count > 0)
            {
                var parts = new List<string>(list.Count);
                foreach (var (wNum, cnt) in list)
                    parts.Add($"W{wNum}×{cnt}");
                label += "\n" + string.Join(" ", parts);
            }
            if (!onNav)
                label += "\n[OFF NAVMESH]";

            Handles.Label(pos + Vector3.up * 1.3f, label, EditorStyles.whiteBoldLabel);
        }
    }

    private void AddSpawnMarker(EncounterRunner runner)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, _) in runner.GetAllSpawnMarkers())
            existing.Add(id);

        char letter = 'C';
        string newId = $"Spawn {letter}";
        while (existing.Contains(newId) && letter < 'Z')
        {
            letter++;
            newId = $"Spawn {letter}";
        }
        int suffix = 1;
        while (existing.Contains(newId))
            newId = $"Spawn {++suffix}";

        Vector3 targetPos = runner.transform.position;
        if (NavMesh.SamplePosition(targetPos + new Vector3(-2.5f, 0f, -2.0f), out NavMeshHit hit, 6f, NavMesh.AllAreas))
            targetPos = hit.position;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName($"Add spawn marker {newId}");
        int group = Undo.GetCurrentGroup();

        var markerObj = new GameObject(newId);
        Undo.RegisterCreatedObjectUndo(markerObj, $"Add spawn marker {newId}");
        markerObj.transform.SetParent(runner.transform, false);
        markerObj.transform.position = targetPos;

        using var so = new SerializedObject(runner);
        var list = so.FindProperty("spawnPoints");
        int idx = list.arraySize;
        list.InsertArrayElementAtIndex(idx);
        var elem = list.GetArrayElementAtIndex(idx);
        elem.FindPropertyRelative("id").stringValue = newId;
        elem.FindPropertyRelative("transform").objectReferenceValue = markerObj.transform;
        so.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        Selection.activeGameObject = markerObj;
        SceneView.RepaintAll();
        onChanged?.Invoke();
    }

    private void RenameDynamicMarker(EncounterRunner runner, string oldId, string newId)
    {
        if (string.IsNullOrWhiteSpace(newId) || string.Equals(oldId, newId.Trim(), StringComparison.Ordinal))
            return;

        string trimmed = newId.Trim();
        using var so = new SerializedObject(runner);
        var list = so.FindProperty("spawnPoints");
        for (int i = 0; i < list.arraySize; i++)
        {
            var elem = list.GetArrayElementAtIndex(i);
            if (string.Equals(elem.FindPropertyRelative("id").stringValue?.Trim(), oldId, StringComparison.OrdinalIgnoreCase))
            {
                Undo.SetCurrentGroupName($"Rename spawn marker to {trimmed}");
                elem.FindPropertyRelative("id").stringValue = trimmed;
                var tr = elem.FindPropertyRelative("transform").objectReferenceValue as Transform;
                if (tr != null)
                {
                    Undo.RecordObject(tr.gameObject, $"Rename spawn marker to {trimmed}");
                    tr.gameObject.name = trimmed;
                }
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
                SceneView.RepaintAll();
                onChanged?.Invoke();
                return;
            }
        }
    }

    private void RemoveDynamicMarker(EncounterRunner runner, string id, Transform markerTransform)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName($"Remove spawn marker {id}");
        int group = Undo.GetCurrentGroup();

        using var so = new SerializedObject(runner);
        var list = so.FindProperty("spawnPoints");
        for (int i = list.arraySize - 1; i >= 0; i--)
        {
            if (string.Equals(list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue?.Trim(), id, StringComparison.OrdinalIgnoreCase))
            {
                list.DeleteArrayElementAtIndex(i);
                break;
            }
        }
        so.ApplyModifiedProperties();

        if (markerTransform != null)
            Undo.DestroyObjectImmediate(markerTransform.gameObject);

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        SceneView.RepaintAll();
        onChanged?.Invoke();
    }

    private void SnapToNavMesh(Transform marker)
    {
        if (marker == null) return;
        if (!NavMesh.SamplePosition(marker.position, out NavMeshHit hit, 8f, NavMesh.AllAreas))
            return;

        Undo.RecordObject(marker, "Snap spawn marker to NavMesh");
        marker.position = hit.position;
        EditorSceneManager.MarkSceneDirty(marker.gameObject.scene);
        SceneView.RepaintAll();
        onChanged?.Invoke();
    }
}
