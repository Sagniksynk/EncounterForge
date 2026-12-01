using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

internal sealed class EncounterRosterTab
{
    private readonly ScrollView container;
    private readonly Action onAssetEdited;
    private bool isBinding;

    public EncounterRosterTab(ScrollView container, Action onAssetEdited)
    {
        this.container = container;
        this.onAssetEdited = onAssetEdited;
    }

    public void Build(bool canEdit)
    {
        isBinding = true;
        container.Unbind();
        container.Clear();

        // Archetypes Section
        var archHeader = new VisualElement();
        archHeader.AddToClassList("section-header");
        container.Add(archHeader);

        var archTitle = new Label("Enemy Archetypes");
        archTitle.AddToClassList("heading");
        archHeader.Add(archTitle);

        var newArchBtn = new Button(CreateNewArchetype) { text = "+ New Archetype", name = "new-archetype" };
        newArchBtn.AddToClassList("compact-btn");
        newArchBtn.SetEnabled(canEdit);
        archHeader.Add(newArchBtn);

        var archetypes = FindAssets<EnemyArchetype>();
        if (archetypes.Count == 0)
            container.Add(new HelpBox("No EnemyArchetype assets found in project.", HelpBoxMessageType.Info));

        foreach (var arch in archetypes)
        {
            var card = new VisualElement();
            card.AddToClassList("roster-card");
            container.Add(card);

            var rowHeader = new VisualElement();
            rowHeader.AddToClassList("wave-header");
            card.Add(rowHeader);

            var title = new Label(arch.name);
            title.AddToClassList("wave-title");
            rowHeader.Add(title);

            var status = new Label(arch.IsValid ? "Valid" : "Invalid");
            status.AddToClassList("status-pill");
            status.AddToClassList(arch.IsValid ? "pill-ok" : "pill-err");
            rowHeader.Add(status);

            var ping = new Button(() => EditorGUIUtility.PingObject(arch)) { text = "Ping" };
            ping.AddToClassList("compact-btn");
            rowHeader.Add(ping);

            var so = new SerializedObject(arch);
            var fields = new VisualElement();
            fields.AddToClassList("roster-fields");
            card.Add(fields);

            AddBoundAssetField(fields, so.FindProperty("maxHealth"), arch, "Max HP", "field-sm", canEdit);
            AddBoundAssetField(fields, so.FindProperty("moveSpeed"), arch, "Move Speed", "field-sm", canEdit);
            AddBoundAssetField(fields, so.FindProperty("ability"), arch, "Ability", "field-grow", canEdit);
        }

        // Abilities Section
        var abilHeader = new VisualElement();
        abilHeader.AddToClassList("section-header");
        container.Add(abilHeader);

        var abilTitle = new Label("Combat Abilities");
        abilTitle.AddToClassList("heading");
        abilHeader.Add(abilTitle);

        var newAbilBtn = new Button(CreateNewAbility) { text = "+ New Ability", name = "new-ability" };
        newAbilBtn.AddToClassList("compact-btn");
        newAbilBtn.SetEnabled(canEdit);
        abilHeader.Add(newAbilBtn);

        var abilities = FindAssets<Ability>();
        if (abilities.Count == 0)
            container.Add(new HelpBox("No Ability assets found in project.", HelpBoxMessageType.Info));

        foreach (var abil in abilities)
        {
            var card = new VisualElement();
            card.AddToClassList("roster-card");
            container.Add(card);

            var rowHeader = new VisualElement();
            rowHeader.AddToClassList("wave-header");
            card.Add(rowHeader);

            var title = new Label(abil.name);
            title.AddToClassList("wave-title");
            rowHeader.Add(title);

            float cycle = Mathf.Max(0.1f, abil.Windup + abil.Cooldown);
            var dpsPill = new Label($"{abil.Type} · {abil.Damage / cycle:0.0} DPS");
            dpsPill.AddToClassList("pill-badge");
            rowHeader.Add(dpsPill);

            var ping = new Button(() => EditorGUIUtility.PingObject(abil)) { text = "Ping" };
            ping.AddToClassList("compact-btn");
            rowHeader.Add(ping);

            var so = new SerializedObject(abil);
            var fields = new VisualElement();
            fields.AddToClassList("roster-fields");
            card.Add(fields);

            AddBoundAssetField(fields, so.FindProperty("type"), abil, "Type", "field-sm", canEdit);
            AddBoundAssetField(fields, so.FindProperty("damage"), abil, "Damage", "field-xs", canEdit);
            AddBoundAssetField(fields, so.FindProperty("range"), abil, "Range", "field-xs", canEdit);
            AddBoundAssetField(fields, so.FindProperty("windup"), abil, "Windup", "field-xs", canEdit);
            AddBoundAssetField(fields, so.FindProperty("cooldown"), abil, "Cooldown", "field-xs", canEdit);
        }

        container.schedule.Execute(() => isBinding = false);
    }

    private void AddBoundAssetField(VisualElement parent, SerializedProperty prop, UnityEngine.Object asset, string label, string cssClass, bool canEdit)
    {
        if (prop == null) return;
        var field = new PropertyField(prop, label);
        if (!string.IsNullOrEmpty(cssClass))
            field.AddToClassList(cssClass);
        field.SetEnabled(canEdit);
        parent.Add(field);
        field.BindProperty(prop);
        field.RegisterValueChangeCallback(_ =>
        {
            if (isBinding) return;
            if (asset != null)
                AssetDatabase.SaveAssetIfDirty(asset);
            container.schedule.Execute(() => onAssetEdited?.Invoke());
        });
    }

    private void CreateNewArchetype()
    {
        string path = EditorUtility.SaveFilePanelInProject(
            "New Enemy Archetype", "NewArchetype", "asset",
            "Choose where to save the new EnemyArchetype.", "Assets/Encounters/Archetypes");
        if (string.IsNullOrEmpty(path)) return;

        var asset = ScriptableObject.CreateInstance<EnemyArchetype>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(asset);
        onAssetEdited?.Invoke();
    }

    private void CreateNewAbility()
    {
        string path = EditorUtility.SaveFilePanelInProject(
            "New Combat Ability", "NewAbility", "asset",
            "Choose where to save the new Ability.", "Assets/Encounters/Abilities");
        if (string.IsNullOrEmpty(path)) return;

        var asset = ScriptableObject.CreateInstance<Ability>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        EditorGUIUtility.PingObject(asset);
        onAssetEdited?.Invoke();
    }

    private static List<T> FindAssets<T>() where T : ScriptableObject
    {
        var results = new List<T>();
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { "Assets" });
        for (int i = 0; i < guids.Length; i++)
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
            if (asset != null)
                results.Add(asset);
        }
        results.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        return results;
    }
}
