using System;
using System.Collections.Generic;
using UnityEngine;

// Records what really happened in a run, per wave, so a designer can compare it with the forecast. In the Editor the
// last few runs are saved to Library/EncounterForge/Runs.json (per machine, not version-controlled).
public sealed class EncounterTelemetry
{
    private const int KeptRuns = 5;

    [Serializable]
    public sealed class WaveRecord
    {
        public string name;
        public float startedAt;
        public float clearedAt;
        public int playerDamage;
        public int playerHpAtEnd;
        public int spawned;
        public int killed;
        public string outcome = "running";

        public float Seconds => Mathf.Max(0f, clearedAt - startedAt);
    }

    [Serializable]
    public sealed class RunRecord
    {
        public string encounter;
        public string difficulty;
        public string saved;
        public string outcome = "running";
        public float seconds;
        public List<WaveRecord> waves = new();
    }

    [Serializable]
    private sealed class RunLog
    {
        public List<RunRecord> runs = new();
    }

    private readonly float startTime = Time.time;
    private WaveRecord current;

    public RunRecord Run { get; }
    public WaveRecord CurrentWave => current;

    public EncounterTelemetry(string encounterName, string difficulty)
    {
        Run = new RunRecord { encounter = encounterName, difficulty = difficulty };
    }

    public void BeginWave(string name)
    {
        current = new WaveRecord { name = name, startedAt = Time.time - startTime };
        Run.waves.Add(current);
    }

    public void AddSpawned() { if (current != null) current.spawned++; }
    public void AddKill() { if (current != null) current.killed++; }
    public void AddPlayerDamage(int amount) { if (current != null) current.playerDamage += amount; }

    public void EndWave(string outcome, int playerHp)
    {
        if (current == null || current.outcome != "running")
            return;

        current.clearedAt = Time.time - startTime;
        current.playerHpAtEnd = playerHp;
        current.outcome = outcome;
    }

    public void Finish(string outcome, int playerHp)
    {
        if (Run.outcome != "running")
            return;

        EndWave(outcome == "cleared" ? "cleared" : outcome, playerHp);
        Run.outcome = outcome;
        Run.seconds = Time.time - startTime;
        Run.saved = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        Save();
    }

    public static string LogPath =>
        System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath) ?? ".", "Library", "EncounterForge", "Runs.json");

    public static List<RunRecord> LoadRuns()
    {
        try
        {
            if (System.IO.File.Exists(LogPath))
                return JsonUtility.FromJson<RunLog>(System.IO.File.ReadAllText(LogPath))?.runs ?? new List<RunRecord>();
        }
        catch (Exception)
        {
            // A corrupt or locked log must never affect play.
        }

        return new List<RunRecord>();
    }

    private void Save()
    {
#if UNITY_EDITOR
        try
        {
            var runs = LoadRuns();
            runs.Add(Run);
            while (runs.Count > KeptRuns)
                runs.RemoveAt(0);

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(LogPath));
            System.IO.File.WriteAllText(LogPath, JsonUtility.ToJson(new RunLog { runs = runs }, true));
        }
        catch (Exception)
        {
            // Saving the report is best effort.
        }
#endif
    }
}
