using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Какой дом обыскать следующим: ближние раньше, сначала низ, потом подвал. Верхние этажи не требуем,
    // а по своему дому водит обучающая цель
    public class HouseSearch {
        // Чужую ванную искать необязательно
        private const float Enough = 0.7f;

        private readonly ColonyState _colony;
        private readonly IRoomService _rooms;
        private readonly IFogOfWarService _fog;
        private List<Part> _parts;

        public PlacedHouse HomeHouse { get; }
        public Vector2 Home => HomeHouse.Area.center;

        public HouseSearch(ColonyState colony, IRoomService rooms, IFogOfWarService fog, PlacedHouse home) {
            _colony = colony;
            _rooms = rooms;
            _fog = fog;
            HomeHouse = home;
        }

        public float GetDistance(PlacedHouse house) => (house.Area.center - Home).sqrMagnitude;

        public static Vector2 GetEntrance(PlacedHouse house) {
            PassagePlan entrance = house.Plan.Passages.FirstOrDefault(p => p.IsEntrance);
            return entrance == null ? house.Area.center : house.Position + entrance.Area.center - Vector2.one / 2f;
        }

        // null, если всё обыскано
        public Target FindNext(PlacedHouse forbidden) {
            _parts ??= _rooms.Rooms.Where(r => r.Storey == Storeys.Basement || r.Storey == 0 && r.House != HomeHouse).GroupBy(r => (r.House, r.Storey)).OrderBy(g => GetDistance(g.Key.House)).ThenByDescending(g => g.Key.Storey)
                .Select(g => new Part { House = g.Key.House, IsBasement = g.Key.Storey == Storeys.Basement, Cells = g.Select(_colony.GetMiddle).ToList() }).ToList();
            foreach (Part part in _parts) {
                if (part.IsDone || part.House == forbidden) {
                    continue;
                }

                int explored = part.Cells.Count(c => _fog.IsExplored(Race.Plants, c) || _fog.IsExplored(Race.Robots, c)), total = Mathf.CeilToInt(part.Cells.Count * Enough);
                if (explored < total) {
                    return new Target { House = part.House, IsBasement = part.IsBasement, Explored = explored, Total = total };
                }

                part.IsDone = true;
            }

            return null;
        }

        public class Target {
            public PlacedHouse House;
            public bool IsBasement;
            public int Explored, Total;
        }

        private class Part {
            public PlacedHouse House;
            public bool IsBasement, IsDone;
            public List<Vector2Int> Cells;
        }
    }
}
