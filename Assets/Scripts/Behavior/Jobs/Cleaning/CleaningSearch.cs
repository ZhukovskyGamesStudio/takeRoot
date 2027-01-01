using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Кому какую грязную клетку убирать: сначала приказанное, а без приказа только у себя дома. Работает на хосте
    public class CleaningSearch {
        private const float Interval = 1f;

        private static readonly Vector2Int[] Sides = { Vector2Int.down, Vector2Int.up, Vector2Int.left, Vector2Int.right };

        private readonly FilthConfig _config;
        private readonly IFilthService _filth;
        private readonly IFogOfWarService _fog;
        private readonly IGridService _grid;
        private readonly HomeRooms _home;
        private readonly Dictionary<AI.Settler, CleaningTask> _tasks = new();
        private readonly HashSet<Vector2Int> _taken = new();

        // Комнаты, где уборка уже начата: их домывают до конца
        private readonly HashSet<Room> _started = new();
        private readonly List<Vector2Int> _dirtyAtHome = new();
        private float _nextTime;

        public CleaningSearch(FilthConfig config, IFilthService filth, IFogOfWarService fog, IGridService grid, IRoomService rooms) {
            _config = config;
            _filth = filth;
            _fog = fog;
            _grid = grid;
            _home = new HomeRooms(rooms);
        }

        public CleaningTask Get(AI.Settler settler) => _tasks.GetValueOrDefault(settler);

        // Клетку могли убрать, а приказ отменить
        public bool IsActual(AI.Settler settler) {
            return _tasks.TryGetValue(settler, out CleaningTask task) && _filth.GetLevel(task.Cell) > 0 && (!task.IsOrdered || _filth.GetOrder(task.Cell) == settler.Race);
        }

        public bool HasOrder(AI.Settler settler) => Find(settler, _filth.Ordered, true) != null;

        public CleaningTask Take(AI.Settler settler, bool isOrdered) {
            Leave(settler);
            CleaningTask task = Find(settler, isOrdered ? _filth.Ordered : FindDirtyAtHome(), isOrdered);
            if (task != null) {
                _tasks[settler] = task;
                _taken.Add(task.Cell);
            }

            return task;
        }

        public void Leave(AI.Settler settler) {
            if (_tasks.Remove(settler, out CleaningTask task)) {
                _taken.Remove(task.Cell);
            }
        }

        private CleaningTask Find(AI.Settler settler, IReadOnlyCollection<Vector2Int> cells, bool isOrdered) {
            CleaningTask best = null;
            float bestDistance = float.MaxValue;
            Vector2Int from = settler.PosOnGrid;
            foreach (Vector2Int cell in cells) {
                float distance = Storeys.GetWalkDistance(from, cell);
                if (distance >= bestDistance || _taken.Contains(cell) || _filth.GetLevel(cell) == 0 || (isOrdered ? _filth.GetOrder(cell) != settler.Race : !_fog.IsExplored(settler.Race, cell)) ||
                    FindPlace(settler, cell) is not { } place) {
                    continue;
                }

                bestDistance = distance;
                best = new CleaningTask { Cell = cell, Place = place, IsOrdered = isOrdered };
            }

            return best;
        }

        private Vector2Int? FindPlace(AI.Settler settler, Vector2Int cell) {
            if (!_grid.IsOccupiedPos((Vector2)cell)) {
                return settler.Mover.HasPath(cell) ? cell : null;
            }

            foreach (Vector2Int side in Sides) {
                if (!_grid.IsOccupiedPos((Vector2)(cell + side)) && settler.Mover.HasPath(cell + side)) {
                    return cell + side;
                }
            }

            return null;
        }

        private List<Vector2Int> FindDirtyAtHome() {
            if (Time.time < _nextTime) {
                return _dirtyAtHome;
            }

            _nextTime = Time.time + Interval;
            _dirtyAtHome.Clear();
            IReadOnlyCollection<Room> home = _home.Get();
            _started.IntersectWith(home);
            foreach (Room room in home) {
                float cleanliness = _filth.GetCleanliness(room);
                if (cleanliness >= 1f) {
                    _started.Remove(room);
                } else if (cleanliness < _config.StartCleaning) {
                    _started.Add(room);
                }
            }

            foreach (Room room in _started) {
                foreach (Vector2Int cell in room.Cells) {
                    if (_filth.GetLevel(cell) > 0) {
                        _dirtyAtHome.Add(cell);
                    }
                }
            }

            return _dirtyAtHome;
        }
    }
}
