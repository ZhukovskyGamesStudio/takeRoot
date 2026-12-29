using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Канализация: сливы приборов, стояки и выпуски
    public static class BuildingDrainPlanner {
        // Чужую трубу лучше обойти, чем слиться с ней в общей стене. Если вместе они замкнутся в кольцо — обойти любой ценой
        private static readonly int[] TakenCosts = { 6, 20, 60 };

        public static void Plan(HousePlan house) {
            HouseNetworkBuilder network = new(house, NetworkKind.Sewer);
            if (house.Scheme == HouseScheme.HeatPoint) {
                if (InletPlacer.Find(house, network.Bounds, Side.South, c => Mathf.Abs(c.x - house.Size.x / 2f)) is { } outlet) {
                    network.AddInlet(outlet, Side.South);
                }

                return;
            }

            List<DrainPoint> points = Enumerable.Range(0, network.Storeys.Count).SelectMany(s => FindPoints(network, s)).ToList();
            if (points.Count == 0) {
                return;
            }

            List<DrainStack> stacks = DrainStack.PlaceAll(network, points);
            foreach (DrainStack stack in stacks) {
                // Верх стояка выходит на крышу, поэтому он есть и там, где сливать нечего
                int top = stack.Top;
                while (top + 1 < network.Storeys.Count && network.Storeys[top + 1].IsWall(stack.Position) && !network.Storeys[top + 1].IsUnderWindow(stack.Position)) {
                    top++;
                }

                network.AddRiser(stack.Position, top);
                for (int storey = 0; storey <= stack.Top; storey++) {
                    Connect(network, stack, storey);
                }
            }

            new DrainOutlets(network).LayAll(stacks.Select(s => s.Position).ToList());
        }

        private static void Connect(HouseNetworkBuilder network, DrainStack stack, int storey) {
            List<DrainPoint> points = stack.GetPoints(storey).OrderBy(p => (p.Position - stack.Position).sqrMagnitude).ThenBy(p => p.Position.x).ThenBy(p => p.Position.y).ToList();
            if (points.Count == 0) {
                return;
            }

            StoreyMap map = network.Storeys[storey];
            Dictionary<Vector2Int, WireSides> taken = network.At(storey).Lines;
            System.Func<Vector2Int, int> getCost = DrainStack.GetCost(map, points[0].Room.Flat);
            PipeRouter router = null;
            foreach (int takenCost in TakenCosts) {
                router = new PipeRouter(map, stack.Position, c => getCost(c) + (taken.ContainsKey(c) ? takenCost : 0));
                points.ForEach(p => router.Lay(p.Position));
                if (!HasLoop(taken, router.Lines)) {
                    break;
                }
            }

            foreach (DrainPoint point in points) {
                network.AddNode(storey, HouseNodeType.Drain, point.Position, point.Room.Flat).Device = point.Device;
            }

            network.AddLines(storey, router.Lines);
        }

        // Своя разводка — дерево, и уложенное раньше — тоже. Кольцо выходит, если они встретились дважды
        private static bool HasLoop(Dictionary<Vector2Int, WireSides> taken, Dictionary<Vector2Int, WireSides> lines) {
            Dictionary<Vector2Int, WireSides> all = lines.ToDictionary(l => l.Key, l => l.Value | taken.GetValueOrDefault(l.Key));
            // Дальше своих клеток дойдём только по тем, что к ним примыкают
            Queue<Vector2Int> queue = new(all.Keys);
            while (queue.Count > 0) {
                Vector2Int cell = queue.Dequeue();
                foreach (Vector2Int near in StoreyMap.Steps.Where(s => (all[cell] & WireSidesExtensions.GetSide(s)) != 0).Select(s => cell + s).Where(c => !all.ContainsKey(c))) {
                    all[near] = taken[near];
                    queue.Enqueue(near);
                }
            }

            // Всё это один кусок: концов у его клеток вдвое больше, чем стыков
            int sides = all.Values.Sum(v => StoreyMap.Steps.Count(s => (v & WireSidesExtensions.GetSide(s)) != 0));
            return sides / 2 >= all.Count;
        }

        private static IEnumerable<DrainPoint> FindPoints(HouseNetworkBuilder network, int storey) {
            StoreyMap map = network.Storeys[storey];
            foreach (FurniturePlan device in map.Plan.Furniture.Where(f => DrainPoint.HasDrain(f.Type))) {
                if (DrainPoint.FindOwnWall(map, device) is { } wall) {
                    yield return new DrainPoint { Storey = storey, Room = map.GetRoom(device.Footprint.position), Position = wall, Device = device };
                }
            }

            // Раковина у персонала магазина: сама она не нарисована. Место у стояка ей выберет он сам
            List<RoomPlan> service = map.Plan.Rooms.Where(r => (r.IsInShop || map.Plan.IsShop) && r.Type is RoomType.StaffRoom or RoomType.Storeroom).ToList();
            bool hasStaff = service.Any(r => r.Type == RoomType.StaffRoom);
            foreach (RoomPlan room in service.Where(r => r.Type == (hasStaff ? RoomType.StaffRoom : RoomType.Storeroom))) {
                Vector2Int inner = map.GetWalls(room).OrderBy(w => StoreyMap.Steps.Any(s => !map.Plan.IsInside(w + s))).ThenByDescending(w => w.y).ThenBy(w => w.x).First();
                yield return new DrainPoint { Storey = storey, Room = room, Position = inner };
            }
        }
    }
}
