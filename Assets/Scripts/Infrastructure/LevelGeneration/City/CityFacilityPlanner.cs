using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Где на окраине стоят ТЭЦ, подстанция, водозабор, очистные и газораспределительная станция
    public class CityFacilityPlanner {
        private const GroundFlags Blockers = GroundFlags.Water | GroundFlags.Shore | GroundFlags.Track | GroundFlags.Street | GroundFlags.Reserved | GroundFlags.Building;

        // Станции не жмутся друг к другу и к забору участка соседей
        private const float BetweenFacilities = 400f;
        private const int Gap = 6, CellMargin = 6;

        private readonly CityPlan _plan;
        private readonly HashSet<Vector2Int> _openCells;
        private readonly Vector2[] _homes, _factories, _roads;
        private readonly List<Vector2> _river, _railway;
        private readonly float _townStart, _townEnd;
        private readonly bool _centerSide;

        public CityFacilityPlanner(CityPlan plan, HashSet<Vector2Int> openCells) {
            _plan = plan;
            _openCells = openCells;
            _homes = GetPlaces(b => b.Residents > 0 || CityCells.IsPublic(b) || b.Kind == BuildingKind.Hospital);
            _factories = GetPlaces(b => b.Kind == BuildingKind.Workshop);
            _roads = Thin(plan.Streets.SelectMany(s => s.Points), 60);
            _railway = plan.Tracks[0].Points;
            // Вода течёт по порядку точек русла
            _river = plan.Water[0].Points;
            List<float> alongs = _homes.Select(h => CityCurve.GetNearest(_river, h).along).OrderBy(a => a).ToList();
            _townStart = alongs[0];
            _townEnd = alongs[^1];
            _centerSide = GetSide(plan.Center, CityCurve.GetNearest(_river, plan.Center).along);
        }

        public void Plan() {
            // Дымит рядом с заводами, уголь и мазут приходят по железной дороге
            Vector2 plant = Add(FacilityKind.HeatPlant, "ТЭЦ", new Vector2Int(130, 110), 300f, p => GetNearest(_factories, p) * 1.5f + CityCurve.GetNearest(_railway, p).distance + GetNearest(_roads, p) + ToCenter(p) * 0.2f);
            // С другой стороны города, чем ТЭЦ: ток приходит с двух сторон
            Add(FacilityKind.Substation, "Подстанция", new Vector2Int(70, 60), 120f, p => GetNearest(_homes, p) + GetNearest(_roads, p) * 2f + ToCenter(p) * 0.3f - Vector2.Distance(p, plant) * 0.4f);
            Add(FacilityKind.WaterIntake, "Водозабор", new Vector2Int(90, 70), 200f, p => GetRiverScore(p, along => along - _townStart));
            Add(FacilityKind.SewageWorks, "Очистные", new Vector2Int(130, 110), 350f, p => GetRiverScore(p, along => _townEnd - along));
            Add(FacilityKind.GasGate, "ГРС", new Vector2Int(36, 30), 300f, p => GetNearest(_homes, p) + GetNearest(_roads, p) * 2f + ToCenter(p) * 0.2f);
        }

        // У реки, но не в пойме. past — сколько метров не дошло до края города вдоль течения
        private float GetRiverScore(Vector2 point, Func<float, float> getPast) {
            const float bank = 150f;
            (float distance, float along) = CityCurve.GetNearest(_river, point);
            return Mathf.Max(0f, getPast(along) + 100f) * 4f + Mathf.Max(0f, distance - bank) * 1.5f + GetNearest(_roads, point) + ToCenter(point) * 0.4f + (GetSide(point, along) != _centerSide ? 600f : 0f);
        }

        // С какого берега реки точка, ближе всего к которой река на расстоянии along от истока
        private bool GetSide(Vector2 point, float along) {
            (Vector2 bank, Vector2 direction) = CityCurve.GetPoint(_river, along);
            return Vector2.Dot(point - bank, Vector2.Perpendicular(direction)) > 0f;
        }

        private Vector2 Add(FacilityKind kind, string name, Vector2Int size, float toHomes, Func<Vector2, float> getScore) {
            RectInt map = new(Vector2Int.zero, _plan.Area.size / UtilityGrid.Size);
            IEnumerable<Vector2Int> cells = map.GetCells().Where(c => !_openCells.Contains(c) && !_plan.Utilities.Facilities.Any(f => IsNear(f, c)))
                .Select(c => (cell: c, center: (Vector2)UtilityGrid.GetArea(c).center)).Where(c => GetNearest(_homes, c.center) > toHomes)
                .OrderBy(c => getScore(c.center)).Select(c => c.cell);
            foreach (Vector2Int cell in cells) {
                if (FindPlace(UtilityGrid.GetArea(cell), size) is not { } area) {
                    continue;
                }

                _plan.Utilities.Facilities.Add(new CityFacility { Kind = kind, Area = area, Name = name });
                return area.center;
            }

            return _plan.Center;
        }

        private static bool IsNear(CityFacility facility, Vector2Int cell) => Vector2.Distance(facility.Area.center, UtilityGrid.GetArea(cell).center) < BetweenFacilities;

        // Из подходящих мест внутри клетки — ближайшее к дороге
        private RectInt? FindPlace(RectInt cell, Vector2Int size) {
            const int step = 8;
            RectInt? best = null;
            float bestDistance = float.MaxValue;
            for (int x = cell.xMin + CellMargin; x + size.x <= cell.xMax - CellMargin; x += step) {
                for (int y = cell.yMin + CellMargin; y + size.y <= cell.yMax - CellMargin; y += step) {
                    RectInt area = new(x, y, size.x, size.y);
                    if (_plan.Ground.IsFree(new RectInt(x - Gap, y - Gap, size.x + 2 * Gap, size.y + 2 * Gap), Blockers) && GetNearest(_roads, area.center) is var distance && distance < bestDistance) {
                        best = area;
                        bestDistance = distance;
                    }
                }
            }

            return best;
        }

        private float ToCenter(Vector2 point) => Vector2.Distance(point, _plan.Center);

        private Vector2[] GetPlaces(Func<CityBuilding, bool> isSuitable) => Thin(_plan.Buildings.Where(isSuitable).Select(b => b.Area.center), 40);

        // Одной точки на такой квадрат хватает: расстояния здесь в сотни метров
        private static Vector2[] Thin(IEnumerable<Vector2> points, int size) => points.GroupBy(p => Vector2Int.FloorToInt(p / size)).Select(g => g.First()).ToArray();

        private static float GetNearest(Vector2[] points, Vector2 to) {
            // Зовётся миллионы раз, поэтому без обёрток Vector2 и Mathf
            float best = float.MaxValue, toX = to.x, toY = to.y;
            foreach (Vector2 point in points) {
                float x = point.x - toX, y = point.y - toY, distance = x * x + y * y;
                if (distance < best) {
                    best = distance;
                }
            }

            return Mathf.Sqrt(best);
        }
    }
}
