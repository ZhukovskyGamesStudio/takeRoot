using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Газ в одной кухне: от стояка или ввода через счётчик к плите или котлу
    public static class GasBranch {
        public static void Lay(HouseNetworkBuilder network, int storey, RoomPlan room, Vector2Int source, Vector2Int device, System.Func<Vector2Int, int> getCost) {
            StoreyMap map = network.Storeys[storey];
            PipeRouter router = new(map, source, getCost);
            router.Lay(device);
            network.AddLines(storey, router.Lines);
            List<Vector2Int> path = GetPath(router.Lines, source, device);
            WallSpace space = new(map.Plan);
            HashSet<Vector2Int> seen = space.GetVisibleWalls(room).ToHashSet();
            // Труба поднимается к счётчику, а из него спускается в соседней клетке. Там, где счётчика не было бы видно, он прямо на трубе в стене
            int place = Enumerable.Range(1, Mathf.Max(0, path.Count - 2)).Where(i => path[i].y == path[i + 1].y && seen.Contains(path[i]) && seen.Contains(path[i + 1]) && space.IsFree(room, WallItemType.GasMeter, path[i], 0, 0.05f))
                .DefaultIfEmpty(-1).Last();
            if (place > 0) {
                WallItemPlan item = new() { Type = WallItemType.GasMeter, Position = path[place] };
                map.Plan.WallItems.Add(item);
                network.AddItem(storey, HouseNodeType.GasMeter, item, room.Flat).Exit = path[place + 1];
                return;
            }

            List<Vector2Int> middle = path.Skip(1).SkipLast(1).Where(map.IsWall).ToList();
            network.AddNode(storey, HouseNodeType.GasMeter, middle.Count > 0 ? middle[middle.Count / 2] : source, room.Flat);
        }

        private static List<Vector2Int> GetPath(Dictionary<Vector2Int, WireSides> lines, Vector2Int from, Vector2Int to) {
            List<Vector2Int> path = new() { from };
            while (path[^1] != to) {
                Vector2Int cell = path[^1];
                path.Add(StoreyMap.Steps.Where(s => (lines[cell] & WireSidesExtensions.GetSide(s)) != 0).Select(s => cell + s).First(c => path.Count < 2 || c != path[^2]));
            }

            return path;
        }
    }
}
