using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Survival;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AI.Node.Jobs {
    // Все дела поселенца в порядке его приоритетов. Начатое дело доводит до конца и только потом ищет следующее
    public class WorkSelector : BTNode {
        // Дел может не быть часами, а каждый поиск перебирает станции и предметы
        private const float MinPause = 0.25f, MaxPause = 0.5f;
        private const float OrderCheckPause = 2f;

        private readonly Settler _settler;
        private readonly IWorkPriorityService _priorities;
        private readonly Func<bool> _hasOrders;
        private readonly Action _drop;
        private readonly List<Work> _works = new();
        private List<Work> _sorted = new();
        private Work _current;

        // Начатое из-за беды доводят до конца: иначе динамо бросали, едва лампочка загоралась
        private bool _isUrgent;
        private int _version = -1;
        private float _nextSearchTime, _nextOrderCheckTime;

        public bool IsBusy => _current != null;
        public WorkType? Current => _current?.Type;

        // hasOrders — ждёт ли этого поселенца приказ игрока, drop — бросить дело и освободить занятое
        public WorkSelector(Settler settler, Func<bool> hasOrders, Action drop) {
            _settler = settler;
            _hasOrders = hasOrders;
            _drop = drop;
            _priorities = ServiceLocator.Container.Single<IWorkPriorityService>();
        }

        // endless — дело само не кончается: ради приказа игрока его прерывают
        // isUrgent — беда уже случилась: дело идёт впереди любых приказов, но только у тех, кому оно не запрещено
        public WorkSelector Add(WorkType type, BTNode node, bool isEndless = false, Func<bool> isUrgent = null) {
            _works.Add(new Work { Type = type, Node = node, IsEndless = isEndless, IsUrgent = isUrgent, Order = _works.Count });
            _version = -1;
            return this;
        }

        public override BTNodeState Evaluate() {
            Sort();
            if (_current != null && ShouldDrop()) {
                _drop();
            }

            if (_current != null) {
                BTNodeState state = _current.Node.EvaluateWithDebug();
                if (state == BTNodeState.Running) {
                    return _state = BTNodeState.Running;
                }

                _current = null;
            }

            return _state = Search();
        }

        private BTNodeState Search() {
            if (Time.time < _nextSearchTime) {
                return BTNodeState.Failure;
            }

            foreach (Work work in _sorted) {
                if (work.IsUrgent != null && work.IsUrgent() && TryStart(work)) {
                    _isUrgent = true;
                    return BTNodeState.Running;
                }
            }

            _isUrgent = false;
            foreach (Work work in _sorted) {
                if (TryStart(work)) {
                    return BTNodeState.Running;
                }
            }

            _nextSearchTime = Time.time + Random.Range(MinPause, MaxPause);
            return BTNodeState.Failure;
        }

        private bool TryStart(Work work) {
            BTNodeState state = work.Node.EvaluateWithDebug();
            if (state != BTNodeState.Failure) {
                _current = state == BTNodeState.Running ? work : null;
            }

            return state != BTNodeState.Failure;
        }

        private bool ShouldDrop() {
            int priority = _priorities.Get(_settler, _current.Type);
            if (priority == 0) {
                return true;
            }

            if (!_current.IsEndless || _isUrgent || Time.time < _nextOrderCheckTime) {
                return false;
            }

            _nextOrderCheckTime = Time.time + OrderCheckPause * Random.Range(0.7f, 1.3f);
            return _priorities.Get(_settler, WorkType.Orders) >= priority && _hasOrders();
        }

        private void Sort() {
            if (_version == _priorities.Version) {
                return;
            }

            _version = _priorities.Version;
            _sorted = _works.Where(w => _priorities.Get(_settler, w.Type) > 0).OrderByDescending(w => _priorities.Get(_settler, w.Type)).ThenBy(w => w.Order).ToList();
        }

        public override void Reset() {
            _current = null;
            _nextSearchTime = 0f;
            foreach (Work work in _works) {
                work.Node.Reset();
            }
        }

        private class Work {
            public WorkType Type;
            public BTNode Node;
            public bool IsEndless;
            public Func<bool> IsUrgent;
            public int Order;
        }
    }
}
