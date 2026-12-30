using System;
using Survival;
using UniRx;
using UnityEngine.UI;

public class CommandPresenter : IDisposable {
    public ReactiveProperty<JobType> PendingCommand;

    private CommandView _view;
    private IJobCommandsInputHandlerService _jobCommandsInputHandler;

    public CommandPresenter(CommandView view, IJobCommandsInputHandlerService jobCommandsInputHandler, ICursorService cursor) {
        _jobCommandsInputHandler = jobCommandsInputHandler;
        PendingCommand = _jobCommandsInputHandler.PendingCommand;
        PendingCommand.Subscribe(cursor.SetToolCursor);

        _view = view;
        LootTools.AddToggles(view);

        foreach (var kvp in _view.Toggles) {
            kvp.Value.isOn = false;
            kvp.Value.onValueChanged.AddListener(isOn => {
                if (isOn) {
                    PendingCommand.Value = kvp.Key;
                } else {
                    if (PendingCommand.Value == kvp.Key) {
                        PendingCommand.Value = JobType.None;
                    }
                }
            });
        }
        _jobCommandsInputHandler.OnJobChanged += (j) => {
            if (j == JobType.None) {
                foreach (var kvp in _view.Toggles) {
                    if (kvp.Value.isOn)
                        kvp.Value.isOn = false;
                }
            } else if (_view.Toggles.TryGetValue(j, out Toggle toggle)) {
                toggle.isOn = !toggle.isOn;
            } else {
                // Инструмент без кнопки всё равно должен включаться с клавиатуры
                PendingCommand.Value = PendingCommand.Value == j ? JobType.None : j;
            }
        };
    }
    
    public void Dispose() {
        PendingCommand?.Dispose();
    }
}