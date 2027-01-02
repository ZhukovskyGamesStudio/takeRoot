using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Сети квартала: от готовых труб под улицами до каждой постройки и то, что от них видно на земле. Зовут, когда в квартале уже стоит всё остальное
    public class NetworkPlanner {
        private readonly DistrictPlan _plan;
        private readonly CityPlan _city;
        private readonly NetworkBuildings _buildings;
        private readonly PowerLinePlanner _wires;
        private readonly OverheadLinePlanner _lines;
        private readonly List<NetworkTree> _trees = new();

        // Узлы улиц, к которым пришли ветки квартала
        private readonly Dictionary<NetworkNode, NetworkNode> _taps = new();
        private readonly List<NetworkNode> _transformers = new(), _heatPoints = new(), _gasPoints = new();
        private readonly List<(NetworkNode node, List<PlacedHouse> houses)> _cabinets = new();

        // Дома, которые греют воду сами
        private readonly Dictionary<PlacedHouse, NetworkNode> _ownHeat = new();
        private NetworkGround _ground;
        private NetworkDigger _digger;

        // Кого подключить не вышло и каким колодцам не нашлось места: для проверок
        public IReadOnlyList<NetworkNode> Lost => _digger.Lost;
        public NetworkWells Wells { get; private set; }

        public NetworkPlanner(DistrictPlan plan, CityPlan city, NetworkBuildings buildings, PowerLinePlanner wires) {
            _plan = plan;
            _city = city;
            _buildings = buildings;
            _lines = new OverheadLinePlanner(plan);
            _wires = wires;
        }

        public void PlanAll() {
            AddBuildings();
            NetworkTree midVoltage = HangKiosks();
            _ground = new NetworkGround(_plan);
            _digger = new NetworkDigger(_ground);
            Wells = new NetworkWells(_plan, _ground);
            _digger.Add(GetMains(NetworkKind.Storm));
            // Под улицами у каждой сети своё место, во дворах остальные обходят уже проложенное
            List<NetworkConsumer> drains = GetInlets(NetworkKind.Sewer), taps = GetInlets(NetworkKind.ColdWater).Concat(_heatPoints.Select(p => CreatePointInlet(p, NetworkKind.ColdWater))).ToList();
            NetworkTree sewer = LayMains(NetworkKind.Sewer), water = LayMains(NetworkKind.ColdWater), gas = LayMains(NetworkKind.Gas), telecom = LayMains(NetworkKind.Telecom), heat = LayMains(NetworkKind.Heat), hot = LayMains(NetworkKind.HotWater);
            midVoltage.Absorb(GetMains(NetworkKind.MidVoltage));
            _trees.Add(midVoltage);
            _digger.Add(midVoltage);
            // Сначала широкое и то, что течёт само: кабелю проще обойти трубу, чем трубе кабель
            AddHeat(heat, hot);
            Connect(sewer, drains);
            Wells.AddSewer(sewer);
            Connect(water, taps);
            Wells.AddWater(water);
            FeedOwnHeat(water);
            AddGas(gas);
            AddMidVoltage(midVoltage);
            AddLowVoltage();
            AddLighting();
            AddTelecom(telecom);
            foreach (NetworkNode node in _digger.Lost) {
                Debug.LogWarning($"No way for {node.Kind} to {node.Type} at {node.Position}");
            }

            _trees.ForEach(Export);
            _plan.Networks.Nodes.AddRange(_plan.Networks.Lines.SelectMany(l => new[] { l.From, l.To }).Except(_plan.Networks.Nodes).ToList());
            new HydrantSigns(_plan).HangAll();
        }

        // Трубы улиц вокруг. Отводы к фонарям и решёткам чужие, к ним не подключаются
        private NetworkTree GetMains(NetworkKind kind) {
            NetworkTree tree = new(kind);
            foreach (NetworkLine line in _plan.Networks.Lines.Where(l => l.Kind == kind && l.IsStreet)) {
                foreach (StreetMain part in StreetMain.Cut(line.Points, _plan.Area)) {
                    NetworkLink link = tree.Add(part.IsStartOutside ? CreateEdge(part.Points[0]) : line.From, part.IsEndOutside ? CreateEdge(part.Points[^1]) : line.To, part.Points);
                    (link.IsStreet, link.IsTrunk) = (true, line.IsTrunk);
                }
            }

            return tree;

            NetworkNode CreateEdge(Vector2 point) => new() { Type = NetworkNodeType.Edge, Kind = kind, Position = point };
        }

        private NetworkTree LayMains(NetworkKind kind) {
            NetworkTree tree = GetMains(kind);
            _trees.Add(tree);
            _digger.Add(tree);
            return tree;
        }

        // В план уходят только свои ветки. Конец ветки на улице — врезка: трубу там разрежут, когда соберут карту
        private void Export(NetworkTree tree) {
            tree.Merge();
            HashSet<NetworkNode> onStreet = tree.Links.Where(l => l.IsStreet).SelectMany(l => new[] { l.A, l.B }).ToHashSet();
            foreach (NetworkLink link in tree.Links.Where(l => !l.IsStreet)) {
                _plan.Networks.Lines.Add(new NetworkLine { Kind = tree.Kind, From = GetEnd(link.A), To = GetEnd(link.B), Points = link.Points, IsOverhead = link.IsOverhead, IsTrunk = link.IsTrunk });
            }

            NetworkNode GetEnd(NetworkNode node) {
                if (!onStreet.Contains(node)) {
                    return node;
                }

                if (!_taps.TryGetValue(node, out NetworkNode tap)) {
                    _taps[node] = tap = new NetworkNode { Type = NetworkNodeType.Joint, Kind = tree.Kind, Position = node.Position, IsTap = true };
                }

                return tap;
            }
        }

        private void AddBuildings() {
            _buildings.ReplaceLostBooths();
            _heatPoints.AddRange(_buildings.HeatPoints.Select(h => CreatePoint(NetworkNodeType.HeatPoint, NetworkKind.Heat, h, null)));
            _transformers.AddRange(_buildings.Kiosks.Select(k => CreatePoint(NetworkNodeType.Transformer, NetworkKind.MidVoltage, null, k)));
            _gasPoints.AddRange(_buildings.GasCabinets.Select(c => CreatePoint(NetworkNodeType.GasPoint, NetworkKind.Gas, null, c)));
            _transformers.AddRange(_plan.Houses.Where(h => h.Plan.Scheme == HouseScheme.Transformer).Select(h => CreatePoint(NetworkNodeType.Transformer, NetworkKind.MidVoltage, h, null)));
            foreach ((FurniturePlan item, List<PlacedHouse> houses) in _buildings.AddTelecomCabinets()) {
                _cabinets.Add((CreatePoint(NetworkNodeType.TelecomCabinet, NetworkKind.Telecom, null, item), houses));
            }
        }

        private static NetworkNode CreatePoint(NetworkNodeType type, NetworkKind kind, PlacedHouse house, FurniturePlan item) {
            // В тепловом пункте узел стоит на теплообменнике горячей воды, в будке на трансформаторе
            FurniturePlan device = house?.Plan.Furniture.Where(f => f.Type == FurnitureType.HeatExchanger || f.Type == FurnitureType.TransformerCabinet && f.View == 1).OrderBy(f => f.Position.x).FirstOrDefault();
            Vector2 center = device != null ? house.Position + device.Footprint.center : (house?.Area ?? item.Footprint).center;
            return new NetworkNode { Type = type, Kind = kind, House = house, Object = item, HasSwitch = true, Position = center - Vector2.one / 2f };
        }

        // Где нет тротуаров, 10 кВ идут по столбам улицы: провод от ближнего спускается на крышу киоска
        private NetworkTree HangKiosks() {
            NetworkTree tree = new(NetworkKind.MidVoltage);
            List<NetworkNode> poles = _plan.Networks.Nodes.Where(n => n.Type == NetworkNodeType.Pole && n.Kind == NetworkKind.MidVoltage).ToList();
            foreach (NetworkNode kiosk in _transformers.Where(t => t.Object != null)) {
                if (!_lines.TryHangKiosk(tree, kiosk, poles)) {
                    // Кабель приходит снизу, вводных изоляторов на крыше нет
                    kiosk.Object.View = 1;
                }
            }

            _lines.HangMidVoltage();
            return tree;
        }

        // От своего теплового пункта, а если его в квартале нет — прямо из канала под улицей
        private void AddHeat(NetworkTree main, NetworkTree hotMain) {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Heat), hotHouses = GetInlets(NetworkKind.HotWater);
            List<PlacedHouse> own = hotHouses.Select(h => h.Node.House).Where(h => IsFarFromHeatPoint(h) && houses.Any(c => c.Node.House == h)).Distinct().ToList();
            own.ForEach(h => HeatOwnWater(houses.Find(c => c.Node.House == h), hotHouses.Where(c => c.Node.House == h)));
            hotHouses.RemoveAll(h => own.Contains(h.Node.House));
            bool hasPoint = _heatPoints.Count > 0;
            NetworkTree heat = hasPoint ? new NetworkTree(NetworkKind.Heat) : main, hot = hasPoint ? new NetworkTree(NetworkKind.HotWater) : hotMain;
            if (hasPoint) {
                Connect(main, _heatPoints.Select(p => CreatePointInlet(p, NetworkKind.Heat)).ToList());
            }

            Distribute(heat, houses, _heatPoints);
            Distribute(hot, hotHouses, _heatPoints);
            foreach (NetworkTree tree in new[] { main, heat }.Distinct()) {
                Prune(tree);
                Wells.AddHeat(tree);
            }

            Prune(hot);
            Wells.ShareChambers(hot, new[] { main, heat });
        }

        // До ближайшего теплового пункта слишком далеко: воду такой дом греет сам, в своём узле ввода тепла
        private bool IsFarFromHeatPoint(PlacedHouse house) {
            const float reach = 380f * CityCells.TilesPerMeter;
            return _heatPoints.Count == 0 && !_city.Buildings.Any(b => b.Kind == BuildingKind.HeatPoint && Vector2.Distance(_plan.ToLocal(b.Area.center), house.Area.center) < reach);
        }

        private void HeatOwnWater(NetworkConsumer heat, IEnumerable<NetworkConsumer> hot) {
            heat.Node.Type = NetworkNodeType.HeatPoint;
            _ownHeat[heat.Node.House] = heat.Node;
            NetworkTree tree = new(NetworkKind.HotWater);
            tree.Roots.Add(heat.Node);
            foreach (NetworkConsumer inlet in hot) {
                tree.Add(heat.Node, inlet.Node, GetInside(heat.Node.Position, inlet.Node.Position));
            }

            _trees.Add(tree);
        }

        // Внутри дома вдоль стен
        private static List<Vector2> GetInside(Vector2 from, Vector2 to) => NetworkTree.RemoveStraight(new List<Vector2> { from, new(to.x, from.y), to });

        // Холодная вода от ввода доходит до своего нагревателя
        private void FeedOwnHeat(NetworkTree water) {
            foreach (NetworkNode inlet in water.Nodes.Where(n => n.Type == NetworkNodeType.Inlet && n.House != null && _ownHeat.ContainsKey(n.House)).ToList()) {
                water.Add(inlet, _ownHeat[inlet.House], GetInside(inlet.Position, _ownHeat[inlet.House].Position));
            }
        }

        private void Distribute(NetworkTree tree, List<NetworkConsumer> consumers, List<NetworkNode> points) {
            if (consumers.Count == 0) {
                return;
            }

            if (!_trees.Contains(tree)) {
                _trees.Add(tree);
            }

            _digger.Begin(tree);
            foreach (NetworkNode point in points) {
                // У теплового пункта последний ввод каждой сети — выход к домам
                if (point.House?.Plan.Inlets.FindLast(i => i.Kind == tree.Kind) is { } outlet) {
                    _digger.AddOutlet(point, outlet);
                } else {
                    _digger.AddOrigin(point);
                }
            }

            _digger.ConnectAll(consumers);
        }

        private void Connect(NetworkTree tree, List<NetworkConsumer> consumers) {
            _digger.Begin(tree);
            _digger.ConnectAll(consumers);
            Prune(tree);
        }

        // Частные дома стоят вдоль улицы и берут газ из неё, а во дворы от шкафа идёт своя ветка
        private void AddGas(NetworkTree main) {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Gas), direct = houses.Where(h => _gasPoints.Count == 0 || h.Node.House.Plan.IsPrivate).ToList();
            Connect(main, _gasPoints.Select(p => _digger.CreateAround(p)).Concat(direct).ToList());
            if (_gasPoints.Count > 0) {
                Distribute(new NetworkTree(NetworkKind.Gas), houses.Except(direct).ToList(), _gasPoints);
            }
        }

        // К подвешенному киоску ток уже пришёл, остальным кабель из-под улицы или со столба
        private void AddMidVoltage(NetworkTree tree) {
            HashSet<NetworkNode> fed = tree.Nodes.ToHashSet();
            _digger.Begin(tree);
            foreach (NetworkNode pole in _plan.Networks.Nodes.Where(n => n.Type == NetworkNodeType.Pole && n.Kind == NetworkKind.MidVoltage && _plan.Area.Contains(n.Object.Position))) {
                _digger.AddPlace(pole);
            }

            _digger.ConnectAll(_transformers.Where(t => !fed.Contains(t)).Select(t => CreatePointInlet(t, NetworkKind.MidVoltage)));
            Prune(tree);
        }

        // Частные дома висят на столбах, остальным кабель от будки. Столбы улицы питаются от будки, если она рядом
        private void AddLowVoltage() {
            const float maxCable = 170f;
            NetworkTree tree = _wires.Network;
            _trees.Add(tree);
            if (_transformers.Count == 0) {
                tree.Absorb(GetMains(NetworkKind.LowVoltage));
            }

            List<NetworkNode> poles = _plan.Networks.Nodes.Where(n => n.Type == NetworkNodeType.Pole && n.Kind == NetworkKind.LowVoltage && _plan.Area.Contains(n.Object.Position)).ToList();
            _digger.Begin(tree);
            _transformers.ForEach(_digger.AddOrigin);
            if (_transformers.Count > 0 && poles.Count > 0 && poles.Select(_digger.CreateAround).OrderBy(_digger.GetDistance).First() is { } nearest && _digger.GetDistance(nearest) < maxCable) {
                _digger.ConnectAll(new[] { nearest });
            }

            poles.ForEach(_digger.AddPlace);
            _digger.ConnectAll(GetInlets(NetworkKind.LowVoltage));
        }

        // Ряд фонарей под тротуаром ведёт сама улица, будка только подаёт на него ток. Свои у квартала фонари во дворе
        private void AddLighting() {
            NetworkTree tree = LayMains(NetworkKind.Lighting);
            List<NetworkConsumer> lamps = _plan.Objects.Where(o => o.Id == 0 && o.Type is FurnitureType.Lamppost or FurnitureType.TallLamp).Where(o => o.Id == 0).Select(o => CreateThing(o, NetworkKind.Lighting, NetworkNodeType.Lamp)).ToList();
            _digger.Begin(tree);
            if (tree.Links.Count > 0 && _transformers.Count > 0) {
                _digger.ConnectAll(new[] { CreatePointInlet(_transformers[0], NetworkKind.Lighting) });
            }

            _transformers.ForEach(_digger.AddOrigin);
            _digger.ConnectAll(lamps);
        }

        // Дома с подъездами подключены к шкафам, а частные и магазины прямо к улице
        private List<NetworkConsumer> GetDirectTelecom() {
            HashSet<PlacedHouse> inGroups = _cabinets.SelectMany(c => c.houses).ToHashSet();
            return GetInlets(NetworkKind.Telecom).Where(h => !inGroups.Contains(h.Node.House)).ToList();
        }

        private void AddTelecom(NetworkTree main) {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Telecom);
            Connect(main, _cabinets.Select(c => _digger.CreateAround(c.node)).Concat(GetDirectTelecom()).ToList());
            Wells.AddTelecom(main);
            foreach ((NetworkNode node, List<PlacedHouse> group) in _cabinets) {
                Distribute(new NetworkTree(NetworkKind.Telecom), houses.Where(h => group.Contains(h.Node.House)).ToList(), new List<NetworkNode> { node });
            }
        }

        private static void Prune(NetworkTree tree) => tree.Prune(n => IsUsed(n) || n.Type == NetworkNodeType.Edge);

        // Ради этого узла сеть и вели
        private static bool IsUsed(NetworkNode node) => node.Type is not (NetworkNodeType.Joint or NetworkNodeType.Edge);

        // Вводы домов, как их назначил сам дом. Будка и тепловой пункт для своих сетей не потребители, а начало следующей
        private List<NetworkConsumer> GetInlets(NetworkKind kind) {
            HashSet<PlacedHouse> wired = _wires.Network.Nodes.Where(n => n.Type == NetworkNodeType.Inlet && n.Kind == kind).Select(n => n.House).ToHashSet();
            return _plan.Houses.Where(h => !wired.Contains(h) && !(h.Plan.Scheme == HouseScheme.Transformer && kind.IsPower()) && !(h.Plan.Scheme == HouseScheme.HeatPoint && kind is NetworkKind.Heat or NetworkKind.HotWater or NetworkKind.ColdWater))
                .SelectMany(h => h.Plan.Inlets.Where(i => i.Kind == kind).Select(i => NetworkConsumer.AtWall(new NetworkNode { Type = NetworkNodeType.Inlet, Kind = kind, House = h, Position = h.Position + i.Position }, i.Side, _ground))).ToList();
        }

        // Ввод в будку или тепловой пункт. Если здание не сказало, где он, — с любой стороны
        private NetworkConsumer CreatePointInlet(NetworkNode point, NetworkKind kind) {
            if (point.House?.Plan.Inlets.Find(i => i.Kind == kind) is not { } inlet) {
                return _digger.CreateAround(point);
            }

            NetworkConsumer consumer = NetworkConsumer.AtWall(new NetworkNode { Position = point.House.Position + inlet.Position }, inlet.Side, _ground);
            consumer.Node = point;
            return consumer;
        }

        private static NetworkConsumer CreateThing(FurniturePlan item, NetworkKind kind, NetworkNodeType type = NetworkNodeType.Inlet) {
            bool isLamp = type == NetworkNodeType.Lamp;
            NetworkNode node = new() { Type = type, Kind = kind, Object = item, Position = item.Footprint.center - Vector2.one / 2f };
            return NetworkConsumer.Around(node, item.Footprint, isLamp ? 0 : 1);
        }
    }
}
