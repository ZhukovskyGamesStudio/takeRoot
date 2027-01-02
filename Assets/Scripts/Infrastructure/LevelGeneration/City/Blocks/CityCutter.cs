using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Режет готовый город на клетки для вылазок. Сам город от способа не зависит, поэтому способы можно сравнивать на одном и том же
    public class CityCutter {
        private const int Size = CityGround.CellSize;
        private const int StreetReach = 14;
        private const float SeedDistance = 165f;

        private readonly CityPlan _plan;
        private readonly CityBlockMap _map;

        public CityCutter(CityPlan plan, CityBlockMap map) {
            _plan = plan;
            _map = map;
        }

        public CityCut Cut(CityCutKind kind) {
            int[] cells = kind switch {
                CityCutKind.Square => CutSquares(),
                CityCutKind.MiddleOfStreet => SpreadOverStreets(_map.Ids.Select(i => (int)i).ToArray()),
                CityCutKind.WholeStreet => GiveStreets(),
                _ => CutQuiet()
            };
            return new CityCut(_plan, kind, cells);
        }

        private int[] CutSquares() {
            int width = _map.Width, perRow = _plan.Area.width / CityCells.Size + 1;
            return Enumerable.Range(0, _map.Ids.Length).Select(i => CityCells.GetCell(CityBlockMap.GetCenter(i, width)) is var cell ? cell.y * perRow + cell.x + 1 : 0).ToArray();
        }

        // Каждое место улицы достаётся ближайшему кварталу, так что граница сама проходит по оси
        private int[] SpreadOverStreets(int[] cells) {
            int width = _map.Width;
            List<int> front = Enumerable.Range(0, cells.Length).Where(c => cells[c] > 0).ToList();
            for (int step = 0; step < StreetReach; step++) {
                List<int> next = new();
                foreach (int cell in front) {
                    foreach (int beside in new[] { cell - 1, cell + 1, cell - width, cell + width }) {
                        if (beside >= 0 && beside < cells.Length && cells[beside] == 0 && _plan.Ground.Has(CityBlockMap.GetCenter(beside, width), GroundFlags.Street)) {
                            cells[beside] = cells[cell];
                            next.Add(beside);
                        }
                    }
                }

                front = next;
            }

            return cells;
        }

        // Улица от перекрёстка до перекрёстка целиком у того соседа, который пока меньше
        private int[] GiveStreets() {
            const float aside = 5f, step = 4f;
            int[] cells = _map.Ids.Select(i => (int)i).ToArray();
            Dictionary<int, float> areas = _plan.Blocks.ToDictionary(b => b.Id, b => b.Hectares);
            foreach (CityGraphEdge edge in new CityStreetGraph(_plan).Edges.Where(e => e.Street != null).OrderByDescending(e => e.Length)) {
                CityWalk walk = new(edge.Points);
                Dictionary<int, int> beside = new();
                for (float along = 0f; along < walk.Length; along += step) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    foreach (int sign in new[] { -1, 1 }) {
                        int id = _map.Get(point + Vector2.Perpendicular(direction) * (sign * (edge.Street.Width / 2f + aside)));
                        beside[id] = beside.GetValueOrDefault(id) + 1;
                    }
                }

                List<int> neighbours = beside.Where(b => b.Key > 0 && b.Value * step > walk.Length / 3f).Select(b => b.Key).ToList();
                if (neighbours.Count == 0) {
                    continue;
                }

                int owner = neighbours.OrderBy(n => areas[n]).First();
                areas[owner] += edge.Length * edge.Street.Width / 10000f;
                for (float along = 0f; along <= walk.Length; along++) {
                    (Vector2 point, Vector2 direction) = walk.GetPoint(along);
                    for (float side = -edge.Street.Width / 2f; side <= edge.Street.Width / 2f; side++) {
                        Vector2 place = point + Vector2.Perpendicular(direction) * side;
                        if (_plan.Ground.Contains(place) && cells[_plan.Ground.GetIndex(place)] == 0) {
                            cells[_plan.Ground.GetIndex(place)] = owner;
                        }
                    }
                }
            }

            return SpreadOverStreets(cells);
        }

        // Клетка растёт от куска улицы в обе стороны. По улице и двору быстро, по огородам и пустырям медленно: там соседи и встречаются
        private int[] CutQuiet() {
            const int street = 2, yard = 1, ground = 3, quiet = 6;
            int width = _map.Width;
            int[] cells = new int[_map.Ids.Length], costs = new int[cells.Length];
            bool[] isYard = new bool[cells.Length];
            foreach (CityBlock block in _plan.Blocks.Where(b => b.Core != null)) {
                (Vector2 min, Vector2 max) = CityCurve.GetBounds(block.Core);
                for (float y = min.y; y < max.y; y += Size) {
                    for (float x = min.x; x < max.x; x += Size) {
                        isYard[_plan.Ground.GetIndex(new Vector2(x, y))] |= CityCurve.IsInside(block.Core, new Vector2(x, y));
                    }
                }
            }

            for (int i = 0; i < cells.Length; i++) {
                Vector2 center = CityBlockMap.GetCenter(i, width);
                int id = _map.Ids[i];
                bool isStreet = _plan.Ground.Has(center, GroundFlags.Street);
                costs[i] = _plan.Ground.Has(center, GroundFlags.Water | GroundFlags.Track) || id == 0 && !isStreet ? 0 : isStreet ? street : isYard[i] ? yard : _plan.Blocks[id - 1].IsApartments ? ground : quiet;
            }

            List<List<int>> waves = new();
            List<Vector2> seeds = new();
            foreach (CityStreet road in _plan.Streets.Where(s => s.Kind != StreetKind.Driveway).OrderBy(s => s.Kind)) {
                float length = CityCurve.GetLength(road.Points);
                for (float along = SeedDistance / 2f; along < length; along += SeedDistance / 4f) {
                    Vector2 point = CityCurve.GetPoint(road.Points, along).point;
                    if (_plan.Ground.Contains(point) && seeds.All(s => (s - point).sqrMagnitude > SeedDistance * SeedDistance)) {
                        seeds.Add(point);
                        Push(0, _plan.Ground.GetIndex(point), seeds.Count);
                    }
                }
            }

            for (int wave = 0; wave < waves.Count; wave++) {
                for (int i = 0; i < waves[wave].Count; i++) {
                    int cell = waves[wave][i];
                    foreach (int beside in new[] { cell - 1, cell + 1, cell - width, cell + width }) {
                        if (beside >= 0 && beside < cells.Length && cells[beside] == 0 && costs[beside] > 0) {
                            Push(wave + costs[beside], beside, cells[cell]);
                        }
                    }
                }
            }

            return cells;

            void Push(int wave, int cell, int id) {
                while (waves.Count <= wave) {
                    waves.Add(new List<int>());
                }

                cells[cell] = id;
                waves[wave].Add(cell);
            }
        }
    }

    public enum CityCutKind {
        Square,
        MiddleOfStreet,
        WholeStreet,
        Quiet
    }
}
