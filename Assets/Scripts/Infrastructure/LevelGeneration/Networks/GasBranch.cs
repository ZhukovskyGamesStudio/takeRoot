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
            List<Vector2Int> path = router.Lines.Keys.OrderBy(c => (c - device).sqrMagnitude).ThenBy(c => c.x).ThenBy(c => c.y).ToList();
            WallSpace space = new(map.Plan);
            // Счётчик висит прямо на трубе, а если там занято, то рядом
            Vector2Int? seen = space.GetVisibleWalls(room).Where(w => w != device && w != source && space.IsFree(room, WallItemType.GasMeter, w, 0, 0.05f))
                .OrderBy(w => path.Min(c => (c - w).sqrMagnitude)).ThenBy(w => (w - device).sqrMagnitude).ThenBy(w => w.x).Cast<Vector2Int?>().FirstOrDefault();
            if (seen is { } position) {
                WallItemPlan item = new() { Type = WallItemType.GasMeter, Position = position };
                map.Plan.WallItems.Add(item);
                network.AddItem(storey, HouseNodeType.GasMeter, item, room.Flat);
                router.Lay(position);
            } else {
                WallItemShape shape = WallItemShapes.Get(WallItemType.GasMeter);
                Vector2Int middle = path.Where(c => c != device && c != source && map.IsWall(c)).DefaultIfEmpty(source).First();
                network.AddNode(storey, HouseNodeType.GasMeter, middle, room.Flat, shape.Bottom + shape.Height / 2f);
            }

            network.AddLines(storey, router.Lines);
        }
    }
}
