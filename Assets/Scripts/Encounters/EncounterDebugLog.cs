using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

internal sealed class EncounterDebugLog
{
    private const int Capacity = 6;
    private readonly float startTime = Time.time;
    private readonly List<string> entries = new(Capacity);
    private readonly Dictionary<Health, Action> subscriptions = new();

    public IReadOnlyList<string> Entries => entries;
    public int Revision { get; private set; }

    public void Record(string message)
    {
        if (entries.Count == Capacity)
            entries.RemoveAt(Capacity - 1);

        string elapsed = (Time.time - startTime).ToString("0.0", CultureInfo.InvariantCulture);
        entries.Insert(0, $"{elapsed}s  {message}");
        Revision++;
    }

    public void Track(Health health, string label)
    {
        int previous = health.Current;
        void OnChanged()
        {
            int current = health.Current;
            int lost = previous - current;
            previous = current;
            if (lost <= 0)
                return;

            Record($"{label} hit (-{lost} HP).");
            if (current == 0)
                Record($"{label} defeated.");
        }

        subscriptions.Add(health, OnChanged);
        health.Changed += OnChanged;
    }

    public void Untrack(Health health)
    {
        if (subscriptions.Remove(health, out Action callback))
            health.Changed -= callback;
    }

    public void StopTracking()
    {
        foreach (var subscription in subscriptions)
            subscription.Key.Changed -= subscription.Value;

        subscriptions.Clear();
    }
}
