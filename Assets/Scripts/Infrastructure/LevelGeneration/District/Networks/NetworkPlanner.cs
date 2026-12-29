using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Все сети клетки: магистрали под улицами, вводы во все постройки, столбы и то, что от сетей видно на земле. Зовут, когда в клетке уже стоит всё остальное
    public class NetworkPlanner {
        private readonly DistrictPlan _plan;
        private readonly CityPlan _city;
        private readonly RectInt _cityArea;
        private readonly NetworkBuildings _buildings;
        private readonly StreetNetworks _streets;
        private readonly PowerLinePlanner _wires;
        private readonly List<NetworkTree> _trees = new();
        private readonly List<NetworkNode> _transformers = new(), _heatPoints = new(), _gasPoints = new();
        private readonly List<(NetworkNode node, List<PlacedHouse> houses)> _cabinets = new();
        private NetworkGround _ground;
        private NetworkDigger _digger;

        // Кого подключить не вышло и каким колодцам не нашлось места: для проверок
        public IReadOnlyList<NetworkNode> Lost => _digger.Lost;
        public NetworkWells Wells { get; private set; }

        public NetworkPlanner(DistrictPlan plan, CityPlan city, Vector2Int cell, int seed, IReadOnlyDictionary<CityStreet, RoadLine> roads, PowerLinePlanner wires) {
            _plan = plan;
            _city = city;
            _cityArea = CityCells.GetArea(cell);
            _buildings = new NetworkBuildings(plan, seed);
            _streets = new StreetNetworks(plan, city, cell, roads);
            _wires = wires;
        }

        public void PlanAll() {
            AddHighVoltage();
            AddBuildings();
            AddKioskLines();
            _ground = new NetworkGround(_plan);
            _digger = new NetworkDigger(_ground);
            Wells = new NetworkWells(_plan, _ground);
            AddStorm();
            // Под улицами у каждой сети своё место, во дворах остальные обходят уже проложенное
            List<NetworkConsumer> drains = GetInlets(NetworkKind.Sewer), taps = GetInlets(NetworkKind.ColdWater).Concat(_heatPoints.Select(p => CreatePointInlet(p, NetworkKind.ColdWater))).ToList();
            NetworkTree sewer = LayMains(NetworkKind.Sewer, drains.Select(GetPlace)), water = LayMains(NetworkKind.ColdWater, taps.Select(GetPlace)), gas = LayGas(), telecom = LayTelecom(), midVoltage = LayMains(NetworkKind.MidVoltage, GetUnfed().Select(b => b.Position));
            // Сначала широкое и то, что течёт само: кабелю проще обойти трубу, чем трубе кабель
            AddHeat();
            ConnectHouses(sewer, drains);
            Wells.AddSewer(sewer);
            ConnectHouses(water, taps);
            Wells.AddWater(water);
            AddGas(gas);
            AddMidVoltage(midVoltage);
            AddLowVoltage();
            AddLighting();
            AddTelecom(telecom);
            foreach (NetworkTree tree in _trees) {
                tree.Merge();
                _plan.Networks.Lines.AddRange(tree.GetLines());
            }

            _plan.Networks.Nodes.AddRange(_plan.Networks.Lines.SelectMany(l => new[] { l.From, l.To }).Distinct());
        }

        private void AddHighVoltage() {
            OverheadLinePlanner lines = new(_plan);
            foreach (CityMain main in _city.Utilities.Mains.Where(m => m.Kind == NetworkKind.HighVoltage && m.IsOverhead)) {
                NetworkTree tree = lines.AddHighVoltage(main.Points.Select(_streets.ToTiles).ToList());
                if (tree.Links.Count > 0) {
                    _trees.Add(tree);
                }
            }
        }

        private void AddBuildings() {
            foreach (CityBuilding building in _city.Buildings.Where(b => b.Kind is BuildingKind.HeatPoint or BuildingKind.TransformerKiosk or BuildingKind.GasCabinet && _cityArea.Contains(Vector2Int.FloorToInt(b.Area.center)))) {
                Vector2 center = _streets.ToTiles(building.Area.center);
                switch (building.Kind) {
                    case BuildingKind.HeatPoint when _buildings.AddHeatPoint(center) is { } house:
                        _heatPoints.Add(CreatePoint(NetworkNodeType.HeatPoint, NetworkKind.Heat, house, null));
                        break;
                    case BuildingKind.TransformerKiosk when _buildings.AddThing(FurnitureType.TransformerKiosk, center) is { } item:
                        _transformers.Add(CreatePoint(NetworkNodeType.Transformer, NetworkKind.MidVoltage, null, item));
                        break;
                    case BuildingKind.GasCabinet when _buildings.AddThing(FurnitureType.GasCabinet, center) is { } item:
                        _gasPoints.Add(CreatePoint(NetworkNodeType.GasPoint, NetworkKind.Gas, null, item));
                        break;
                }
            }

            _transformers.AddRange(_plan.Houses.Where(h => h.Plan.Scheme == HouseScheme.Transformer).Select(h => CreatePoint(NetworkNodeType.Transformer, NetworkKind.MidVoltage, h, null)));
            foreach ((FurniturePlan item, List<PlacedHouse> houses) in _buildings.AddTelecomCabinets()) {
                NetworkNode node = CreatePoint(NetworkNodeType.TelecomCabinet, NetworkKind.Telecom, null, item);
                node.HasSwitch = false;
                _cabinets.Add((node, houses));
            }
        }

        private static NetworkNode CreatePoint(NetworkNodeType type, NetworkKind kind, PlacedHouse house, FurniturePlan item) {
            return new NetworkNode { Type = type, Kind = kind, House = house, Object = item, HasSwitch = true, Position = (house?.Area ?? item.Footprint).center - Vector2.one / 2f };
        }

        // К киоску в частном секторе 10 кВ приходят по своим столбам, если город не проложил туда кабель
        private void AddKioskLines() {
            OverheadLinePlanner lines = new(_plan);
            foreach (NetworkNode kiosk in _transformers.Where(t => t.Object != null).ToList()) {
                RoadLine road = StreetMain.FindStreet(_plan, kiosk.Position);
                if (road == null || road.HasSidewalks) {
                    continue;
                }

                NetworkTree tree = lines.AddMidVoltage(road, kiosk, IsFedFromEnd(road));
                if (tree.Links.Count > 0) {
                    _trees.Add(tree);
                }
            }
        }

        // С какого края приходит питание: откуда ведёт магистраль города, а без неё — где ближе центр
        private bool IsFedFromEnd(RoadLine road) {
            foreach (CityMain main in _city.Utilities.Mains.Where(m => m.Kind == NetworkKind.MidVoltage)) {
                List<Vector2> points = main.Points.Select(_streets.ToTiles).ToList();
                (float distance, float from) = CityCurve.GetNearest(road.Points, points[0]);
                (float distanceEnd, float to) = CityCurve.GetNearest(road.Points, points[^1]);
                if (distance < 1f && distanceEnd < 1f || StreetMain.FindStreet(_plan, points[^1]) == road && distanceEnd < 1f) {
                    return from > to;
                }
            }

            Vector2 center = _streets.ToTiles(_city.Center);
            return (road.Points[^1] - center).sqrMagnitude < (road.Points[0] - center).sqrMagnitude;
        }

        private void AddStorm() {
            const float shortest = 60f;
            List<StreetMain> mains = _streets.GetCityMains(NetworkKind.Storm);
            IEnumerable<RoadLine> streets = _plan.Roads.Where(r => r.IsStreet && r.HasSidewalks && !r.IsTrack && StreetMain.Cut(r.Points, _plan.Area).Sum(p => CityCurve.GetLength(p.Points)) > shortest);
            mains.AddRange(_streets.LayAlong(streets.Where(s => mains.All(m => m.Road != s)), NetworkKind.Storm));
            NetworkTree tree = Connect(NetworkKind.Storm, mains);
            Wells.AddStorm(tree, mains.Where(m => m.Road != null));
        }

        // Городская сеть и своя под улицами, где её не хватило. Дальше к ней подключаются дома
        private NetworkTree Connect(NetworkKind kind, List<StreetMain> mains) {
            NetworkTree tree = _streets.Connect(kind, mains);
            _streets.FeedFromEdges(tree);
            _trees.Add(tree);
            _digger.Add(tree);
            return tree;
        }

        private NetworkTree LayMains(NetworkKind kind, IEnumerable<Vector2> places) {
            List<StreetMain> mains = _streets.GetCityMains(kind);
            HashSet<RoadLine> covered = mains.Select(m => m.Road).ToHashSet();
            List<RoadLine> needed = places.Select(p => StreetMain.FindStreet(_plan, p)).Where(r => r != null && !covered.Contains(r)).Distinct().ToList();
            mains.AddRange(_streets.LayAlong(needed, kind));
            return Connect(kind, mains);
        }

        private void AddHeat() {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Heat), hotHouses = GetInlets(NetworkKind.HotWater);
            NetworkTree main = null;
            Vector2? neighbour = _heatPoints.Count == 0 && houses.Count + hotHouses.Count > 0 ? FindInCity(GetMiddle(houses.Concat(hotHouses)), BuildingKind.HeatPoint) : null;
            // Домам хватает одной трубы под ближайшей улицей, пока теплового пункта нет нигде
            bool isFromStreet = _heatPoints.Count == 0 && neighbour == null && houses.Count > 0;
            if (_heatPoints.Count > 0 || isFromStreet || _streets.GetCityMains(NetworkKind.Heat).Count > 0) {
                main = LayMains(NetworkKind.Heat, _heatPoints.Count > 0 ? _heatPoints.Select(p => p.Position) : isFromStreet ? new[] { GetMiddle(houses) } : new Vector2[0]);
                _digger.Begin(main);
                _digger.ConnectAll(_heatPoints.Select(p => CreatePointInlet(p, NetworkKind.Heat)));
            }

            NetworkTree heat = isFromStreet ? main : new NetworkTree(NetworkKind.Heat);
            NetworkNode edge = Distribute(heat, houses, _heatPoints, neighbour);
            // Без теплового пункта горячая вода приходит оттуда же, откуда отопление: в том же канале под улицей
            NetworkTree hot = isFromStreet && hotHouses.Count > 0 ? LayMains(NetworkKind.HotWater, new[] { GetMiddle(houses) }) : new NetworkTree(NetworkKind.HotWater);
            Distribute(hot, hotHouses, _heatPoints, neighbour ?? edge?.Position ?? main?.Roots.FirstOrDefault()?.Position);
            foreach (NetworkTree tree in new[] { main, heat }.Where(t => t != null).Distinct()) {
                bool isOwn = _streets.GetCityMains(NetworkKind.Heat).Count == 0;
                tree.Prune(n => IsUsed(n) || n.Type == NetworkNodeType.Edge && !isOwn);
                Wells.AddHeat(tree);
            }

            hot.Prune(IsUsed);
            Wells.ShareChambers(hot, new[] { main, heat }.Where(t => t != null));
        }

        // От пунктов этой клетки, а если их нет — с края карты
        private NetworkNode Distribute(NetworkTree tree, List<NetworkConsumer> consumers, List<NetworkNode> points, Vector2? neighbour) {
            if (consumers.Count == 0) {
                return null;
            }

            if (!_trees.Contains(tree)) {
                _trees.Add(tree);
            }

            _digger.Begin(tree);
            points.ForEach(_digger.AddOrigin);
            NetworkNode edge = points.Count == 0 && tree.Links.Count == 0 && neighbour is { } target ? _digger.AddBorder(GetMiddle(consumers), target) : null;
            _digger.ConnectAll(consumers);
            return edge;
        }

        private void ConnectHouses(NetworkTree tree, List<NetworkConsumer> houses) {
            _digger.Begin(tree);
            _digger.ConnectAll(houses);
            Prune(tree);
        }

        // Труба под улицей: к шкафам, а без них прямо к домам
        private NetworkTree LayGas() {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Gas);
            List<Vector2> privates = GetPrivatePlaces(houses);
            if (_gasPoints.Count > 0) {
                return LayMains(NetworkKind.Gas, _gasPoints.Select(p => p.Position));
            }

            return FindGasNeighbour(houses) != null ? new NetworkTree(NetworkKind.Gas) : LayMains(NetworkKind.Gas, privates.Count > 0 ? privates : houses.Select(GetPlace));
        }

        // Шкаф за краем клетки питает только дворы, когда под улицами газа нет
        private Vector2? FindGasNeighbour(List<NetworkConsumer> houses) {
            bool hasStreet = _streets.GetCityMains(NetworkKind.Gas).Count > 0 || GetPrivatePlaces(houses).Count > 0;
            return hasStreet || houses.Count == 0 ? null : FindInCity(GetMiddle(houses), BuildingKind.GasCabinet);
        }

        // Частные дома стоят вдоль улицы и берут газ из неё, а во дворы от шкафа идёт своя ветка
        private static List<Vector2> GetPrivatePlaces(List<NetworkConsumer> houses) => houses.Where(h => h.Node.House.Plan.IsPrivate).Select(GetPlace).ToList();

        private void AddGas(NetworkTree main) {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Gas);
            if (_gasPoints.Count == 0) {
                Distribute(main, houses, _gasPoints, FindGasNeighbour(houses));
                Prune(main);
                return;
            }

            bool hasCity = _streets.GetCityMains(NetworkKind.Gas).Count > 0;
            _digger.Begin(main);
            _digger.ConnectAll(_gasPoints.Select(p => _digger.CreateAround(p)));
            main.Prune(n => IsUsed(n) || n.Type == NetworkNodeType.Edge && hasCity);
            List<Vector2> privates = GetPrivatePlaces(houses);
            List<StreetMain> mains = _streets.LayAlong(privates.Select(p => StreetMain.FindStreet(_plan, p)), NetworkKind.Gas, true);
            NetworkTree tree = _streets.Connect(NetworkKind.Gas, mains);
            _trees.Add(tree);
            _digger.Begin(tree);
            if (mains.Count > 0) {
                _digger.ConnectAll(_gasPoints.Select(p => _digger.CreateAround(p)));
            }

            _gasPoints.ForEach(_digger.AddOrigin);
            _streets.FeedFromEdges(tree);
            _digger.ConnectAll(houses);
            Prune(tree);
        }

        // Будки, к которым 10 кВ не пришли по столбам
        private List<NetworkNode> GetUnfed() => _transformers.Except(_trees.Where(t => t.Kind == NetworkKind.MidVoltage).SelectMany(t => t.Nodes)).ToList();

        private void AddMidVoltage(NetworkTree tree) {
            bool hasCity = _streets.GetCityMains(NetworkKind.MidVoltage).Count > 0;
            List<NetworkNode> booths = GetUnfed();
            _digger.Begin(tree);
            _digger.ConnectAll(booths.Select(b => CreatePointInlet(b, NetworkKind.MidVoltage)));
            tree.Prune(n => IsUsed(n) || n.Type == NetworkNodeType.Edge && hasCity);
        }

        // Частные дома висят на столбах, остальным кабель от будки. Сами столбы питаются от будки или киоска, если те рядом
        private void AddLowVoltage() {
            const float maxCable = 170f;
            NetworkTree tree = _wires.Network;
            _trees.Add(tree);
            _wires.JoinLines(line => line.Any(n => n.Type == NetworkNodeType.Edge));
            List<NetworkConsumer> consumers = GetInlets(NetworkKind.LowVoltage);
            consumers.AddRange(_wires.Unreached.Where(h => consumers.All(c => c.Node.House != h)).Select(h => {
                Vector2Int meter = h.Position + h.Plan.Wiring.Points.Find(p => p.Type == WirePointType.Meter).Position;
                return NetworkConsumer.AtWall(new NetworkNode { Type = NetworkNodeType.Inlet, Kind = NetworkKind.LowVoltage, House = h, Position = meter }, h.IsStreetOnNorth ? Side.North : Side.South, _ground);
            }));
            consumers.AddRange(_plan.Pavilions.Where(p => p.Type is FurnitureType.Kiosk or FurnitureType.KioskModern).Select(p => CreateThing(p, NetworkKind.LowVoltage)));
            _digger.Begin(tree);
            _transformers.ForEach(_digger.AddOrigin);
            List<HashSet<NetworkNode>> lines = tree.GetComponents().Where(l => l.Any(n => n.Type == NetworkNodeType.Pole)).ToList();
            foreach (HashSet<NetworkNode> line in lines) {
                NetworkConsumer nearest = _transformers.Count == 0 ? null : line.Where(n => n.Type == NetworkNodeType.Pole).Select(_digger.CreateAround).OrderBy(_digger.GetDistance).First();
                NetworkNode edge = line.FirstOrDefault(n => n.Type == NetworkNodeType.Edge);
                if (nearest != null && (edge == null || _digger.GetDistance(nearest) < maxCable)) {
                    _digger.ConnectAll(new[] { nearest });
                } else if (edge != null) {
                    edge.IsSource = true;
                    tree.Roots.Add(edge);
                }

                foreach (NetworkNode pole in line.Where(n => n.Type == NetworkNodeType.Pole)) {
                    _digger.AddPlace(pole);
                }
            }

            AddBorderIfDark(tree, consumers);
            _digger.ConnectAll(consumers);
        }

        private void AddLighting() {
            NetworkTree tree = new(NetworkKind.Lighting);
            List<NetworkConsumer> consumers = _plan.Objects.Where(o => o.Type is FurnitureType.Lamppost or FurnitureType.TallLamp).Select(o => CreateThing(o, NetworkKind.Lighting, NetworkNodeType.Lamp))
                .Concat(_plan.Pavilions.Where(p => p.Type is not (FurnitureType.Kiosk or FurnitureType.KioskModern)).Select(p => CreateThing(p, NetworkKind.Lighting))).ToList();
            if (consumers.Count == 0) {
                return;
            }

            _trees.Add(tree);
            _digger.Begin(tree);
            _transformers.ForEach(_digger.AddOrigin);
            AddBorderIfDark(tree, consumers);
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks)) {
                AddLampLine(tree, road, consumers);
            }

            _digger.ConnectAll(consumers);
        }

        // Кабель под тротуаром вдоль всего ряда фонарей, к каждому от него отвод
        private void AddLampLine(NetworkTree tree, RoadLine road, List<NetworkConsumer> consumers) {
            const float beside = 3f;
            List<(NetworkConsumer lamp, float along)> row = consumers.Where(c => c.Node.Type == NetworkNodeType.Lamp && c.Node.Object.Type == FurnitureType.Lamppost).Select(c => (lamp: c, near: CityCurve.GetNearest(road.Points, c.Node.Position)))
                .Where(c => Mathf.Abs(c.near.distance - road.Reach) < beside).Select(c => (c.lamp, c.near.along)).OrderBy(c => c.along).ToList();
            if (row.Count < 2 || row[^1].along - row[0].along < beside) {
                return;
            }

            NetworkConsumer nearest = row.Select(r => r.lamp).OrderBy(_digger.GetDistance).First();
            _digger.ConnectAll(new[] { nearest });
            consumers.Remove(nearest);
            List<Vector2> middle = CityCurve.Cut(road.Points, row[0].along, row[^1].along);
            float place = StreetSection.GetPlace(road, NetworkKind.Lighting);
            // Рядом с уже проложенным кабелем, а не на нём
            List<Vector2> cable = new[] { 0f, -1f, 1f, -2f, 2f, -3f, -4f }.Select(shift => CityCurve.Shift(middle, place + shift)).OrderBy(_digger.GetCrowding).First();
            NetworkNode Joint(Vector2 place) => new() { Type = NetworkNodeType.Joint, Kind = NetworkKind.Lighting, Position = place };
            List<NetworkLink> added = new();
            NetworkNode previous = null;
            for (int i = 0; i < row.Count; i++) {
                float along = CityCurve.GetNearest(cable, row[i].lamp.Node.Position).along;
                NetworkNode joint = Joint(CityCurve.GetPoint(cable, along).point);
                if (previous != null) {
                    float from = CityCurve.GetNearest(cable, previous.Position).along;
                    if (along - from < 0.5f) {
                        continue;
                    }

                    added.Add(tree.Add(previous, joint, CityCurve.Cut(cable, from, along)));
                }

                added.Add(tree.Add(joint, row[i].lamp.Node, new List<Vector2> { joint.Position, row[i].lamp.Node.Position }));
                consumers.Remove(row[i].lamp);
                previous = joint;
            }

            _digger.Open(added);
        }

        // Своей будки нет: кабель приходит с края, за которым стоит ближайшая
        private void AddBorderIfDark(NetworkTree tree, List<NetworkConsumer> consumers) {
            if (consumers.Count > 0 && tree.Roots.Count == 0) {
                Vector2 from = GetMiddle(consumers);
                _digger.AddBorder(from, FindInCity(from, BuildingKind.Transformer, BuildingKind.TransformerKiosk) ?? _streets.ToTiles(_city.Center));
            }
        }

        private NetworkTree LayTelecom() => LayMains(NetworkKind.Telecom, GetDirectTelecom().Select(GetPlace).Concat(_cabinets.Select(c => c.node.Position)));

        // Дома с подъездами подключены к шкафам, а частные и магазины прямо к улице
        private List<NetworkConsumer> GetDirectTelecom() {
            HashSet<PlacedHouse> inGroups = _cabinets.SelectMany(c => c.houses).ToHashSet();
            return GetInlets(NetworkKind.Telecom).Where(h => !inGroups.Contains(h.Node.House)).ToList();
        }

        private void AddTelecom(NetworkTree main) {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Telecom);
            ConnectHouses(main, _cabinets.Select(c => _digger.CreateAround(c.node)).Concat(GetDirectTelecom()).ToList());
            Wells.AddTelecom(main);
            foreach ((NetworkNode node, List<PlacedHouse> group) in _cabinets) {
                Distribute(new NetworkTree(NetworkKind.Telecom), houses.Where(h => group.Contains(h.Node.House)).ToList(), new List<NetworkNode> { node }, null);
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

        private static Vector2 GetPlace(NetworkConsumer consumer) => consumer.Starts[0].cell;

        private static Vector2 GetMiddle(IEnumerable<NetworkConsumer> consumers) {
            List<Vector2> places = consumers.Select(GetPlace).ToList();
            return places.Aggregate(Vector2.zero, (sum, p) => sum + p) / places.Count;
        }

        // Ближайшая такая постройка в соседних клетках
        private Vector2? FindInCity(Vector2 from, params BuildingKind[] kinds) {
            return _city.Buildings.Where(b => kinds.Contains(b.Kind) && !_cityArea.Contains(Vector2Int.FloorToInt(b.Area.center))).Select(b => (Vector2?)_streets.ToTiles(b.Area.center)).OrderBy(p => (p.Value - from).sqrMagnitude).FirstOrDefault();
        }
    }
}
