using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Дойдёт ли до предмета хоть кто-нибудь из поселенцев расы и если нет, что мешает
    public class OrderReach {
        private readonly IPathfindService _paths;
        private readonly ISettlersService _settlers;
        private readonly Dictionary<Race, HashSet<int>> _regions = new();

        public OrderReach(IPathfindService paths, ISettlersService settlers) {
            _paths = paths;
            _settlers = settlers;
        }

        // Запомнить, в каких частях карты сейчас стоят поселенцы
        public void Refresh() {
            _regions.Clear();
            foreach (AI.Settler settler in _settlers.AllSettlers()) {
                if (!_regions.TryGetValue(settler.Race, out HashSet<int> regions)) {
                    _regions[settler.Race] = regions = new HashSet<int>();
                }

                int region = _paths.GetRegion(settler.transform.position);
                if (region >= 0) {
                    regions.Add(region);
                }
            }
        }

        public bool CanReach(CommandTarget target, Race race) {
            return _regions.TryGetValue(race, out HashSet<int> regions) &&
                   (regions.Contains(_paths.GetRegion(target.transform.position)) || target.InteractPositions.Any(p => regions.Contains(_paths.GetRegion(p))));
        }

        // Ключ перевода
        public string GetObstacle(CommandTarget target) {
            HashSet<int> around = target.InteractPositions.Select(p => _paths.GetRegion(p)).Where(r => r >= 0).ToHashSet();
            bool isBehindDoor = ActiveObjects<BreakableDoor>.All.Any(d => d.Cells.Any(c => around.Contains(_paths.GetRegion(c + Vector2.up)) || around.Contains(_paths.GetRegion(c + Vector2.down))));
            return isBehindDoor ? "мешает закрытая дверь, её надо выломать" : "всё заставлено, разберите то, что мешает";
        }
    }
}
