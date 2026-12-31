using System;
using System.Collections.Generic;
using UnityEngine;

public class CommandService : ICommandService {
    // Каждая секунда ожидания будто бы приближает приказ, иначе дальние не выполнят никогда: рядом всегда найдётся новый
    private const float CloserPerSecond = 0.15f;

    private readonly Dictionary<int, float> _givenAt = new();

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
        foreach ((int id, CommandTarget target) in JobTargets) {
            float distance = Storeys.GetWalkDistance(from, target.transform.position) - (Time.time - _givenAt[id]) * CloserPerSecond;
            if (distance < best && !target.Data.Reserved && isSuitable(target)) {
                nearest = target;
                best = distance;
            }
        }

        return nearest;
    }

    public void RegisterJob(int id, CommandTarget target) {
        JobTargets.Add(id, target);
        _givenAt[id] = Time.time;
    }

    public void UnregisterJob(int targetId) {
        JobTargets.Remove(targetId);
        _givenAt.Remove(targetId);
    }
}