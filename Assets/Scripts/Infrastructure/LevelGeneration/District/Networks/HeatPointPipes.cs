using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Трубы теплового пункта под полом. Тепло из города греет все теплообменники. Из первого горячая вода, из остальных
    // отопление идут каждая через свой насос к выходу в дальней стене. Первый ввод Heat — из города, второй — к домам
    public class HeatPointPipes {
        private readonly HousePlan _house;
        private readonly HouseNetworkBuilder _network;

        public HeatPointPipes(HousePlan house) {
            _house = house;
            // Общий ввод в передней стене здесь лишний: трубы входят и выходят сзади
            house.Inlets.RemoveAll(i => i.Kind == NetworkKind.Heat);
            house.Networks.RemoveAll(n => n.Kind == NetworkKind.Heat);
            _network = new HouseNetworkBuilder(house, NetworkKind.Heat);
        }

        public void Lay() {
            RectInt[] exchangers = GetPlaces(FurnitureType.HeatExchanger), pumps = GetPlaces(FurnitureType.PumpGroup);
            RectInt first = exchangers[0], last = exchangers[^1], hotPump = pumps[0], heatPump = pumps[^1];
            int wall = _network.Bounds.yMax - 1, behind = first.yMax - 1, front = first.yMin, afterHeating = front - 2, afterPump = hotPump.yMax + 1;
            // У насосов снизу труба, из которой они берут воду, а над ней та, куда качают
            int suction = hotPump.yMin, pressure = hotPump.yMax - 1;
            foreach (FurniturePlan exchanger in _house.Furniture.Where(f => f.Type == FurnitureType.HeatExchanger)) {
                _network.AddNode(0, HouseNodeType.HeatNode, exchanger.Footprint.position + Vector2Int.one, 0, 1.5f).Device = exchanger;
            }

            // Из города, за спиной у всех теплообменников
            Vector2Int inlet = new(first.xMax, wall);
            _network.AddInlet(inlet, Side.North);
            Lay(inlet, new Vector2Int(inlet.x, behind));
            Lay(new Vector2Int(first.xMin + 1, behind), new Vector2Int(last.xMin + 1, behind));

            // Отопление: насос, дальше вдоль боковой стены на улицу
            foreach (RectInt exchanger in exchangers.Skip(1)) {
                Lay(new Vector2Int(exchanger.xMin + 2, front), new Vector2Int(exchanger.xMin + 2, afterHeating));
            }

            Lay(new Vector2Int(exchangers[1].xMin + 2, afterHeating), new Vector2Int(last.xMin + 2, afterHeating));
            Lay(new Vector2Int(heatPump.xMin + 1, afterHeating), new Vector2Int(heatPump.xMin + 1, suction));
            Vector2Int outlet = new(last.xMax + 1, wall);
            _network.AddInlet(outlet, Side.North);
            Lay(new Vector2Int(heatPump.xMax - 1, pressure), new Vector2Int(heatPump.xMax - 1, afterPump), new Vector2Int(outlet.x, afterPump), outlet);

            PlumbingPlan water = _house.Plumbing;
            Vector2Int hotOutlet = new(first.xMin - 1, wall), meter = water.Points.Find(p => p.Type == PipePointType.Meter).Position;
            _house.Inlets.Add(new HouseInlet { Kind = NetworkKind.HotWater, Position = hotOutlet, Side = Side.North });
            LayPipe(water.HotUnder, new Vector2Int(first.xMax - 2, front), new Vector2Int(first.xMax - 2, suction));
            LayPipe(water.HotUnder, new Vector2Int(hotPump.xMin, pressure), new Vector2Int(hotPump.xMin, afterPump), new Vector2Int(hotOutlet.x, afterPump), hotOutlet);
            // Холодная сначала проходит счётчик на стене и только потом идёт греться
            LayPipe(water.ColdUnder, meter, new Vector2Int(first.xMin + 1, meter.y), new Vector2Int(first.xMin + 1, behind));
        }

        private RectInt[] GetPlaces(FurnitureType type) => _house.Furniture.Where(f => f.Type == type).Select(f => f.Footprint).OrderBy(f => f.xMin).ToArray();

        private void Lay(params Vector2Int[] corners) => LayPipe(_network.At(0).Under, corners);

        private static void LayPipe(Dictionary<Vector2Int, WireSides> lines, params Vector2Int[] corners) {
            for (int i = 1; i < corners.Length; i++) {
                HouseNetworkBuilder.LayStraight(lines, corners[i - 1], corners[i]);
            }
        }
    }
}
