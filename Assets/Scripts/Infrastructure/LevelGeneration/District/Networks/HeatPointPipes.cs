using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Трубы теплового пункта под полом. Тепло из города греет все теплообменники. Из первого горячая вода, из остальных
    // отопление идут каждая через свой насос к выходу в дальней стене. Первый ввод Heat — из города, второй — к домам.
    // Концы стоят ровно на нарисованных патрубках: красная труба у красного, синяя у синего
    public class HeatPointPipes {
        // Половина расстояния между подачей и обраткой, как на линиях улицы. У воды своя
        private const float Pair = 5f / 32f, WaterPair = 4f / 32f;

        // Патрубки теплообменника от угла его места: наружные для тепла из города, внутренние для того, что он греет
        private const float CityRed = -7f / 32f, HouseRed = 11f / 32f, HouseBlue = 85f / 32f, CityBlue = 103f / 32f, Port = -12f / 32f;

        // Концы коллекторов насоса: красный сверху, синий снизу
        private const float PumpLeft = -15f / 32f, PumpRight = 111f / 32f, PumpRed = 52f / 32f, PumpBlue = 12f / 32f;

        // Насколько в стороне от насоса спускаются к нему трубы
        private const float NearPump = 9f / 32f, FarPump = 21f / 32f;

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
            foreach (FurniturePlan exchanger in _house.Furniture.Where(f => f.Type == FurnitureType.HeatExchanger)) {
                _network.AddNode(0, HouseNodeType.HeatNode, exchanger.Footprint.position + Vector2Int.one, 0, 1.5f).Device = exchanger;
            }

            int wall = _network.Bounds.yMax - 1;
            LayCity(exchangers, wall);
            LayHeating(exchangers.Skip(1).ToArray(), pumps[^1], wall);
            LayWater(exchangers[0], pumps[0], wall);
        }

        // Из города, за спиной у всех теплообменников
        private void LayCity(RectInt[] exchangers, int wall) {
            RectInt first = exchangers[0], last = exchangers[^1];
            Vector2Int inlet = new(first.xMax, wall);
            _network.AddInlet(inlet, Side.North);
            float behind = first.yMax - 1, port = first.yMin + Port;
            foreach (bool isReturn in new[] { false, true }) {
                float shift = isReturn ? -Pair : Pair, trunk = behind + shift, side = isReturn ? CityBlue : CityRed;
                Add(NetworkKind.Heat, isReturn, FloorPipeEnd.Open, FloorPipeEnd.Joint, new Vector2(inlet.x - shift, wall + shift), new Vector2(inlet.x - shift, trunk));
                Add(NetworkKind.Heat, isReturn, FloorPipeEnd.Joint, FloorPipeEnd.Joint, new Vector2(first.xMin + side, trunk), new Vector2(last.xMin + side, trunk));
                foreach (RectInt exchanger in exchangers) {
                    Add(NetworkKind.Heat, isReturn, FloorPipeEnd.Joint, FloorPipeEnd.Flange, new Vector2(exchanger.xMin + side, trunk), new Vector2(exchanger.xMin + side, port));
                }
            }
        }

        // Отопление: насос, дальше вдоль боковой стены на улицу
        private void LayHeating(RectInt[] exchangers, RectInt pump, int wall) {
            Vector2Int outlet = new(exchangers[^1].xMax + 1, wall);
            _network.AddInlet(outlet, Side.North);
            foreach (bool isReturn in new[] { false, true }) {
                float shift = isReturn ? -Pair : Pair, trunk = exchangers[0].yMin - 2 + shift, side = isReturn ? HouseBlue : HouseRed;
                float down = pump.xMin + PumpLeft - (isReturn ? FarPump : NearPump), into = pump.yMin + (isReturn ? PumpBlue : PumpRed);
                float[] ports = exchangers.Select(e => e.xMin + side).ToArray();
                foreach (float x in ports) {
                    Add(NetworkKind.Heat, isReturn, FloorPipeEnd.Flange, FloorPipeEnd.Joint, new Vector2(x, exchangers[0].yMin + Port), new Vector2(x, trunk));
                }

                Add(NetworkKind.Heat, isReturn, FloorPipeEnd.Joint, FloorPipeEnd.Joint, new Vector2(Mathf.Min(down, ports.Min()), trunk), new Vector2(Mathf.Max(down, ports.Max()), trunk));
                Add(NetworkKind.Heat, isReturn, FloorPipeEnd.Joint, FloorPipeEnd.Flange, new Vector2(down, trunk), new Vector2(down, into), new Vector2(pump.xMin + PumpLeft, into));
                Add(NetworkKind.Heat, isReturn, FloorPipeEnd.Flange, FloorPipeEnd.Open, new Vector2(pump.xMin + PumpRight, into), new Vector2(outlet.x - shift, into), new Vector2(outlet.x - shift, wall + shift));
            }
        }

        // Холодная сначала проходит счётчик на стене и только потом идёт греться. Горячая через свой насос уходит на улицу
        private void LayWater(RectInt exchanger, RectInt pump, int wall) {
            PlumbingPlan water = _house.Plumbing;
            Vector2Int outlet = new(exchanger.xMin - 1, wall), meter = water.Points.Find(p => p.Type == PipePointType.Meter).Position, next = meter + Vector2Int.right;
            _house.Inlets.Add(new HouseInlet { Kind = NetworkKind.HotWater, Position = outlet, Side = Side.North });
            HouseNetworkBuilder.LayStraight(water.ColdUnder, meter, next);
            float port = exchanger.yMin + Port, trunk = exchanger.yMin - 2, right = pump.xMin + PumpRight + FarPump, into = pump.yMin + PumpRed;
            Add(NetworkKind.ColdWater, false, FloorPipeEnd.Open, FloorPipeEnd.Flange, new Vector2(next.x + WaterPair, next.y - WaterPair), new Vector2(exchanger.xMin + HouseBlue, next.y - WaterPair), new Vector2(exchanger.xMin + HouseBlue, port));
            Add(NetworkKind.HotWater, false, FloorPipeEnd.Flange, FloorPipeEnd.Flange, new Vector2(exchanger.xMin + HouseRed, port), new Vector2(exchanger.xMin + HouseRed, trunk), new Vector2(right, trunk), new Vector2(right, into), new Vector2(pump.xMin + PumpRight, into));
            Add(NetworkKind.HotWater, false, FloorPipeEnd.Flange, FloorPipeEnd.Open, new Vector2(pump.xMin + PumpLeft, into), new Vector2(outlet.x - WaterPair, into), new Vector2(outlet.x - WaterPair, wall + WaterPair));
        }

        private RectInt[] GetPlaces(FurnitureType type) => _house.Furniture.Where(f => f.Type == type).Select(f => f.Footprint).OrderBy(f => f.xMin).ToArray();

        private void Add(NetworkKind kind, bool isReturn, FloorPipeEnd start, FloorPipeEnd end, params Vector2[] way) {
            _house.FloorPipes.Add(new FloorPipe { Kind = kind, IsReturn = isReturn, Start = start, End = end, Way = way });
        }
    }
}
