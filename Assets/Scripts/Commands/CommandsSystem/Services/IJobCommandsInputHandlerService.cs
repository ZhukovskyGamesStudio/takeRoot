using System;
using UniRx;
using UnityEngine;

public interface IJobCommandsInputHandlerService : IService {
    public Action<JobType> OnJobChanged { get; set; }
    public ReactiveProperty<JobType> PendingCommand { get; set; }
    public bool IsEnabled { get; set; }

    // Возвращает true, если приказ забрал себе поселенец под прямым управлением
    // Приказы отданы: рамкой сразу многим или кликом одному
    public Action<System.Collections.Generic.IReadOnlyList<CommandTarget>> OnOrdered { get; set; }
    public Func<CommandTarget, JobType, bool> DirectOrder { get; set; }

    // То же для приказа «исследовать»: он указывает на клетку, а не на предмет
    public Func<Vector2Int, bool> DirectMove { get; set; }
}