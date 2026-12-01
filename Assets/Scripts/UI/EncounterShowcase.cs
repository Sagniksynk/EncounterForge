using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// In-game panel that shows what Encounter Forge is doing, live: encounter flow and events, the balance forecast next
// to what actually happened, spawn decisions, difficulty, and playtest controls. Editor and development builds only.
// F1 shows or hides it. F5 skip wave, F6 restart wave, F7 kill all, F8 god mode, F9 difficulty, F10 smart spawns.
[DefaultExecutionOrder(300)]
public sealed class EncounterShowcase : MonoBehaviour
{
    private const int FeedSize = 9;
    private const float DesignHeight = 1080f;

    [SerializeField] private EncounterRunner runner;
    [SerializeField] private PlayerMeleeAttack playerAttack;
    [SerializeField] private bool startVisible = true;

    private enum Tab { Flow, Forecast, Playtest }

    private readonly List<string> feed = new();
    private Tab tab;
    private bool visible;
    [System.NonSerialized] private GUIStyle label, header, small, button, tabButton, box;
    [System.NonSerialized] private Texture2D fill;
    [System.NonSerialized] private bool stylesReady;
    private EncounterForecast.Result forecast;
    private float forecastAt = -10f;
    private EncounterDefinition.DifficultyLevel forecastLevel;

    private void Awake()
    {
        if (!EncounterRunner.DebugEnabled || runner == null)
        {
            enabled = false;
            return;
        }

        visible = startVisible;
    }

    private void OnEnable()
    {
        if (runner != null)
            runner.FlowEvent += OnFlow;
    }

    private void OnDisable()
    {
        if (runner != null)
            runner.FlowEvent -= OnFlow;
    }

    private void OnFlow(string message)
    {
        feed.Insert(0, $"{Time.timeSinceLevelLoad:0.0}s  {message}");
        if (feed.Count > FeedSize)
            feed.RemoveAt(feed.Count - 1);
        forecastAt = -10f;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.f1Key.wasPressedThisFrame) visible = !visible;
        if (keyboard.f5Key.wasPressedThisFrame) runner.DebugSkipWave();
        if (keyboard.f6Key.wasPressedThisFrame) runner.DebugRestartWave();
        if (keyboard.f7Key.wasPressedThisFrame) runner.DebugKillAll();
        if (keyboard.f8Key.wasPressedThisFrame) runner.DebugSetGodMode(!runner.GodMode);
        if (keyboard.f9Key.wasPressedThisFrame) CycleDifficulty();
        if (keyboard.f10Key.wasPressedThisFrame) runner.SmartSpawnsEnabled = !runner.SmartSpawnsEnabled;
    }

    private void CycleDifficulty() =>
        runner.Difficulty = (EncounterDefinition.DifficultyLevel)(((int)runner.Difficulty + 1) % 3);

    private void OnGUI()
    {
        if (!visible)
            return;

        EnsureStyles();
        // GUI space is in points, which differ from Screen pixels on scaled displays.
#if UNITY_EDITOR
        float pixelsPerPoint = UnityEditor.EditorGUIUtility.pixelsPerPoint;
#else
        const float pixelsPerPoint = 1f;
#endif
        float guiWidth = Screen.width / pixelsPerPoint;
        float guiHeight = Screen.height / pixelsPerPoint;
        float scale = guiHeight / DesignHeight;
        // Right side, under the element indicator, so it does not cover the encounter debug overlay on the left.
        // The panel is drawn at the origin and moved by the matrix: IMGUI culls anything whose unscaled coordinates
        // fall outside the screen, so a far-right Rect in scaled space would not draw.
        float width = 450f;
        float height = tab == Tab.Forecast ? 600f : tab == Tab.Flow ? 430f : 400f;
        var origin = new Vector3(guiWidth - (width + 18f) * scale, 78f * scale, 0f);
        GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(scale, scale, 1f));
        var area = new Rect(0f, 0f, width, height);
        GUI.Box(area, GUIContent.none, box);
        GUILayout.BeginArea(new Rect(area.x + 12f, area.y + 8f, area.width - 24f, area.height - 16f));

        GUILayout.BeginHorizontal();
        GUILayout.Label("ENCOUNTER FORGE", header);
        GUILayout.FlexibleSpace();
        GUILayout.Label("F1 hide", small);
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        foreach (Tab t in System.Enum.GetValues(typeof(Tab)))
        {
            if (GUILayout.Button(t.ToString(), t == tab ? tabButton : button, GUILayout.Height(26f)))
                tab = t;
        }
        GUILayout.EndHorizontal();
        GUILayout.Space(6f);

        switch (tab)
        {
            case Tab.Flow: DrawFlow(); break;
            case Tab.Forecast: DrawForecast(); break;
            default: DrawPlaytest(); break;
        }

        GUILayout.EndArea();
        GUI.matrix = Matrix4x4.identity;
    }

    private void DrawFlow()
    {
        GUILayout.Label($"Status: {runner.Status}   Start: {runner.Mode}", label);
        GUILayout.Label($"Wave {runner.CurrentWave} / {runner.Definition?.Waves.Count ?? 0}   Enemies left: {runner.EnemiesRemaining}", label);
        GUILayout.Label($"Arena gates: {(runner.GatesClosed ? "CLOSED" : "open")}", label);
        DrawDifficultyRow();

        bool smart = GUILayout.Toggle(runner.SmartSpawnsEnabled, "  Smart spawn rules (F10)", label);
        if (smart != runner.SmartSpawnsEnabled)
            runner.SmartSpawnsEnabled = smart;

        GUILayout.Space(6f);
        GUILayout.Label("Event feed", header);
        if (feed.Count == 0)
            GUILayout.Label("Nothing yet. Start the encounter.", small);
        foreach (string line in feed)
            GUILayout.Label(line, small);
    }

    private void DrawDifficultyRow()
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label("Difficulty (F9):", label, GUILayout.Width(130f));
        foreach (EncounterDefinition.DifficultyLevel level in System.Enum.GetValues(typeof(EncounterDefinition.DifficultyLevel)))
        {
            if (GUILayout.Button(level.ToString(), runner.Difficulty == level ? tabButton : button, GUILayout.Height(24f)))
                runner.Difficulty = level;
        }
        GUILayout.EndHorizontal();
    }

    private void DrawForecast()
    {
        DrawDifficultyRow();
        var health = runner.PlayerHealth;
        float playerHp = health != null ? health.Max : 100f;
        float dps = playerAttack != null ? playerAttack.EstimatedDps : 40f;
        if (forecast == null || runner.Difficulty != forecastLevel || Time.unscaledTime - forecastAt > 1f)
        {
            forecast = EncounterForecast.Evaluate(runner.Definition, runner.Difficulty, playerHp, dps);
            forecastLevel = runner.Difficulty;
            forecastAt = Time.unscaledTime;
        }

        GUILayout.Label($"Player {playerHp:0} HP, {dps:0} DPS.  Predicted vs measured", small);
        var telemetry = runner.Telemetry;
        float maxDamage = 1f;
        foreach (var wave in forecast.Waves)
            maxDamage = Mathf.Max(maxDamage, wave.DamageTaken);

        for (int i = 0; i < forecast.Waves.Count; i++)
        {
            var wave = forecast.Waves[i];
            string flags = (wave.Lethal ? " LETHAL" : "") + (wave.Spike ? " SPIKE" : "") + (wave.TooEasy ? " easy" : "");
            GUILayout.Label($"{wave.Name}: {wave.Enemies} enemies, {wave.EffectiveHP} HP{flags}", label);
            Rect bar = GUILayoutUtility.GetRect(1f, 12f, GUILayout.ExpandWidth(true));
            DrawBar(bar, wave.DamageTaken / maxDamage, wave.Lethal ? Color.red : wave.Spike ? new Color(1f, 0.6f, 0.15f) : new Color(0.35f, 0.75f, 1f));
            string measured = "not played";
            if (telemetry != null && i < telemetry.Run.waves.Count)
            {
                var w = telemetry.Run.waves[i];
                measured = w.outcome == "running" ? $"running, took {w.playerDamage} dmg" : $"{w.Seconds:0.0}s, took {w.playerDamage} dmg ({w.outcome})";
            }
            GUILayout.Label($"   predicted {wave.ClearSeconds:0.0}s, -{wave.DamageTaken:0} HP (left {wave.HpAfter:0})   |   measured {measured}", small);
        }

        GUILayout.Label($"Spikes: {forecast.Spikes}   Lethal: {forecast.Lethal}   Too easy: {forecast.TooEasy}", label);
    }

    private void DrawPlaytest()
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Skip wave (F5)", button, GUILayout.Height(28f))) runner.DebugSkipWave();
        if (GUILayout.Button("Restart wave (F6)", button, GUILayout.Height(28f))) runner.DebugRestartWave();
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Kill all (F7)", button, GUILayout.Height(28f))) runner.DebugKillAll();
        if (GUILayout.Button(runner.GodMode ? "God mode: ON (F8)" : "God mode: off (F8)", runner.GodMode ? tabButton : button, GUILayout.Height(28f)))
            runner.DebugSetGodMode(!runner.GodMode);
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
        GUILayout.Label("This run", header);
        var telemetry = runner.Telemetry;
        if (telemetry == null)
        {
            GUILayout.Label("The run starts with the encounter.", small);
            return;
        }

        GUILayout.Label($"Outcome: {telemetry.Run.outcome}   Difficulty: {telemetry.Run.difficulty}", label);
        foreach (var w in telemetry.Run.waves)
            GUILayout.Label($"{w.name}: {w.outcome}, {w.Seconds:0.0}s, spawned {w.spawned}, killed {w.killed}, took {w.playerDamage} dmg, HP left {w.playerHpAtEnd}", small);
        GUILayout.Label("The full report is saved for the Designer's Playtest tab.", small);
    }

    private void DrawBar(Rect rect, float amount, Color color)
    {
        GUI.color = new Color(1f, 1f, 1f, 0.12f);
        GUI.DrawTexture(rect, fill);
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(amount), rect.height), fill);
        GUI.color = Color.white;
    }

    private void EnsureStyles()
    {
        // A flag, not a null check: Unity can hand back default (non-null) style objects for these fields.
        if (stylesReady && fill != null)
            return;

        stylesReady = true;

        fill = MakeTexture(Color.white);
        label = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        label.normal.textColor = new Color(0.9f, 0.95f, 1f);
        small = new GUIStyle(label) { fontSize = 13 };
        small.normal.textColor = new Color(0.7f, 0.8f, 0.9f);
        header = new GUIStyle(label) { fontSize = 17, fontStyle = FontStyle.Bold };
        header.normal.textColor = new Color(0.45f, 0.85f, 1f);
        button = new GUIStyle(GUI.skin.button) { fontSize = 14 };
        tabButton = new GUIStyle(button) { fontStyle = FontStyle.Bold };
        tabButton.normal.textColor = new Color(0.45f, 0.9f, 1f);
        tabButton.normal.background = button.hover.background;
        box = new GUIStyle(GUI.skin.box);
        box.normal.background = MakeTexture(new Color(0.04f, 0.07f, 0.1f, 0.82f));
    }

    // Textures made in OnGUI are not owned by any scene, so keep them out of unload and Play Mode cleanup.
    private static Texture2D MakeTexture(Color color)
    {
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }
}
