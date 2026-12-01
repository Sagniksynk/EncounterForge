using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Picks the best spawn marker for a spawn entry that has smart rules (a group, a minimum player distance, or
// "prefer out of sight"). Candidates that are off the NavMesh, have no path to the player or are too close are
// dropped; the rest are scored. If nothing passes, the farthest reachable marker is used.
public static class EncounterSpawnSelector
{
    private const float EyeHeight = 1.5f;
    private const float HiddenBonus = 100f;

    public struct Candidate
    {
        public string Id;
        public Vector3 Position;
    }

    public struct Result
    {
        public int Index;
        public string Reason;
        public float Distance;
        public bool Hidden;
        public bool Reachable;
        public bool UsedFallback;
    }

    // Pure scoring: farther is better, and out of sight gets a large bonus when the spawn asks for it.
    public static float Score(float distance, bool hidden, bool preferHidden, float jitter) =>
        distance + (preferHidden && hidden ? HiddenBonus : 0f) + jitter;

    // Pure rule check for one candidate (before scoring).
    public static bool Passes(float distance, bool reachable, float minDistance, bool requirePath) =>
        distance >= minDistance && (reachable || !requirePath);

    public static Result Pick(IReadOnlyList<Candidate> candidates, Vector3 playerPosition, EncounterDefinition.Spawn rules,
        NavMeshQueryFilter filter, System.Random random)
    {
        var best = new Result { Index = -1 };
        float bestScore = float.NegativeInfinity;
        var fallback = new Result { Index = -1 };
        float fallbackDistance = float.NegativeInfinity;
        Vector3 eye = playerPosition + Vector3.up * EyeHeight;

        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3 position = candidates[i].Position;
            Vector3 flat = position - playerPosition;
            flat.y = 0f;
            float distance = flat.magnitude;
            bool reachable = HasPath(position, playerPosition, filter);
            bool hidden = IsHidden(eye, position);
            var info = new Result { Index = i, Distance = distance, Hidden = hidden, Reachable = reachable };

            if (reachable && distance > fallbackDistance)
            {
                fallbackDistance = distance;
                fallback = info;
            }

            if (!Passes(distance, reachable, rules.MinPlayerDistance, rules.RequirePathToPlayer))
                continue;

            float jitter = (float)random.NextDouble() * 0.5f;
            float score = Score(distance, hidden, rules.PreferOutOfSight, jitter);
            if (score > bestScore)
            {
                bestScore = score;
                best = info;
            }
        }

        if (best.Index >= 0)
        {
            best.Reason = Describe(best);
            return best;
        }

        if (fallback.Index >= 0)
        {
            fallback.UsedFallback = true;
            fallback.Reason = "fallback, " + Describe(fallback);
            return fallback;
        }

        return new Result { Index = candidates.Count > 0 ? 0 : -1, UsedFallback = true, Reason = "fallback, no reachable marker" };
    }

    private static string Describe(Result r) =>
        $"{(r.Hidden ? "hidden" : "in view")}, {r.Distance:0.0} m, {(r.Reachable ? "reachable" : "no path")}";

    public static bool HasPath(Vector3 from, Vector3 to, NavMeshQueryFilter filter)
    {
        if (!NavMesh.SamplePosition(from, out NavMeshHit a, 1.5f, filter) ||
            !NavMesh.SamplePosition(to, out NavMeshHit b, 1.5f, filter))
            return false;

        var path = new NavMeshPath();
        return NavMesh.CalculatePath(a.position, b.position, filter, path) && path.status == NavMeshPathStatus.PathComplete;
    }

    // Out of sight when level geometry blocks the line from the player's eye to the marker.
    public static bool IsHidden(Vector3 eye, Vector3 markerPosition) =>
        Physics.Linecast(eye, markerPosition + Vector3.up * EyeHeight, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
}
