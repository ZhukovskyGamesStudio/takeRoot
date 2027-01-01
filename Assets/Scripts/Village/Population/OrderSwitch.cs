using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Приказ из окна предмета: ближайший поселенец подходит к нему и делает action. Идёт той же дорогой, что автоматы и краны
    public class OrderSwitch : IHouseSwitch, IResourceSwitch {
        private readonly Func<string> _getState;
        private readonly Func<bool> _canOrder, _isOn, _isLive;
        private readonly Func<RectInt> _getArea;
        private readonly Func<IReadOnlyList<ResourceData>> _getCost;
        private readonly Action _action;

        public string NameKey { get; }
        public IReadOnlyList<ResourceData> Resources => _getCost?.Invoke() ?? Array.Empty<ResourceData>();
        public string StateKey => _getState();
        public int Number => 0;
        public bool IsOn => _isOn();
        public bool IsLive => _isLive();
        public Vector2Int Place => _getArea().position;

        // Пусто — и приказ сразу отклонён
        public IReadOnlyList<Vector2Int> StandingCells {
            get {
                if (!_canOrder()) {
                    return Array.Empty<Vector2Int>();
                }

                RectInt area = _getArea(), around = new(area.position - Vector2Int.one, area.size + Vector2Int.one * 2);
                Vector2 front = new(area.center.x - 0.5f, area.yMin - 1);
                return around.GetCells().Where(c => !area.Contains(c)).OrderBy(c => (c - front).sqrMagnitude).ToList();
            }
        }

        public OrderSwitch(string nameKey, Func<RectInt> getArea, Func<string> getState, Func<bool> canOrder, Action action, Func<bool> isOn = null, Func<bool> isLive = null, Func<IReadOnlyList<ResourceData>> getCost = null) {
            NameKey = nameKey;
            _getArea = getArea;
            _getState = getState;
            _canOrder = canOrder;
            _getCost = getCost;
            _action = action;
            _isOn = isOn ?? (() => false);
            _isLive = isLive ?? canOrder;
        }

        public void Switch() {
            // Пока шли, условия могли поменяться
            if (_canOrder()) {
                _action();
            }
        }
    }
}
