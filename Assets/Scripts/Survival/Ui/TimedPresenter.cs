using UniRx;
using UnityEngine;

namespace Survival {
    // Презентер, который обновляет панель не каждый кадр. На паузе тоже
    public abstract class TimedPresenter : IUpdatable {
        private readonly IUpdateService _updateService;
        private readonly float _interval;
        private float _nextTime;

        // Подписки, которые живут, пока жива сцена
        protected readonly CompositeDisposable Subscriptions = new();

        protected TimedPresenter(IUpdateService updateService, float interval) {
            _updateService = updateService;
            _interval = interval;
            _updateService.Register(this);
        }

        public void Update() {
            if (Time.unscaledTime >= _nextTime) {
                RefreshNow();
            }
        }

        protected void RefreshNow() {
            _nextTime = Time.unscaledTime + _interval;
            Refresh();
        }

        protected abstract void Refresh();

        public virtual void Dispose() {
            Subscriptions.Dispose();
            _updateService.Unregister(this);
        }
    }
}
