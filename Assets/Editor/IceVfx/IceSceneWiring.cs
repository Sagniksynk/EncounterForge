using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// One-time wiring of the element swap, Ice Spikes spell, HUD label and Knight animation into SampleScene.
public static class IceSceneWiring
{
    private const string ControllerPath = "Assets/Animations/Player/Knight.controller";
    private const string ClipFbx = "Assets/3D Assets/Anims/Animations/fbx/Rig_Medium/Rig_Medium_CombatMelee.fbx";
    private const string Fx = "Assets/Prefabs/Effects/";
    private const string NovaClip = "Assets/Animations/Player/Ice Nova Slam.anim";

    public static string Run()
    {
        WireAnimator();
        WireNovaAnimator();
        WireScene();
        WireNova();
        return "wired";
    }

    private static void WireAnimator()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller.parameters.All(p => p.name != "IceSpikes"))
            controller.AddParameter("IceSpikes", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        var clip = AssetDatabase.LoadAllAssetsAtPath(ClipFbx).OfType<AnimationClip>()
            .First(c => c.name == "Melee_1H_Attack_Jump_Chop");
        AnimatorState existing = machine.states.FirstOrDefault(s => s.state.name == "Ice Spikes Cast").state;
        if (existing != null)
        {
            existing.motion = clip;
            existing.speed = 1.5f;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return;
        }

        AnimatorState locomotion = machine.states.First(s => s.state.name == "Locomotion").state;
        AnimatorState cast = machine.AddState("Ice Spikes Cast");
        cast.motion = clip;
        cast.speed = 1.5f;

        AnimatorStateTransition entry = machine.AddAnyStateTransition(cast);
        entry.hasExitTime = false;
        entry.duration = 0.055f;
        entry.canTransitionToSelf = false;
        entry.AddCondition(AnimatorConditionMode.If, 0f, "IceSpikes");
        entry.AddCondition(AnimatorConditionMode.IfNot, 0f, "Defeated");

        AnimatorStateTransition exit = cast.AddTransition(locomotion);
        exit.hasExitTime = true;
        exit.exitTime = 0.9f;
        exit.duration = 0.1f;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void WireNovaAnimator()
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller.parameters.All(p => p.name != "IceNova"))
            controller.AddParameter("IceNova", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(NovaClip);
        AnimatorState existing = machine.states.FirstOrDefault(s => s.state.name == "Ice Nova Slam").state;
        if (existing != null)
        {
            existing.motion = clip;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return;
        }

        AnimatorState locomotion = machine.states.First(s => s.state.name == "Locomotion").state;
        AnimatorState slam = machine.AddState("Ice Nova Slam");
        slam.motion = clip;

        AnimatorStateTransition entry = machine.AddAnyStateTransition(slam);
        entry.hasExitTime = false;
        entry.duration = 0.08f;
        entry.canTransitionToSelf = false;
        entry.AddCondition(AnimatorConditionMode.If, 0f, "IceNova");
        entry.AddCondition(AnimatorConditionMode.IfNot, 0f, "Defeated");

        AnimatorStateTransition exit = slam.AddTransition(locomotion);
        exit.hasExitTime = true;
        exit.exitTime = 0.92f;
        exit.duration = 0.12f;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
    }

    private static void WireNova()
    {
        GameObject player = GameObject.Find("Player");
        var ice = new SerializedObject(player.GetComponent<PlayerIceSpikes>());
        var nova = player.GetComponent<PlayerIceNova>() ?? Undo.AddComponent<PlayerIceNova>(player);
        var so = new SerializedObject(nova);
        so.FindProperty("encounter").objectReferenceValue = ice.FindProperty("encounter").objectReferenceValue;
        so.FindProperty("boundary").objectReferenceValue = ice.FindProperty("boundary").objectReferenceValue;
        so.FindProperty("leftHand").objectReferenceValue = Bone(player, "handslot.l");
        so.FindProperty("rightHand").objectReferenceValue = Bone(player, "handslot.r");
        so.FindProperty("chargePrefab").objectReferenceValue = Load("IceNovaCharge");
        so.FindProperty("novaPrefab").objectReferenceValue = Load("IceNova");
        so.FindProperty("frozenMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(IceVfxAssets.FrozenMaterial);
        so.FindProperty("freezeFxPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(IceVfxBuilder.FreezeAuraPrefab);
        so.FindProperty("bodyShatterPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(IceVfxBuilder.BodyShatterPrefab);
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(player.scene);
        EditorSceneManager.SaveScene(player.scene);
    }

    private static Transform Bone(GameObject player, string name) =>
        player.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

    private static void WireScene()
    {
        GameObject player = GameObject.Find("Player");
        var fireRain = player.GetComponent<PlayerFireRain>();
        var fireSerialized = new SerializedObject(fireRain);

        var element = player.GetComponent<PlayerElement>() ?? Undo.AddComponent<PlayerElement>(player);
        var ice = player.GetComponent<PlayerIceSpikes>() ?? Undo.AddComponent<PlayerIceSpikes>(player);
        var iceSerialized = new SerializedObject(ice);
        iceSerialized.FindProperty("encounter").objectReferenceValue = fireSerialized.FindProperty("encounter").objectReferenceValue;
        iceSerialized.FindProperty("boundary").objectReferenceValue = fireSerialized.FindProperty("boundary").objectReferenceValue;
        iceSerialized.FindProperty("smashPoint").objectReferenceValue = EnsureSmashPoint(player);
        iceSerialized.FindProperty("castPrefab").objectReferenceValue = Load("IceCastBurst");
        iceSerialized.FindProperty("headPrefab").objectReferenceValue = Load("IceHeadOrb");
        iceSerialized.FindProperty("segmentPrefab").objectReferenceValue = Load("IceSpikeSegment");
        iceSerialized.FindProperty("shatterPrefab").objectReferenceValue = Load("IceShatter");
        iceSerialized.ApplyModifiedProperties();

        var overlay = Object.FindAnyObjectByType<EncounterDebugOverlay>();
        Transform hud = overlay.transform.root;
        Transform existing = hud.Find("Element Indicator");
        if (existing == null)
        {
            var go = new GameObject("Element Indicator", typeof(RectTransform), typeof(Text), typeof(ElementIndicator));
            Undo.RegisterCreatedObjectUndo(go, "Add Element Indicator");
            go.transform.SetParent(hud, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(320f, 80f);

            var text = go.GetComponent<Text>();
            var readout = new SerializedObject(overlay).FindProperty("readout").objectReferenceValue as Text;
            text.font = readout != null ? readout.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 28;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.UpperRight;
            text.supportRichText = true;
            text.raycastTarget = false;
            text.text = "FIRE";

            var indicator = go.GetComponent<ElementIndicator>();
            var so = new SerializedObject(indicator);
            so.FindProperty("element").objectReferenceValue = element;
            so.FindProperty("label").objectReferenceValue = text;
            so.ApplyModifiedProperties();
        }

        EditorSceneManager.MarkSceneDirty(player.scene);
        EditorSceneManager.SaveScene(player.scene);
    }

    private static Transform EnsureSmashPoint(GameObject player)
    {
        Transform axe = player.GetComponentsInChildren<Transform>(true).First(t => t.name == "One-handed Axe");
        Transform point = axe.Find("Ice Smash Point");
        if (point == null)
        {
            point = new GameObject("Ice Smash Point").transform;
            Undo.RegisterCreatedObjectUndo(point.gameObject, "Add Ice Smash Point");
            point.SetParent(axe, false);
        }

        point.localPosition = new Vector3(-0.13f, 0.73f, -0.04f);
        point.localRotation = Quaternion.identity;
        return point;
    }

    private static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Fx + name + ".prefab");
}
