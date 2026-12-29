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
        private readonly OverheadLinePlanner _lines;
        private readonly List<NetworkTree> _trees = new();
        private readonly List<NetworkNode> _transformers = new(), _heatPoints = new(), _gasPoints = new();
        private readonly List<(NetworkNode node, List<PlacedHouse> houses)> _cabinets = new();

        // Дома, которые греют воду сами
        private readonly Dictionary<PlacedHouse, NetworkNode> _ownHeat = new();
        private NetworkGround _ground;
        private NetworkDigger _digger;

        // Кого подключить не вышло и каким колодцам не нашлось места: для проверок
        public IReadOnlyList<NetworkNode> Lost => _digger.Lost;
        public NetworkWells Wells { get; private set; }

        public NetworkPlanner(DistrictPlan plan, CityPlan city, Vector2Int cell, NetworkBuildings buildings, IReadOnlyDictionary<CityStreet, RoadLine> roads, PowerLinePlanner wires) {
            _plan = plan;
            _city = city;
            _cityArea = CityCells.GetArea(cell);
            _buildings = buildings;
            _lines = new OverheadLinePlanner(plan);
            _streets = new StreetNetworks(plan, city, cell, roads);
            _wires = wires;
        }

        public void PlanAll() {
            AddHighVoltage();
            AddBuildings();
            NetworkTree poles = AddPoleLines();
            _ground = new NetworkGround(_plan);
            _digger = new NetworkDigger(_ground);
            Wells = new NetworkWells(_plan, _ground);
            AddStorm();
            // Под улицами у каждой сети своё место, во дворах остальные обходят уже проложенное
            List<NetworkConsumer> drains = GetInlets(NetworkKind.Sewer), taps = GetInlets(NetworkKind.ColdWater).Concat(_heatPoints.Select(p => CreatePointInlet(p, NetworkKind.ColdWater))).ToList();
            NetworkTree sewer = LayMains(NetworkKind.Sewer, drains.Select(GetPlace)), water = LayMains(NetworkKind.ColdWater, taps.Select(GetPlace)), gas = LayGas(), telecom = LayTelecom(), midVoltage = LayMidVoltage(poles);
            // Сначала широкое и то, что течёт само: кабелю проще обойти трубу, чем трубе кабель
            AddHeat();
            ConnectHouses(sewer, drains);
            Wells.AddSewer(sewer);
            ConnectHouses(water, taps);
            Wells.AddWater(water);
            FeedOwnHeat(water);
            AddGas(gas);
            AddMidVoltage(midVoltage);
            AddLowVoltage();
            AddLighting();
            AddTelecom(telecom);
            foreach (NetworkTree tree in _trees) {
                tree.Merge();
                _plan.Networks.Lines.AddRange(tree.GetLines());
            }

            foreach (NetworkNode node in _digger.Lost) {
                Debug.LogWarning($"No way for {node.Kind} to {node.Type} at {node.Position}");
            }

            _plan.Networks.Nodes.AddRange(_plan.Networks.Lines.SelectMany(l => new[] { l.From, l.To }).Distinct());
            new HydrantSigns(_plan).HangAll();
        }

        private void AddHighVoltage() {
            foreach (CityMain main in _city.Utilities.Mains.Where(m => m.Kind == NetworkKind.HighVoltage && m.IsOverhead)) {
                NetworkTree tree = _lines.AddHighVoltage(main.Points.Select(_streets.ToTiles).ToList());
                if (tree.Links.Count > 0) {
                    _trees.Add(tree);
                }
            }
        }

        private void AddBuildings() {
            _buildings.ReplaceLostBooths(_city, _cityArea);
            _heatPoints.AddRange(_buildings.HeatPoints.Select(h => CreatePoint(NetworkNodeType.HeatPoint, NetworkKind.Heat, h, null)));
            _transformers.AddRange(_buildings.Kiosks.Select(k => CreatePoint(NetworkNodeType.Transformer, NetworkKind.MidVoltage, null, k)));
            _gasPoints.AddRange(_buildings.GasCabinets.Select(c => CreatePoint(NetworkNodeType.GasPoint, NetworkKind.Gas, null, c)));
            _transformers.AddRange(_plan.Houses.Where(h => h.Plan.Scheme == HouseScheme.Transformer).Select(h => CreatePoint(NetworkNodeType.Transformer, NetworkKind.MidVoltage, h, null)));
            foreach ((FurniturePlan item, List<PlacedHouse> houses) in _buildings.AddTelecomCabinets()) {
                NetworkNode node = CreatePoint(NetworkNodeType.TelecomCabinet, NetworkKind.Telecom, null, item);
                node.HasSwitch = false;
                _cabinets.Add((node, houses));
            }
        }

        private static NetworkNode CreatePoint(NetworkNodeType type, NetworkKind kind, PlacedHouse house, FurniturePlan item) {
            // В тепловом пункте узел стоит на теплообменнике горячей воды, в будке на трансформаторе
            FurniturePlan device = house?.Plan.Furniture.Where(f => f.Type == FurnitureType.HeatExchanger || f.Type == FurnitureType.TransformerCabinet && f.View == 1).OrderBy(f => f.Position.x).FirstOrDefault();
            Vector2 center = device != null ? house.Position + device.Footprint.center : (house?.Area ?? item.Footprint).center;
            return new NetworkNode { Type = type, Kind = kind, House = house, Object = item, HasSwitch = true, Position = center - Vector2.one / 2f };
        }

        // Где нет тротуаров, 10 кВ идут по своим столбам. Город их не провёл, а киоск стоит — линия приходит к нему с края карты
        private NetworkTree AddPoleLines() {
            List<Vector2> kiosks = _transformers.Where(t => t.Object != null).Select(t => t.Position).ToList();
            List<StreetMain> mains = _streets.GetCityMains(NetworkKind.MidVoltage, true, kiosks);
            if (mains.Count == 0 && !_streets.HasCityMain(NetworkKind.MidVoltage)) {
                foreach (Vector2 kiosk in kiosks) {
                    if (StreetMain.FindStreet(_plan, kiosk) is { HasSidewalks: false } road && mains.All(m => m.Road != road) && CreateOwnLine(road, kiosk) is { } line) {
                        mains.Add(line);
                    }
                }
            }

            NetworkTree tree = _lines.AddMidVoltage(mains);
            foreach (NetworkNode kiosk in _transformers.Where(t => t.Object != null)) {
                if (!_lines.TryHangKiosk(tree, kiosk)) {
                    // Кабель приходит снизу, вводных изоляторов на крыше нет
                    kiosk.Object.View = 1;
                }
            }

            _lines.HangMidVoltage();
            return tree;
        }

        // От того края, который ближе к центру города, до киоска
        private StreetMain CreateOwnLine(RoadLine road, Vector2 kiosk) {
            const float shortest = 14f;
            List<Vector2> way = StreetMain.Cut(CityCurve.Shift(road.Points, StreetSection.GetPolePlace(road)), _plan.Area).OrderBy(p => CityCurve.GetNearest(p.Points, kiosk).distance).FirstOrDefault()?.Points;
            if (way == null) {
                return null;
            }

            Vector2 center = _streets.ToTiles(_city.Center);
            if ((way[^1] - center).sqrMagnitude < (way[0] - center).sqrMagnitude) {
                way.Reverse();
            }

            return new StreetMain { Road = road, Points = CityCurve.Cut(way, 0f, Mathf.Max(shortest, CityCurve.GetNearest(way, kiosk).along)), IsStartOutside = true, IsFedAtStart = true };
        }

        // Кабель под улицами с тротуарами, а дальше столбы: с них он и спускается под землю
        private NetworkTree LayMidVoltage(NetworkTree poles) {
            HashSet<NetworkNode> hung = poles.Nodes.ToHashSet();
            HashSet<RoadLine> withPoles = _streets.GetCityMains(NetworkKind.MidVoltage, true).Select(m => m.Road).ToHashSet();
            NetworkTree tree = LayMains(NetworkKind.MidVoltage, _transformers.Where(t => !hung.Contains(t)).Select(t => t.Position).Where(p => StreetMain.FindStreet(_plan, p) is { } road && !withPoles.Contains(road)));
            tree.Absorb(poles);
            _streets.FeedFromEdges(tree);
            _digger.JoinIslands(tree, _streets.ToTiles(_city.Center));
            return tree;
        }

        private void AddStorm() {
            const float shortest = 60f;
            List<StreetMain> mains = _streets.GetCityMains(NetworkKind.Storm);
            HashSet<RoadLine> covered = mains.Where(m => m.Road != null).Select(m => m.Road).ToHashSet();
            IEnumerable<RoadLine> streets = _plan.Roads.Where(r => r.IsStreet && r.HasSidewalks && !r.IsTrack && StreetMain.Cut(r.Points, _plan.Area).Sum(p => CityCurve.GetLength(p.Points)) > shortest);
            mains.AddRange(_streets.LayAlong(streets.Where(s => !covered.Contains(s)), NetworkKind.Storm, false, covered));
            NetworkTree tree = Connect(NetworkKind.Storm, mains);
            _digger.JoinIslands(tree, _streets.ToTiles(_city.Center));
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
            List<Vector2> consumers = places.ToList();
            List<StreetMain> mains = _streets.GetCityMains(kind, false, consumers);
            HashSet<RoadLine> covered = mains.Where(m => m.Road != null).Select(m => m.Road).ToHashSet();
            List<RoadLine> needed = consumers.Select(p => StreetMain.FindStreet(_plan, p)).Where(r => r != null && !covered.Contains(r)).Distinct().ToList();
            mains.AddRange(_streets.LayAlong(needed, kind, false, covered));
            NetworkTree tree = Connect(kind, mains);
            // Кабель 10 кВ ещё соединится со столбами
            if (kind != NetworkKind.MidVoltage) {
                _digger.JoinIslands(tree, _streets.ToTiles(_city.Center));
            }

            return tree;
        }

        private void AddHeat() {
            List<NetworkConsumer> houses = GetInlets(NetworkKind.Heat), hotHouses = GetInlets(NetworkKind.HotWater);
            List<PlacedHouse> own = hotHouses.Select(h => h.Node.House).Where(h => IsFarFromHeatPoint(h) && houses.Any(c => c.Node.House == h)).Distinct().ToList();
            own.ForEach(h => HeatOwnWater(houses.Find(c => c.Node.House == h), hotHouses.Where(c => c.Node.House == h)));
            hotHouses.RemoveAll(h => own.Contains(h.Node.House));
            NetworkTree main = null;
            bool hasCity = _streets.HasCityMain(NetworkKind.Heat);
            Vector2? neighbour = _heatPoints.Count == 0 && !hasCity && houses.Count + hotHouses.Count > 0 ? FindInCity(GetMiddle(houses.Concat(hotHouses)), BuildingKind.HeatPoint) : null;
            // Домам хватает одной трубы под ближайшей улицей, пока теплового пункта нет нигде
            bool isFromStreet = _heatPoints.Count == 0 && neighbour == null && houses.Count > 0;
            if (_heatPoints.Count > 0 || isFromStreet || hasCity) {
                main = LayMains(NetworkKind.Heat, _heatPoints.Count > 0 ? _heatPoints.Select(p => p.Position) : isFromStreet ? new[] { GetMiddle(houses) } : new Vector2[0]);
                _digger.Begin(main);
                _digger.ConnectAll(_heatPoints.Select(p => CreatePointInlet(p, NetworkKind.Heat)));
            }

            NetworkTree heat = isFromStreet ? main : new NetworkTree(NetworkKind.Heat);
            NetworkNode edge = Distribute(heat, houses, _heatPoints, neighbour);
            // Без теплового пункта горячая вода приходит оттуда же, откуда отопление: в том же канале под улицей
            NetworkTree hot = isFromStreet && hotHouses.Count > 0 ? LayHotWater(GetMiddle(houses)) : new NetworkTree(NetworkKind.HotWater);
            Distribute(hot, hotHouses, _heatPoints, neighbour ?? edge?.Position ?? main?.Roots.FirstOrDefault()?.Position);
            foreach (NetworkTree tree in new[] { main, heat }.Where(t => t != null).Distinct()) {
                tree.Prune(n => IsUsed(n) || n.Type == NetworkNodeType.Edge && hasCity);
                Wells.AddHeat(tree);
            }

            hot.Prune(IsUsed);
            Wells.ShareChambers(hot, new[] { main, heat }.Where(t => t != null));
        }

        // До ближайшего теплового пункта слишком далеко: воду такой дом греет сам, в своём узле ввода тепла
        private bool IsFarFromHeatPoint(PlacedHouse house) {
            const float reach = 380f * CityCells.TilesPerMeter;
            return _heatPoints.Count == 0 && !_city.Buildings.Any(b => b.Kind == BuildingKind.HeatPoint && Vector2.Distance(_streets.ToTiles(b.Area.center), house.Area.center) < reach);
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

        private NetworkTree LayHotWater(Vector2 middle) {
            if (!_streets.HasCityMain(NetworkKind.Heat)) {
                return LayMains(NetworkKind.HotWater, new[] { middle });
            }

            NetworkTree tree = Connect(NetworkKind.HotWater, _streets.GetCityMains(NetworkKind.Heat, false, new[] { middle }, NetworkKind.HotWater));
            _digger.JoinIslands(tree, _streets.ToTiles(_city.Center));
            return tree;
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
            foreach (NetworkNode point in points) {
                // У теплового пункта последний ввод каждой сети — выход к домам
                if (point.House?.Plan.Inlets.FindLast(i => i.Kind == tree.Kind) is { } outlet) {
                    _digger.AddOutlet(point, outlet);
                } else {
                    _digger.AddOrigin(point);
                }
            }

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
            bool hasStreet = _streets.HasCityMain(NetworkKind.Gas) || GetPrivatePlaces(houses).Count > 0;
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

            bool hasCity = _streets.HasCityMain(NetworkKind.Gas);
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

        private void AddMidVoltage(NetworkTree tree) {
            bool hasCity = _streets.HasCityMain(NetworkKind.MidVoltage);
            HashSet<NetworkNode> fed = tree.Nodes.ToHashSet();
            _digger.Begin(tree);
            foreach (NetworkNode pole in tree.Nodes.Where(n => n.Type == NetworkNodeType.Pole).ToList()) {
                _digger.AddPlace(pole);
            }

            _digger.ConnectAll(_transformers.Where(t => !fed.Contains(t)).Select(t => CreatePointInlet(t, NetworkKind.MidVoltage)));
            tree.Prune(n => IsUsed(n) || n.Type == NetworkNodeType.Edge && hasCity);
        }

        // Частные дома висят на столбах, остальным кабель от будки. Сами столбы питаются от будки или киоска, если те рядом
        private void AddLowVoltage() {
            const float maxCable = 170f, branch = 30f;
            NetworkTree tree = _wires.Network;
            _trees.Add(tree);
            // От своей будки все улицы питает одна воздушная линия, а без неё каждая приходит со своего края
            _wires.JoinLines(line => _transformers.Count == 0 && line.Any(n => n.Type == NetworkNodeType.Edge));
            _wires.RemoveLonePoles();
            List<NetworkConsumer> consumers = GetInlets(NetworkKind.LowVoltage);
            consumers.AddRange(_plan.Pavilions.Where(p => p.Type is FurnitureType.Kiosk or FurnitureType.KioskModern).Select(p => CreateThing(p, NetworkKind.LowVoltage)));
            _digger.Begin(tree);
            _transformers.ForEach(_digger.AddOrigin);
            List<HashSet<NetworkNode>> lines = tree.GetComponents().Where(l => l.Any(n => n.Type == NetworkNodeType.Pole)).OrderBy(GetToTransformer).ToList();
            bool hasFeeder = false;
            List<HashSet<NetworkNode>> dark = new();
            foreach (HashSet<NetworkNode> line in lines) {
                NetworkConsumer nearest = _transformers.Count == 0 ? null : line.Where(n => n.Type == NetworkNodeType.Pole).Select(_digger.CreateAround).OrderBy(_digger.GetDistance).First();
                NetworkNode edge = line.FirstOrDefault(n => n.Type == NetworkNodeType.Edge);
                if (nearest != null && (edge == null || _digger.GetDistance(nearest) < (hasFeeder ? branch : maxCable))) {
                    _digger.ConnectAll(new[] { nearest });
                    hasFeeder = true;
                } else if (edge != null) {
                    edge.IsSource = true;
                    tree.Roots.Add(edge);
                } else {
                    dark.Add(line);
                    continue;
                }

                AddPoles(line);
            }

            // До края карты линия не доходит: на её столб поднимается кабель из-под земли
            foreach (HashSet<NetworkNode> line in dark) {
                List<NetworkConsumer> poles = line.Where(n => n.Type == NetworkNodeType.Pole).Select(_digger.CreateAround).ToList();
                AddBorderIfDark(tree, poles);
                _digger.ConnectAll(new[] { poles.OrderBy(_digger.GetDistance).First() });
                AddPoles(line);
            }

            AddBorderIfDark(tree, consumers);
            _digger.ConnectAll(consumers);

            void AddPoles(HashSet<NetworkNode> line) {
                foreach (NetworkNode pole in line.Where(n => n.Type == NetworkNodeType.Pole)) {
                    _digger.AddPlace(pole);
                }
            }

            float GetToTransformer(HashSet<NetworkNode> line) => _transformers.Count == 0 ? 0f : line.Where(n => n.Type == NetworkNodeType.Pole).Min(n => _transformers.Min(t => Vector2.Distance(t.Position, n.Position)));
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
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks)) {
                AddLampLine(tree, road, consumers);
            }

            AddBorderIfDark(tree, consumers);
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

            float place = StreetSection.GetPlace(road, NetworkKind.Lighting), first = row[0].along, last = row[^1].along;
            // Своей будки нет: кабель приходит вдоль этой же улицы с ближнего края
            float? start = _transformers.Count > 0 ? null : FindExit(road, place, first, -1), end = _transformers.Count > 0 ? null : FindExit(road, place, last, 1);
            if (start != null && (end == null || first - start <= end - last)) {
                (first, end) = (start.Value, null);
            } else if (end != null) {
                (last, start) = (end.Value, null);
            }

            List<Vector2> middle = CityCurve.Cut(road.Points, first, last);
            // Рядом с уже проложенным кабелем, а не на нём
            List<Vector2> cable = new[] { 0f, -1f, 1f, -2f, 2f, -3f, -4f }.Select(shift => CityCurve.Shift(middle, place + shift)).OrderBy(_digger.GetCrowding).First();
            if (!_digger.IsClear(cable)) {
                return;
            }

            NetworkNode edge = null;
            if (start != null || end != null) {
                edge = new NetworkNode { Type = NetworkNodeType.Edge, Kind = NetworkKind.Lighting, Position = start != null ? cable[0] : cable[^1], IsSource = true };
                tree.Roots.Add(edge);
            } else {
                AddBorderIfDark(tree, consumers);
                NetworkConsumer nearest = row.Select(r => r.lamp).OrderBy(_digger.GetDistance).FirstOrDefault(_digger.TryConnect);
                if (nearest == null) {
                    return;
                }

                consumers.Remove(nearest);
            }

            NetworkNode Joint(Vector2 place) => new() { Type = NetworkNodeType.Joint, Kind = NetworkKind.Lighting, Position = place };
            List<NetworkLink> added = new();
            NetworkNode previous = start != null ? edge : null;
            for (int i = 0; i < row.Count; i++) {
                float along = CityCurve.GetNearest(cable, row[i].lamp.Node.Position).along;
                NetworkNode joint = Joint(CityCurve.GetPoint(cable, along).point);
                // Фонарь на самом краю карты подключён прямо к началу кабеля
                if (edge != null && (edge.Position - joint.Position).magnitude < 0.5f) {
                    joint = edge;
                }

                if (previous != null && previous != joint) {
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

            if (end != null && previous != edge) {
                added.Add(tree.Add(previous, edge, CityCurve.Cut(cable, CityCurve.GetNearest(cable, previous.Position).along, CityCurve.GetLength(cable))));
            }

            _digger.Open(added);
        }

        // Где полоса улицы доходит до края карты. null — улица кончается раньше
        private float? FindExit(RoadLine road, float place, float from, int step) {
            const float margin = 1f;
            float length = CityCurve.GetLength(road.Points);
            for (float along = from; along >= 0f && along <= length; along += step) {
                (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
                Vector2 cell = point + Vector2.Perpendicular(direction) * place;
                if (cell.x < margin || cell.y < margin || cell.x > _plan.Area.xMax - 1 - margin || cell.y > _plan.Area.yMax - 1 - margin) {
                    return along;
                }
            }

            return null;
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
