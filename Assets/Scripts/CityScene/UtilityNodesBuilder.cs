using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Городские сети на поверхности: люки, решётки и всё, чем их перекрывают. Сами линии видно только в линзах
    public class UtilityNodesBuilder {
        // Между дорогой и полом домов
        private const int HatchOrder = -98;

        // Два люка тепловой камеры стоят рядом
        private const float ChamberGap = 1.05f;

        private readonly LevelGenerationConfig _config;
        private readonly DistrictPlan _plan;
        private readonly DistrictUtilities _utilities;
        private readonly Transform _root;
        private readonly ILookup<NetworkNode, NetworkKind> _outgoing;
        private readonly ILookup<FurniturePlan, NetworkNode> _objects;
        private readonly ILookup<PlacedHouse, NetworkNode> _houses;
        private int _grates;

        public UtilityNodesBuilder(LevelGenerationConfig config, DistrictPlan plan, DistrictUtilities utilities, Transform root) {
            _config = config;
            _plan = plan;
            _utilities = utilities;
            _root = root;
            _outgoing = plan.Networks.Lines.ToLookup(l => l.From, l => l.Kind);
            _objects = plan.Networks.Nodes.Where(n => n.Object != null && n.HasSwitch).ToLookup(n => n.Object);
            _houses = plan.Networks.Nodes.Where(n => n.House != null && n.HasSwitch && n.Type is NetworkNodeType.Transformer or NetworkNodeType.HeatPoint or NetworkNodeType.GasPoint).ToLookup(n => n.House);
        }

        public void AddHatches() {
            foreach (NetworkNode node in _plan.Networks.Nodes.Where(n => n.Type is NetworkNodeType.Manhole or NetworkNodeType.HeatChamber or NetworkNodeType.Hydrant)) {
                AddHatch(node);
            }

            foreach (NetworkNode node in _plan.Networks.Nodes.Where(n => n.Type == NetworkNodeType.DrainGrate)) {
                bool isSide = IsRoadAlongScreen(node.Position);
                SpriteRenderer grate = AddSprite(isSide ? _config.DrainGrateSide : _config.DrainGrate, node.Position, _root);
                // Чтобы ржавчина не повторялась на каждой
                grate.flipX = !isSide && _grates++ % 2 == 1;
            }
        }

        // Отдельно стоящая будка, шкаф газа или ларёк с током
        public void Connect(GridObject spawned, FurniturePlan item) {
            if (spawned.GetComponentInChildren<AutoLamp>(true) is { } lamp) {
                lamp.Connect(_utilities.Watch(item));
            }

            if (spawned.TryGetComponent(out SwitchPanel panel)) {
                InitPanel(panel, GetSwitches(_objects[item], item.Footprint), item.Footprint.position);
            }
        }

        // Шкаф в трансформаторной будке, теплообменник и насосы в тепловом пункте. В подвале дома — ввод тепла и ввод воды
        public void ConnectInside(GridObject spawned, FurniturePlan item, PlacedHouse house, Vector2Int position) {
            if (item.Type == FurnitureType.TelecomRack && spawned.TryGetComponent(out SwitchPanel panel)) {
                ConnectRack(panel, house, new RectInt(item.Footprint.position + position, item.Footprint.size));
                return;
            }

            if (item.Type is FurnitureType.HeatSubstation or FurnitureType.WaterMeterNode) {
                NetworkNode inlet = _utilities.GetInlet(house, item.Type == FurnitureType.HeatSubstation ? NetworkKind.Heat : NetworkKind.ColdWater);
                if (inlet != null) {
                    spawned.gameObject.AddComponent<HouseTap>().Init(GetSwitches(new[] { inlet }, new RectInt(item.Footprint.position + position, item.Footprint.size)));
                }

                return;
            }

            if (item.Type is not (FurnitureType.TransformerCabinet or FurnitureType.HeatExchanger or FurnitureType.PumpGroup)) {
                return;
            }

            List<IHouseSwitch> switches = GetSwitches(_houses[house], new RectInt(item.Footprint.position + position, item.Footprint.size));
            if (switches.Count > 0) {
                spawned.gameObject.AddComponent<HouseTap>().Init(switches);
            }
        }

        // Шкаф провайдера отключает интернет всего дома
        private void ConnectRack(SwitchPanel panel, PlacedHouse house, RectInt area) {
            NetworkNode inlet = _utilities.GetInlet(house, NetworkKind.Telecom);
            InitPanel(panel, inlet == null ? new List<IHouseSwitch>() : GetSwitches(new[] { inlet }, area), area.position);
        }

        // Узел ввода тепла в самом доме: width клеток стены от cell
        public void ConnectHeatNode(SwitchPanel panel, PlacedHouse house, Vector2Int cell, int width) {
            NetworkNode inlet = _utilities.GetInlet(house, NetworkKind.Heat);
            InitPanel(panel, inlet == null ? new List<IHouseSwitch>() : GetSwitches(new[] { inlet }, new RectInt(cell, new Vector2Int(width, 1))), cell);
        }

        private void AddHatch(NetworkNode node) {
            bool isChamber = node.Type == NetworkNodeType.HeatChamber;
            NetworkKind kind = isChamber ? NetworkKind.Heat : node.Type == NetworkNodeType.Hydrant ? NetworkKind.ColdWater : node.Kind;
            if (!_config.Hatches.TryGetValue(kind, out HatchSprites sprites)) {
                return;
            }

            Sprite sprite = sprites.OnLawn != null && !IsPaved(node.Position) ? sprites.OnLawn : sprites.OnRoad;
            SwitchPanel hatch = Object.Instantiate(isChamber ? _config.HeatChamber : _config.Manhole, node.Position, Quaternion.identity, _root);
            foreach (float x in isChamber ? new[] { -ChamberGap, ChamberGap } : new[] { 0f }) {
                AddSprite(sprite, node.Position + Vector2.right * x, hatch.transform);
            }

            Vector2Int cell = Vector2Int.RoundToInt(node.Position);
            InitPanel(hatch, node.HasSwitch ? GetSwitches(new[] { node }, new RectInt(cell, Vector2Int.one)) : new List<IHouseSwitch>(), cell);
        }

        // Где переключать нечего, там нечего и выбирать
        private static void InitPanel(SwitchPanel panel, List<IHouseSwitch> switches, Vector2Int cell) {
            if (switches.Count > 0) {
                panel.Init(cell, switches);
                return;
            }

            Collider2D area = panel.GetComponent<Collider2D>();
            // DestroyImmediate: коллайдер нельзя убрать раньше того, кому он нужен
            Object.DestroyImmediate(panel);
            Object.DestroyImmediate(area);
        }

        private List<IHouseSwitch> GetSwitches(IEnumerable<NetworkNode> nodes, RectInt area) {
            List<Vector2Int> places = GetPlacesAround(area);
            return nodes.SelectMany(n => GetKinds(n).Select(k => (IHouseSwitch)new UtilitySwitch(_utilities, n, k, area.position, places))).ToList();
        }

        // Отключают то, что уходит дальше. То, что только приходит в будку, отключают в другом месте
        private IEnumerable<NetworkKind> GetKinds(NetworkNode node) {
            List<NetworkKind> kinds = _outgoing[node].Distinct().Where(k => !k.IsDrain() && !IsPassingBy(node, k)).OrderBy(k => k).ToList();
            return kinds.Count > 0 || node.Kind.IsDrain() ? kinds : new[] { node.Kind };
        }

        private static bool IsPassingBy(NetworkNode node, NetworkKind kind) {
            return node.Type == NetworkNodeType.Transformer && kind == NetworkKind.MidVoltage || node.Type == NetworkNodeType.HeatPoint && kind == NetworkKind.ColdWater;
        }

        // Сначала перед предметом, потом сбоку и сзади. На люке можно стоять, он ничего не занимает
        private static List<Vector2Int> GetPlacesAround(RectInt area) {
            RectInt wide = new(area.position - Vector2Int.one, area.size + Vector2Int.one * 2);
            return wide.GetCells().Where(c => !area.Contains(c)).OrderBy(c => c.y >= area.yMin).ThenBy(c => (c - area.center).sqrMagnitude).ToList();
        }

        private SpriteRenderer AddSprite(Sprite sprite, Vector2 position, Transform parent) {
            SpriteRenderer view = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            view.transform.SetParent(parent, false);
            view.transform.position = Snap(position);
            view.sprite = sprite;
            view.sharedMaterial = _config.TileMaterial;
            view.sortingOrder = HatchOrder;
            return view;
        }

        private static Vector2 Snap(Vector2 position) {
            const float pixels = 32f;
            return new Vector2(Mathf.Round(position.x * pixels), Mathf.Round(position.y * pixels)) / pixels;
        }

        // Асфальт, плитка или протоптанная площадка: люк лежит вровень. На газоне у него бетонное кольцо
        private bool IsPaved(Vector2 point) {
            Vector2Int cell = Vector2Int.RoundToInt(point);
            if (_plan.ApronCells.Contains(cell) || _plan.Lots.Any(l => l.Contains(cell)) || _plan.Trails.Any(t => t.IsPaved && GetDistance(t.Points, point) <= t.HalfWidth)) {
                return true;
            }

            return _plan.Roads.Any(road => {
                float distance = GetDistance(road.Points, point), edge = road.Width / 2f;
                return distance <= edge || road.HasSidewalks && distance >= edge + road.Lawn && distance <= road.Reach;
            });
        }

        // Бордюр у решётки идёт вверх по экрану, а не поперёк
        private bool IsRoadAlongScreen(Vector2 point) {
            Vector2 direction = Vector2.right;
            float nearest = float.MaxValue;
            foreach (RoadLine road in _plan.Roads) {
                for (int i = 1; i < road.Points.Count; i++) {
                    float distance = GetDistance(road.Points[i - 1], road.Points[i], point);
                    if (distance < nearest) {
                        nearest = distance;
                        direction = road.Points[i] - road.Points[i - 1];
                    }
                }
            }

            return Mathf.Abs(direction.y) > Mathf.Abs(direction.x);
        }

        private static float GetDistance(List<Vector2> line, Vector2 point) {
            float nearest = float.MaxValue;
            for (int i = 1; i < line.Count; i++) {
                nearest = Mathf.Min(nearest, GetDistance(line[i - 1], line[i], point));
            }

            return nearest;
        }

        private static float GetDistance(Vector2 from, Vector2 to, Vector2 point) {
            Vector2 along = to - from;
            float part = Mathf.Clamp01(Vector2.Dot(point - from, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
            return (from + along * part - point).magnitude;
        }
    }
}
