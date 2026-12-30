using System;
using System.Collections.Generic;

public interface ICommandService : IService {
    public Dictionary<int, CommandTarget> JobTargets { get; }
    public void HandleCommandRequest(CommandType type, bool withSelectedSettler);
    CommandTarget GetJob(Func<CommandTarget, bool> isSuitable);
    CommandTarget GetNearestJob(UnityEngine.Vector2 from, Func<CommandTarget, bool> isSuitable);
    void RegisterJob(int id, CommandTarget target);
    void UnregisterJob(int targetId);
}