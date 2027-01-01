using System.Collections.Generic;
using UniRx;
using UnityEngine;

namespace Survival {
    public class ShelterService : IShelterService, IUpdatable {
        // За поиск осматриваем столько клеток: дальше бежать всё равно не успеть
        private const int MaxCells = 2600;
        private const float OtherStoreyBonus = 40f, ClosedRoomBonus = 32f, RoomBonus = 18f, StepCost = 0.9f, CalmStepCost = 0.35f, DistanceBonus = 1.4f, FarEnough = 22f;
        private const int TooCloseToThreat = 4, CrowdedPenalty = 6;
        private const KeyCode AlarmKey = KeyCode.X;
        private const string Alarm = "alarm";

        // Один бит, и тот меняется редко, а кнопку нажали и ждут
        private const float AlarmInterval = 0.1f;

        private readonly IRoomService _rooms;
        private readonly IThreatService _threats;
        private readonly IInputService _input;
        private readonly IUpdateService _update;
        private readonly GiantMap _map;
        private readonly ISharingService _sharing;
        private readonly StickyNotification _hiding;
        private readonly ReactiveProperty<bool> _isAlarm = new();
        private readonly AlarmLights _lights;
        private MapFromSceneObjects _scene;

        private readonly Queue<(SimpleNode node, int steps)> _queue = new();
        private readonly HashSet<SimpleNode> _seen = new();
        private readonly HashSet<Vector2Int> _taken = new();

        public IReadOnlyReactiveProperty<bool> IsAlarm => _isAlarm;

        public ShelterService(IRoomService rooms, IThreatService threats, IInputService input, IUpdateService update, GiantMap map, DangerNews news, ISharingService sharing) {
            _sharing = sharing;
            _rooms = rooms;
            _threats = threats;
            _input = input;
            _update = update;
            _map = map;
            _hiding = news.CreateSticky(NotificationType.Info);
            _lights = new AlarmLights(rooms);
            _sharing.Answer(Alarm, (_, reader) => Switch(reader.ReadBoolean()));
            _sharing.Share(Alarm, w => w.Write(_isAlarm.Value), r => Switch(r.ReadBoolean()), AlarmInterval);
            _update.Register(this);
        }

        // Объявить и снять тревогу может любой из игроков
        public void SetAlarm(bool isOn) {
            if (_isAlarm.Value != isOn) {
                _sharing.Ask(Alarm, w => w.Write(isOn));
            }
        }

        private void Switch(bool isOn) {
            if (_isAlarm.Value == isOn) {
                return;
            }

            _isAlarm.Value = isOn;
            // Строка висит, пока все прячутся, и сама уходит с отбоем
            _hiding.Show(isOn ? Localization.Get("Все прячутся: ни света, ни шума. Отбой той же кнопкой") : null, "Работа стоит, пока все сидят тихо");
        }

        public void Update() {
            if (_input.GetKeyDown(AlarmKey)) {
                SetAlarm(!_isAlarm.Value);
            }

            _lights.Update(_isAlarm.Value);
        }

        public bool IsSheltered(AI.Settler settler) {
            Vector2Int cell = settler.PosOnGrid;
            return Storeys.GetStorey(cell.y) != 0 || !_rooms.Get(cell).IsOutdoors && !_map.IsReachable(cell);
        }

        public Vector2Int? FindRefuge(AI.Settler settler) {
            SimpleGraph graph = (_scene ??= Object.FindAnyObjectByType<MapFromSceneObjects>()).Graph;
            Vector2Int start = settler.PosOnGrid;
            if (!graph.TryGetNode(new int3(start.x, start.y, 0), out SimpleNode first)) {
                return null;
            }

            IThreat threat = _threats.GetThreat(settler);
            _queue.Clear();
            _seen.Clear();
            _taken.Clear();
            foreach (AI.Settler other in ActiveObjects<AI.Settler>.All) {
                if (other != settler) {
                    _taken.Add(other.Data.HasMovePos ? Vector2Int.RoundToInt(other.Data.curMovePos) : other.PosOnGrid);
                }
            }

            _queue.Enqueue((first, 0));
            _seen.Add(first);
            Vector2Int best = start;
            float bestScore = float.MinValue;
            while (_queue.Count > 0 && _seen.Count < MaxCells) {
                (SimpleNode node, int steps) = _queue.Dequeue();
                Vector2Int cell = new(node.pos.x, node.pos.y);
                float score = PathHazards.IsHazard(cell) ? float.MinValue : GetScore(cell, steps, threat);
                if (score > bestScore) {
                    bestScore = score;
                    best = cell;
                }

                foreach (SimpleEdge edge in node.outgoingEdges) {
                    Vector2Int next = new(edge.destinationNode.pos.x, edge.destinationNode.pos.y);
                    if (_seen.Contains(edge.destinationNode) || IsNextToThreat(cell, next, threat) || PathHazards.IsHazard(next) && !PathHazards.IsHazard(cell)) {
                        continue;
                    }

                    _seen.Add(edge.destinationNode);
                    _queue.Enqueue((edge.destinationNode, steps + 1));
                }
            }

            return best == start ? null : best;
        }

        // Мимо зверя не бегают, но от него самого — можно
        private static bool IsNextToThreat(Vector2Int from, Vector2Int to, IThreat threat) {
            return threat != null && Vector2Int.Distance(to, threat.Cell) < TooCloseToThreat && Vector2Int.Distance(to, threat.Cell) < Vector2Int.Distance(from, threat.Cell);
        }

        private float GetScore(Vector2Int cell, int steps, IThreat threat) {
            // Без погони есть время дойти до места получше
            float score = -steps * (threat == null ? CalmStepCost : StepCost);
            if (Storeys.GetStorey(cell.y) != 0) {
                score += OtherStoreyBonus;
            } else if (!_rooms.Get(cell).IsOutdoors) {
                score += _map.IsReachable(cell) ? RoomBonus : ClosedRoomBonus;
            }

            if (threat != null) {
                score += Mathf.Min(Vector2Int.Distance(cell, threat.Cell), FarEnough) * DistanceBonus;
            }

            // Разбираются по разным углам, а не встают в одну клетку
            return _taken.Contains(cell) ? score - CrowdedPenalty : score;
        }

        public void Dispose() {
            _update.Unregister(this);
        }
    }
}
