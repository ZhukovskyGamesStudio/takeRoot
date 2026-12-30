using System;
using System.Collections.Generic;
using UnityEngine;

public class CommandService : ICommandService {
    public Dictionary<int, CommandTarget> JobTargets { get; } = new();

    public void HandleCommandRequest(CommandType type, bool withSelectedSettler) {
        switch (type) {
            case CommandType.Search:
                break;
            case CommandType.Destroy:
                break;
            case CommandType.Water:
                break;
        }
    }

    public CommandTarget GetJob(Func<CommandTarget, bool> isSuitable) {
        foreach (KeyValuePair<int, CommandTarget> kvp in JobTargets) {
            CommandTarget jobTarget = kvp.Value;

            if (!jobTarget.Data.Reserved && isSuitable(jobTarget)) {
                return jobTarget;
            }
        }

        return null;
    }

    public CommandTarget GetNearestJob(Vector2 from, Func<CommandTarget, bool> isSuitable) {
        CommandTarget nearest = null;
        float best = float.MaxValue;
        foreach (CommandTarget target in JobTargets.Values) {
            float distance = ((Vector2)target.transform.position - from).sqrMagnitude;
            if (distance < best && !target.Data.Reserved && isSuitable(target)) {
                nearest = target;
                best = distance;
            }
        }

        return nearest;
    }

    public void RegisterJob(int id, CommandTarget target) {
        JobTargets.Add(id, target);
    }

    public void UnregisterJob(int targetId) {
        JobTargets.Remove(targetId);
    }
}