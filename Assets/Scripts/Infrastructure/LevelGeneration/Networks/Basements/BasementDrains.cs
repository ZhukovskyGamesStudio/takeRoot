using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Канализация подвала: у каждого выпуска свой лежак у пола вдоль стены прохода. Стояки приходят к нему под потолком и опускаются по стене,
    // у выпуска он уходит под пол, а дальний его конец закрыт прочисткой
    public class BasementDrains {
        // Нижняя точка лежака, глубина выпуска под полом и хвост с прочисткой за последней веткой
        private const float Lowest = 0.375f, Depth = 0.5f, Tail = 0.75f;

        // От стены прохода, в точках: у дома торцом лежак по другую сторону от висящих труб
        private const int ToWall = 16, ToWallAside = 118;

        private readonly HousePlan _house;
        private readonly BasementAxes _axes;
        private readonly BasementRouter _router;
        private readonly float _low, _high;

        public BasementDrains(HousePlan house, BasementAxes axes, BasementRouter router) {
            _house = house;
            _axes = axes;
            _router = router;
            RectInt mains = house.Basement.Mains;
            (_low, _high) = (axes.GetAlong(mains.min), axes.GetAlong(mains.max - Vector2Int.one));
        }

        public void LayAll() {
            if (_house.Networks.Find(n => n.Kind == NetworkKind.Sewer) is not { } network) {
                return;
            }

            // Кто в какой выпуск сливает, уже решила разводка под полом
            List<Vector2Int> risers = network.Nodes.Where(n => n.Type == HouseNodeType.Riser).Select(n => n.Position).ToList();
            foreach (Vector2Int outlet in network.Nodes.Where(n => n.Type == HouseNodeType.Inlet).Select(n => n.Position).ToList()) {
                HashSet<Vector2Int> under = GetConnected(network.Under, outlet);
                Lay(outlet, risers.Where(under.Contains).ToList());
            }
        }

        private void Lay(Vector2Int outlet, List<Vector2Int> risers) {
            Vector3 wall = _axes.ToAxes(outlet, -Depth);
            float along = Mathf.Clamp(wall.x, _low, _high), from = risers.Append(outlet).Min(_axes.GetAlong), to = risers.Append(outlet).Max(_axes.GetAlong);
            BasementMain main = new(NetworkKind.Sewer, false, PipeThickness.Big, _axes.GetAcross(_axes.IsUpright ? ToWallAside : ToWall), Lowest, outlet: along);
            _router.Reserve(main, Mathf.Clamp(from, _low, _high), Mathf.Clamp(to, _low, _high));
            foreach (Vector2Int riser in risers.OrderByDescending(r => Mathf.Abs(_axes.ToAxes(r, 0f).y - main.Across)).ThenBy(_axes.GetAlong)) {
                _router.AddBranch(main, new PipeStart(_axes.ToAxes(riser, BasementNetworksPlanner.Ceiling), PipeEnd.Ceiling), PipeThickness.Middle);
            }

            Vector3 bottom = main.GetPoint(along), floor = new(bottom.x, bottom.y, 0f), under = new(bottom.x, bottom.y, -Depth);
            main.AddTap(along);
            // За последней веткой с длинной стороны
            main.AddTap(along - main.Min > main.Max - along ? Mathf.Max(main.Min - Tail, _low - 0.25f) : Mathf.Min(main.Max + Tail, _high + 0.25f));
            _router.Finish(main);
            _router.Add(new BasementPipe { Kind = NetworkKind.Sewer, Thickness = PipeThickness.Big, Way = new[] { bottom, floor }, Start = PipeEnd.Joint, End = PipeEnd.Floor });
            Vector3[] way = BasementRouter.Clean(new[] { floor, under, new Vector3(wall.x, under.y, under.z), wall });
            _router.Add(new BasementPipe { Kind = NetworkKind.Sewer, Thickness = PipeThickness.Big, Way = way, Start = PipeEnd.Floor, End = PipeEnd.Wall, IsBuried = true });
        }

        private static HashSet<Vector2Int> GetConnected(Dictionary<Vector2Int, WireSides> lines, Vector2Int start) {
            HashSet<Vector2Int> cells = new() { start };
            Queue<Vector2Int> queue = new(cells);
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int step in StoreyMap.Steps.Where(s => (lines.GetValueOrDefault(cell) & WireSidesExtensions.GetSide(s)) != 0 && cells.Add(cell + s))) {
                    queue.Enqueue(cell + step);
                }
            }

            return cells;
        }
    }
}
