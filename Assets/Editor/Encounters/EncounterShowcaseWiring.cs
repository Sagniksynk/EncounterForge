using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// One click setup so the new Encounter Forge features can be shown in the game: adds the in-game showcase panel,
// tags the arena markers as one spawn group, and gives the active encounter's spawns demo spawn rules.
// Window > Encounter Forge > Set Up Showcase In Open Scene. Safe to run again.
public static class EncounterShowcaseWiring
{
    private const string DemoGroup = "Hall";
    private const float DemoMinDistance = 6f;

    [MenuItem("Window/Encounter Forge/Set Up Showcase In Open Scene")]
    public static void MenuRun() => Debug.Log(Run());

    public static string Run()
    {
        var runner = Object.FindAnyObjectByType<EncounterRunner>(FindObjectsInactive.Include);
        if (runner == null)
            return "No EncounterRunner in the open scene.";

        var runnerSo = new SerializedObject(runner);
        TagMarkers(runnerSo, runner);
        AddGates(runnerSo);
        ApplyDemoRules(runner.Definition);
        AddShowcase(runner);
        runnerSo.ApplyModifiedProperties();
        EditorUtility.SetDirty(runner);
        EditorSceneManager.MarkSceneDirty(runner.gameObject.scene);
        EditorSceneManager.SaveScene(runner.gameObject.scene);
        return $"Showcase ready in {runner.gameObject.scene.name}: group '{DemoGroup}', min distance {DemoMinDistance} m.";
    }

    // The legacy A/B markers become list entries too, so they can carry a group. The runner resolves list entries first.
    private static void TagMarkers(SerializedObject runnerSo, EncounterRunner runner)
    {
        var points = runnerSo.FindProperty("spawnPoints");
        foreach (string legacy in new[] { "spawnA", "spawnB" })
        {
            var transform = runnerSo.FindProperty(legacy).objectReferenceValue as Transform;
            if (transform == null)
                continue;

            string id = legacy == "spawnA" ? "Spawn A" : "Spawn B";
            if (!Enumerable.Range(0, points.arraySize).Any(i =>
                    points.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == id))
            {
                points.InsertArrayElementAtIndex(points.arraySize);
                var added = points.GetArrayElementAtIndex(points.arraySize - 1);
                added.FindPropertyRelative("id").stringValue = id;
                added.FindPropertyRelative("transform").objectReferenceValue = transform;
            }
        }

        for (int i = 0; i < points.arraySize; i++)
            points.GetArrayElementAtIndex(i).FindPropertyRelative("group").stringValue = DemoGroup;
    }

    // A scene that has a closing gate shows it in the panel through the runner's gate list.
    private static void AddGates(SerializedObject runnerSo)
    {
        var entrance = Object.FindAnyObjectByType<DungeonArenaEntrance>(FindObjectsInactive.Include);
        if (entrance == null)
            return;

        var gate = new SerializedObject(entrance).FindProperty("closedGate").objectReferenceValue as GameObject;
        var gates = runnerSo.FindProperty("gates");
        if (gate == null || Enumerable.Range(0, gates.arraySize).Any(i => gates.GetArrayElementAtIndex(i).objectReferenceValue == gate))
            return;

        gates.InsertArrayElementAtIndex(gates.arraySize);
        gates.GetArrayElementAtIndex(gates.arraySize - 1).objectReferenceValue = gate;
    }

    private static void ApplyDemoRules(EncounterDefinition encounter)
    {
        if (encounter == null)
            return;

        var so = new SerializedObject(encounter);
        var waves = so.FindProperty("waves");
        for (int w = 0; w < waves.arraySize; w++)
        {
            var spawns = waves.GetArrayElementAtIndex(w).FindPropertyRelative("spawns");
            for (int s = 0; s < spawns.arraySize; s++)
            {
                var spawn = spawns.GetArrayElementAtIndex(s);
                spawn.FindPropertyRelative("spawnGroup").stringValue = DemoGroup;
                spawn.FindPropertyRelative("minPlayerDistance").floatValue = DemoMinDistance;
                spawn.FindPropertyRelative("preferOutOfSight").boolValue = true;
                spawn.FindPropertyRelative("requirePathToPlayer").boolValue = true;
            }
        }

        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(encounter);
        AssetDatabase.SaveAssetIfDirty(encounter);
    }

    private static void AddShowcase(EncounterRunner runner)
    {
        var showcase = Object.FindAnyObjectByType<EncounterShowcase>(FindObjectsInactive.Include);
        if (showcase == null)
        {
            var go = new GameObject("Encounter Forge Showcase");
            showcase = go.AddComponent<EncounterShowcase>();
        }

        var so = new SerializedObject(showcase);
        so.FindProperty("runner").objectReferenceValue = runner;
        so.FindProperty("playerAttack").objectReferenceValue = Object.FindAnyObjectByType<PlayerMeleeAttack>();
        so.ApplyModifiedProperties();
    }
}
