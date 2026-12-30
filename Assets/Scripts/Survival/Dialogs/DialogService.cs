using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Вопросы игроку. По сети окна не передаются: город открыт только в соло
    public class DialogService : IDialogService {
        private readonly Queue<SurvivalDialog> _waiting = new();
        private float _speed = 1f;

        public SurvivalDialog Current { get; private set; }
        public event Action<SurvivalDialog> Shown;
        public event Action Closed;

        public void Show(SurvivalDialog dialog) {
            _waiting.Enqueue(dialog);
            if (Current == null) {
                ShowNext();
            }
        }

        public void Choose(int answer) {
            SurvivalDialog dialog = Current;
            if (dialog == null) {
                return;
            }

            Current = null;
            Closed?.Invoke();
            Time.timeScale = _speed;
            dialog.OnAnswer?.Invoke(answer);
            if (Current == null && _waiting.Count > 0) {
                ShowNext();
            }
        }

        private void ShowNext() {
            Current = _waiting.Dequeue();

            // Не через ITimeScaleService: та пауза стоит заряда машины времени
            _speed = Mathf.Max(1f, Time.timeScale);
            Time.timeScale = 0f;
            Shown?.Invoke(Current);
        }
    }
}
