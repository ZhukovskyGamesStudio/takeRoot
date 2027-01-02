using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.Services;
using Survival;
using UniRx;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace LevelGeneration {
    // Заменяет нарисованный город сгенерированным районом. Работает до построения карты проходимости,
    // поэтому остальная игра не отличает такой уровень от обычного
    public class DistrictBuilder : IBuiltDistrict {
        private const int HouseFloorOrder = -95, ThresholdOrder = -94, RoadOrder = -99, TuftsOrder = -100, GrassOrder = -101;
        private const float WallpaperShift = 0.1f, WallpaperEdgeShift = 0.002f, ApronShift = 0.12f, BalconyShift = 12f / 32f, DarkWindows = 0.35f;

        // У домов выше пяти этажей плиты электрические
        private const int MaxWithGas = 5;

        // Поселенцев каждой расы в начале
        private const int StartGroup = 3;
        private const int PowerLineOrder = 1, PowerLineThickness = 3;
        private static readonly Color PowerLineColor = new(0.13f, 0.13f, 0.15f);
        private static readonly Color HookColor = new(0.23f, 0.23f, 0.24f), InsulatorColor = new(0.76f, 0.77f, 0.74f);
        private static readonly Color DarkGlass = new(0.13f, 0.16f, 0.2f);

        // Тёплая лампочка без абажура: заметно слабее дневного света из окна
        private static readonly Color CeilingLampColor = new(0.55f, 0.49f, 0.4f);
        private const float CeilingLampRadius = 7f;

        // Голая лампа накаливания. Другого света в подвале нет, поэтому она теплее комнатной и бьёт дальше
        private static readonly Color BasementLampColor = new(0.48f, 0.37f, 0.25f);
        private const float BasementLampRadius = 7.5f;

        // Середина розетки ниже середины клетки
        private const float SocketShift = 0.22f;

        private readonly LevelGenerationConfig _config;
        private List<FenceSprites> _fences;

        // Стены домов: на карту они попадают клетками, без объектов
        public HashSet<Vector2Int> Walls { get; } = new();

        // Проводка домов по этажам и провода на улице
        public List<HouseWires> Wires { get; } = new();
        public IReadOnlyList<StreetLine> PowerLines => _plan.PowerLines;

        // Водопровод домов по этажам
        public List<HousePipes> Pipes { get; } = new();
        public IReadOnlyList<StreetLine> WaterLines => _plan.WaterLines;

        // Отопление, стоки, газ и связь домов по этажам
        public List<HouseNetworkStorey> Networks { get; } = new();

        // Сети улицы и всё, что от них зависит
        public DistrictUtilities Utilities { get; }

        // Всё построенное и материал, которым оно нарисовано: погода одевает уличное в снег
        public Transform Root => _root;
        public Material TileMaterial => _config.TileMaterial;
        public List<Renderer> Grass { get; } = new();

        public DistrictPlan Plan => _plan;

        // Всё построенное, что живёт в сети
        public CityItems Items { get; private set; }

        // Где стоят поселенцы в начале партии
        public Survival.StartPlaces Start { get; private set; }

        // null, если проводки в доме нет
        public HouseElectricity GetPower(PlacedHouse house) => _powers.GetValueOrDefault(house);

        private readonly DistrictPlan _plan;
        private readonly LootConfig _loot;
        private readonly DoorPlanner _doors;
        private readonly Dictionary<PlacedHouse, HouseElectricity> _powers = new();
        private readonly Dictionary<PlacedHouse, HousePlumbing> _waters = new();
        private readonly Dictionary<PlacedHouse, HouseTelecom> _telecoms = new();
        private readonly Dictionary<PlacedHouse, WallDecor> _meters = new();
        private readonly Dictionary<PlacedHouse, Roof> _roofs = new();
        private readonly List<PoleSilhouette> _poles = new();
        // Рисунков изгороди по одному на каждое соседство, и таких наборов несколько

        private HashSet<Vector2Int> _bushes, _flowers;
        private readonly RoadPainter _roadPainter;
        private readonly GrassPainter _grassPainter;
        private readonly Dictionary<TilemapType, Tilemap> _tilemaps;
        private readonly Transform _grid;
        private readonly Transform _root;
        private readonly Tilemap _houseFloors, _thresholds, _wallpapers, _wallpaperEdges, _aprons;
        private readonly WallpaperPlanner _wallpaperPlanner = new();
        private readonly YardBuilder _yards;
        private readonly StairwellBuilder _stairwells;
        private readonly UtilityNodesBuilder _nodes;

        public DistrictBuilder(LevelGenerationConfig config, LootConfig loot, PreparedDistrict district) {
            _config = config;
            _loot = loot;
            _plan = district.Plan;
            _doors = new DoorPlanner(loot, _plan);
            _roadPainter = district.Roads;
            _grassPainter = district.Grass;
            _tilemaps = Object.FindObjectsByType<TilemapTypeData>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(t => t.IsMain)
                .ToDictionary(t => t.Type, t => t.Tilemap != null ? t.Tilemap : t.GetComponent<Tilemap>());
            _grid = _tilemaps[TilemapType.Grass].transform.parent;
            _root = new GameObject("District").transform;
            _houseFloors = CreateTilemap("HouseFloors", TilemapType.Floor);
            _houseFloors.GetComponent<TilemapRenderer>().sortingOrder = HouseFloorOrder;
            _thresholds = CreateTilemap("Thresholds", TilemapType.Floor);
            _thresholds.GetComponent<TilemapRenderer>().sortingOrder = ThresholdOrder;
            _wallpapers = CreateWallCover("Wallpapers", WallpaperShift);
            _wallpaperEdges = CreateWallCover("WallpaperEdges", WallpaperShift + WallpaperEdgeShift);
            _aprons = CreateWallCover("Aprons", ApronShift);
            _yards = new YardBuilder(config, _root);
            _stairwells = new StairwellBuilder(config, _root);
            Utilities = new DistrictUtilities(_plan.Networks);
            _nodes = new UtilityNodesBuilder(config, _plan, Utilities, _root);
        }

        public void Build() {
            ClearCity();
            DrawGround();
            if (Storeys.HasBasements) {
                DrawSoil();
            }

            foreach (PlacedHouse house in _plan.Houses) {
                DrawHouse(house);
            }

            foreach (FencePlan fence in _plan.Fences) {
                _yards.AddFence(fence, GetFence(fence.Owner));
            }

            foreach (FurniturePlan item in _plan.Objects) {
                GridObject spawned = Spawn(item, Vector2Int.zero);
                _nodes.Connect(spawned, item);
                if (item.Type is FurnitureType.MidVoltagePole or FurnitureType.HighVoltageTower) {
                    _poles.Add(new PoleSilhouette(item, spawned.GetComponentInChildren<SpriteRenderer>()));
                }
            }

            _nodes.AddHatches();

            DrawPowerLines();
            MoveCreatures();
            Items = new CityItems(_root);
        }

        // Провода висят выше крыш и деревьев, но под туманом
        private void DrawPowerLines() {
            PixelLine lines = new();
            foreach (StreetLine line in _plan.PowerLines.Where(l => !l.IsUnderground)) {
                if (line.House == null) {
                    lines.IsHidden = PoleSilhouette.GetHidden(_poles, line);
                    lines.Add(line.From, line.To, line.Sag, PowerLineColor, PowerLineThickness, 0f, line.Part);
                } else if (_meters.TryGetValue(line.House, out WallDecor meter)) {
                    float edge = GetHouseEdge(line);
                    CreateDrop(line, 0f, edge);
                    meter.Line = CreateDrop(line, edge, 1f, true);
                } else {
                    // Улица за домом: счётчика не видно, и без крыши провод обрывался бы в воздухе
                    _roofs[line.House].Line = CreateDrop(line, 0f, 1f);
                }
            }

            lines.Create("PowerLines", _root, _config.TileMaterial, PowerLineOrder);
        }

        private Mesh CreateDrop(StreetLine line, float start, float end, bool hasHook = false) {
            PixelLine drop = new() { IsHidden = PoleSilhouette.GetHidden(_poles, line) };
            drop.Add(line.From, line.To, line.Sag, PowerLineColor, PowerLineThickness, start, end);
            if (hasHook && line.Meter is { } meter) {
                // Крюк с изолятором на фасаде, от него кабель по стене к трубе над счётчиком
                const float pixel = 1f / 32f;
                const int plate = 11, insulator = 7;
                drop.Add(line.To, meter, 0f, PowerLineColor, PowerLineThickness);
                drop.Add(line.To + new Vector2(-4f, -4f) * pixel, line.To + new Vector2(-4f, -4f) * pixel, 0f, HookColor, plate);
                drop.Add(line.To + new Vector2(-2f, -2f) * pixel, line.To + new Vector2(-2f, -2f) * pixel, 0f, InsulatorColor, insulator);
                drop.Add(line.To, line.To, 0f, PowerLineColor, PowerLineThickness);
            }

            MeshRenderer renderer = drop.Create("PowerLine", _root, _config.TileMaterial, PowerLineOrder);
            foreach (HouseWires wires in Wires.Where(w => w.Position == line.House.Position)) {
                wires.IsFromPole = true;
            }

            return renderer.GetComponent<MeshFilter>().sharedMesh;
        }

        // С какой доли длины провод висит уже над домом
        private static float GetHouseEdge(StreetLine line) {
            const int steps = 200;
            int step = steps;
            while (step > 0 && line.House.Area.Contains(Vector2Int.RoundToInt(line.GetPoint((step - 1) / (float)steps)))) {
                step--;
            }

            return step / (float)steps;
        }

        private void ClearCity() {
            // DestroyImmediate: карта проходимости строится в этом же кадре
            foreach (GridObject cityObject in Object.FindObjectsByType<GridObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                if (cityObject != null && cityObject.GetComponentInParent<Tilemap>(true) == null) {
                    Object.DestroyImmediate(cityObject.gameObject);
                }
            }

            foreach (Tilemap tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                // Клетки сцены держат по объекту, и тайлмап удаляет их с начала списка, каждый раз сдвигая десятки тысяч остальных
                for (int i = tilemap.transform.childCount - 1; i >= 0; i--) {
                    Object.DestroyImmediate(tilemap.transform.GetChild(i).gameObject);
                }

                tilemap.ClearAllTiles();
            }

            // Трава остаётся и под домами: сквозь тонкий зазор между полом и стеной иначе видно пустоту
            foreach (TilemapUnderCleaner cleaner in Object.FindObjectsByType<TilemapUnderCleaner>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                Object.DestroyImmediate(cleaner);
            }
        }

        private void DrawGround() {
            GroundTiler tiler = new(_config);
            foreach (SpriteRenderer grass in tiler.DrawGrass(_root, _grassPainter, _plan.Area)) {
                grass.sharedMaterial = _config.TileMaterial;
                grass.sortingOrder = GrassOrder;
                Grass.Add(grass);
            }

            // Травинки ниже дорог: бордюр и вытоптанная земля их закрывают
            Tilemap tufts = CreateTilemap("GrassTufts", TilemapType.Grass);
            tufts.GetComponent<TilemapRenderer>().sortingOrder = TuftsOrder;
            tiler.ScatterTufts(tufts, _grassPainter.Tufts);
            Grass.Add(tufts.GetComponent<TilemapRenderer>());
            _grassPainter.Clear();
            // За краем загруженных улиц ходить негде
            foreach (RectInt land in _plan.GetLand()) {
                AddWalkable("Ground", land);
            }

            Tilemap roads = CreateTilemap("Roads", TilemapType.Floor);
            roads.GetComponent<TilemapRenderer>().sortingOrder = RoadOrder;
            _roadPainter.Paint(roads);
        }

        // Подвалы стоят в сплошном грунте, он продолжается и за краем карты. Сверху запас мал: там уже улица
        private void DrawSoil() {
            const int beyond = 80, above = Storeys.Height + 2;
            RectInt ground = _plan.Area;
            int bottom = ground.yMin - Storeys.MapOffset;
            SoilMesh.Create("Soil", new RectInt(ground.xMin - beyond, bottom - beyond, ground.width + 2 * beyond, ground.height + beyond + above), _config, GrassOrder, _root);
        }

        // Подвал ниже нуля
        private static Vector2Int GetPosition(PlacedHouse house, int storey) => house.Position + Vector2Int.up * (storey * Storeys.MapOffset);

        // У каждой квартиры свои хозяева. Общее, фасад и крыша — как у всего дома
        // У соседей заборы разные, даже если дома одного стиля
        private FenceSprites GetFence(PlacedHouse house) {
            if (!house.Plan.IsPrivate) {
                return GetStyle(house).Fence;
            }

            _fences ??= _config.Styles.Select(s => s.Fence).GroupBy(f => f.Post).Select(g => g.First()).ToList();
            return _fences[house.FenceNumber % _fences.Count];
        }

        private HouseStyle GetStyle(PlacedHouse house, HousePlan plan, RoomPlan room) => plan.IsBasement ? GetBasementStyle(house) : GetStyle(house, room);

        private HouseStyle GetBasementStyle(PlacedHouse house) {
            HouseStyle style = house.Plan.IsPrivate ? _config.Cellar : _config.Basement;
            return style != null ? style : GetStyle(house);
        }

        private HouseStyle GetStyle(PlacedHouse house, RoomPlan room) {
            return room is { IsInShop: true } ? _config.ShopBuilding : room == null || room.Flat == 0 ? GetStyle(house) : _config.Styles[room.Style % _config.Styles.Count];
        }

        private static RoomPlan FindRoomNear(HousePlan plan, Vector2Int cell) {
            return plan.GetRoom(cell) ?? plan.GetRoom(cell + Vector2Int.down) ?? plan.GetRoom(cell + Vector2Int.up) ?? plan.GetRoom(cell + Vector2Int.left) ?? plan.GetRoom(cell + Vector2Int.right);
        }

        private HouseStyle GetStyle(PlacedHouse house) => house.Plan.IsSupermarket ? _config.SupermarketBuilding : house.Plan.IsShop ? _config.ShopBuilding : house.Plan.IsSchool ? _config.SchoolBuilding : house.Plan.IsPublic ? _config.KindergartenBuilding : house.Plan.IsSheds ? _config.ShedBuildings[house.StyleNumber % _config.ShedBuildings.Count] : house.Plan.IsUtility ? _config.UtilityBuilding : house.Plan.IsLowRise ? _config.LowRiseHouses[house.StyleNumber % _config.LowRiseHouses.Count] : house.Plan.IsApartments ? GetApartmentsStyle(house) : _config.Styles[house.StyleNumber % _config.Styles.Count];

        private HouseStyle GetApartmentsStyle(PlacedHouse house) {
            List<HouseStyle> styles = house.Plan.IsTall ? _config.TallHouses : _config.ApartmentHouses;
            return styles[house.StyleNumber % styles.Count];
        }

        private void DrawHouse(PlacedHouse house) {
            HouseStyle style = GetStyle(house);
            StairwellKind stairwell = StairwellBuilder.GetKind(house.Plan, style.Age);
            FloorPlanner.Plan(house, style.Age, new FloorMatcher(house.Plan, _config.Colors, r => _wallpaperPlanner.Get(house, r, GetStyle(house, r)), r => _wallpaperPlanner.GetApron(house, r, GetStyle(house, r)), r => GetStyle(house, r)));
            DrawStorey(house.Plan, house, 0);
            _yards.SetOnGround(house, _plan.GetApronDepth(house) > 0);
            foreach (PassagePlan entrance in house.Plan.Passages.Where(p => p.IsEntrance)) {
                int built = _root.childCount;
                _yards.AddPorch(house, entrance, style, null);
                ConnectPorchLamps(house, built);
            }

            List<Roof> roofs = _yards.AddRoofs(house, style);
            _roofs[house] = roofs[0];
            List<HousePlan> storeys = house.Plan.AllStoreys.ToList();
            for (int i = 1; i < storeys.Count; i++) {
                Vector2Int position = GetPosition(house, i);
                List<WallDecor> decors = DrawStorey(storeys[i], house, i);
                List<Balcony> balconies = storeys[i].Balconies.Select(b => AddBalcony(b, position, style)).ToList();
                AddWalkable("UpperGround", new RectInt(position, house.Plan.Size));
                foreach (StairsPlan flight in storeys[i - 1].Stairs) {
                    Vector2Int below = GetPosition(house, i - 1);
                    if (!flight.IsDouble) {
                        AddStairs(flight, below, _config.Stairs, _config.StairsOpening);
                    }
                }

                ShowUpperFacade(roofs[0], i, storeys.Count - 1 - i, decors, balconies, style);
            }

            Roof last = roofs[0];
            for (int i = 1; i < storeys.Count; i++) {
                Roof roof = _yards.AddUpperRoof(roofs[0], i, storeys.Count - 1);
                foreach (StairsPlan flight in storeys[i - 1].Stairs.Where(f => f.IsDouble)) {
                    _stairwells.Add(flight, house.Position, GetPosition(house, i - 1), storeys[i - 1], storeys[i], stairwell, stairwell, last, roof);
                }

                last = roof;
            }

            if (house.Plan.Basement != null) {
                DrawBasement(house, house.Plan.Basement, stairwell, roofs[0]);
            }
        }

        // После первого этажа: ток, вода и связь приходят в дом там
        private void DrawBasement(PlacedHouse house, HousePlan plan, StairwellKind stairwell, Roof roof) {
            const int coverOrder = 900;
            Vector2Int position = GetPosition(house, Storeys.Basement);
            DrawStorey(plan, house, Storeys.Basement);
            BasementPipesView.Create(plan, position, _root, _config);
            // Подвал бывает меньше дома, а по грунту не ходят
            foreach (RectInt part in plan.Rooms.Select(r => r.Bounds).Concat(plan.Passages.Select(p => p.Area))) {
                AddWalkable("BasementFloor", new RectInt(part.position + position, part.size));
            }

            foreach (StairsPlan flight in plan.Stairs) {
                if (flight.IsDouble) {
                    _stairwells.Add(flight, house.Position, position, plan, house.Plan, StairwellKind.Basement, stairwell, null, roof);
                } else {
                    AddStairs(flight, position, _config.CellarLadder, _config.CellarHatch);
                }
            }

            Vector2Int min = plan.Walls.Aggregate(Vector2Int.Min), max = plan.Walls.Aggregate(Vector2Int.Max) + Vector2Int.one;
            RectInt area = new(min + position, max - min + Vector2Int.up * Storeys.Height);
            MeshRenderer soil = SoilMesh.Create("BasementCover", area, _config, coverOrder, _root);
            soil.gameObject.AddComponent<BasementCover>().Init(area, plan.Rooms.Select(r => new RectInt(r.Bounds.position + position, r.Bounds.size)), plan.Stairs.Select(s => s.Foot + position));
        }

        // Клетки карты, по которым можно ходить, одним объектом на всю землю или этаж
        private void AddWalkable(string name, RectInt area) {
            GridObject ground = new GameObject(name).AddComponent<GridObject>();
            ground.transform.SetParent(_root, false);
            ground.transform.position = new Vector3(area.x, area.y);
            ground.MultiplyGridOffset = area.size - Vector2Int.one;
        }

        private Balcony AddBalcony(BalconyPlan plan, Vector2Int position, HouseStyle style) {
            AddWalkable("BalconyFloor", new RectInt(plan.Floor.position + position, plan.Floor.size));
            Vector2Int place = plan.Position + position;
            List<Balcony> views = style.Balconies.Count > 0 ? style.Balconies : _config.Balconies;
            Balcony balcony = Object.Instantiate(views[plan.View % views.Count], new Vector3(place.x, place.y), Quaternion.identity, _root);
            // Дверь с наличником целиком внутри перил
            foreach (SpriteRenderer renderer in balcony.GetComponentsInChildren<SpriteRenderer>(true)) {
                renderer.transform.position += Vector3.right * (plan.IsDoorOnRight ? BalconyShift : -BalconyShift);
            }

            return balcony;
        }

        private void AddStairs(StairsPlan plan, Vector2Int position, GridObject prefab, GridObject opening) {
            // Пока рисунка нет, по лестнице всё равно можно ходить
            GameObject flight = prefab != null ? SpawnStairs(prefab, plan, position).gameObject : new GameObject("Stairs");
            flight.transform.SetParent(_root, true);
            Stairs stairs = flight.AddComponent<Stairs>();
            Vector2Int up = Vector2Int.up * Storeys.MapOffset;
            stairs.Init(plan.Foot + position, plan.Top + position + up);
            if (opening != null) {
                SpawnStairs(opening, plan, position + up);
            }
        }

        private GridObject SpawnStairs(GridObject prefab, StairsPlan plan, Vector2Int offset) {
            Vector2Int position = plan.Area.position + offset;
            GridObject spawned = Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root);
            spawned.SetFootprint(new RectInt(Vector2Int.zero, plan.Area.size));
            if (!plan.IsRisingRight) {
                FurnitureView.Mirror(spawned, plan.Area.width);
            }

            return spawned;
        }

        // Переднюю стену верхнего этажа видно с улицы: её рисунок повторяется над предыдущим и пропадает вместе с крышей
        private void ShowUpperFacade(Roof roof, int storey, int storeysAbove, List<WallDecor> decors, List<Balcony> balconies, HouseStyle style) {
            Vector3 shift = -(Vector3)Storeys.GetViewShift(storey);
            int wallY = roof.House.yMin + storey * Storeys.MapOffset;
            // Этаж выше закрывает верх стены под ним
            int below = storeysAbove * Roof.OrdersPerStorey;
            foreach ((Tilemap tilemap, int order) in new[] { (_tilemaps[TilemapType.Other], Roof.WallOrder), (_wallpapers, Roof.WallpaperOrder) }) {
                for (int x = roof.House.xMin; x < roof.House.xMax; x++) {
                    Vector3Int cell = new(x, wallY);
                    if (tilemap.HasTile(cell)) {
                        roof.AddPart(tilemap.GetSprite(cell), tilemap.GetCellCenterWorld(cell) + shift, order - below, Color.white, storey);
                    }
                }
            }

            Sprite pane = _config.StreetWindow.GetComponentInChildren<SpriteMask>(true).sprite;
            foreach (WallDecor decor in decors.Where(d => Mathf.RoundToInt(d.transform.position.y) == wallY)) {
                // За стеклом темно: комнату за ним с улицы не видно, только шторы. У каждой квартиры они свои
                Random random = new(Mathf.RoundToInt(decor.transform.position.x) * 7919 ^ storey * 104729 ^ roof.House.yMin);
                bool isWindow = false;
                foreach (SpriteMask glass in decor.GetComponentsInChildren<SpriteMask>(true)) {
                    // У балконной двери стёкла другие
                    isWindow = glass.sprite == pane;
                    bool isDark = !isWindow || random.Chance(DarkWindows);
                    roof.AddPart(isDark ? glass.sprite : random.Pick(_config.BehindWindows), glass.transform.position + shift, Roof.GlassOrder - below, isDark ? DarkGlass : Color.white, storey);
                }

                bool isOld = isWindow && random.Chance(style.OldWindows);

                foreach (SpriteRenderer renderer in decor.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r != decor.Glow)) {
                    roof.AddPart(isOld ? _config.OldWindow : renderer.sprite, renderer.transform.position + shift, Roof.WindowOrder - below, Color.white, storey, renderer.flipX);
                }
            }

            if (style.IsWeathered) {
                AddDrips(roof, storey, storeysAbove == 0, wallY, decors, pane, shift, Roof.GlassOrder - below);
                if (storey == 1 && storeysAbove < MaxWithGas) {
                    AddGasPipe(roof, wallY, shift, Roof.WindowOrder - below);
                }
            }

            AddConditioners(roof, storey, Roof.RailingOrder - below, decors.Where(d => Mathf.RoundToInt(d.transform.position.y) == wallY).ToList(), balconies, shift);

            foreach (Balcony balcony in balconies) {
                foreach (SpriteRenderer renderer in balcony.GetComponentsInChildren<SpriteRenderer>(true)) {
                    int order = renderer == balcony.Back ? Roof.BalconyOrder : Roof.RailingOrder;
                    roof.AddPart(renderer.sprite, renderer.transform.position + shift, order - below, Color.white, storey);
                }
            }
        }

        // Под отливами и под парапетом некрашеная стена темнеет, но не везде
        private void AddDrips(Roof roof, int storey, bool isLast, float wallY, List<WallDecor> decors, Sprite pane, Vector3 shift, int order) {
            const float chance = 0.4f, sill = 1.15f, underRoof = 5.1f;
            const int step = 9;
            Random random = GetStoreyRandom(roof, storey);
            foreach (WallDecor window in decors.Where(d => Mathf.RoundToInt(d.transform.position.y) == Mathf.RoundToInt(wallY))) {
                SpriteMask glass = window.GetComponentInChildren<SpriteMask>(true);
                if (glass != null && glass.sprite == pane && random.Chance(chance)) {
                    roof.AddPart(random.Pick(_config.WindowDrips), new Vector3(glass.transform.TransformPoint(glass.sprite.bounds.center).x, wallY + sill) + shift, order, Color.white, storey, random.Chance(0.5f));
                }
            }

            if (!isLast) {
                return;
            }

            for (int x = roof.House.xMin + random.Range(1, step); x < roof.House.xMax - 2; x += random.Range(step / 2, step * 2)) {
                roof.AddPart(random.Pick(_config.RoofDrips), new Vector3(x, wallY + underRoof) + shift, order, Color.white, storey, random.Chance(0.5f));
            }
        }

        // У близких зёрен первые числа почти равны, и на всех этажах выпадало бы одно и то же
        private static Random GetStoreyRandom(Roof roof, int storey) => new(unchecked(roof.House.xMin * 397 ^ roof.House.yMin ^ storey * 1300000011));

        // Идёт от угла до угла над окнами первого этажа, у левого угла спускается к земле
        private void AddGasPipe(Roof roof, int wallY, Vector3 shift, int order) {
            const int length = 8;
            const float height = -3f / 32f;
            float y = wallY + height, left = roof.House.xMin + 0.5f, right = roof.House.xMax - 0.5f;
            for (float x = left; x < right; x += length) {
                Sprite pipe = _config.GasPipe;
                float part = Mathf.Min(length, right - x);
                if (part < length) {
                    pipe = Sprite.Create(pipe.texture, new Rect(pipe.rect.position, new Vector2(Mathf.Round(part * pipe.pixelsPerUnit), pipe.rect.height)), Vector2.zero, pipe.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                }

                roof.AddPart(pipe, new Vector3(x, y) + shift, order, Color.white, 1);
            }

            roof.AddPart(_config.GasRiser, new Vector3(left - 0.25f, wallY - Storeys.Height - 0.5f) + shift, order, Color.white, 1);
        }

        // Кондиционеры жильцы вешают кто где, справа от своего окна
        private void AddConditioners(Roof roof, int storey, int order, List<WallDecor> decors, List<Balcony> balconies, Vector3 shift) {
            const float chance = 0.14f;
            int width = WallItemShapes.Get(WallItemType.ConditionerOutdoor).Width;
            SpriteRenderer view = _config.WallItems[WallItemType.ConditionerOutdoor].GetComponentInChildren<SpriteRenderer>(true);
            Random random = GetStoreyRandom(roof, storey);
            foreach (WallDecor window in decors.Where(d => d.IsWindow)) {
                float left = window.transform.position.x + WindowPlan.Width;
                bool isFree = left + width < roof.House.xMax && decors.All(d => d == window || Mathf.Abs(d.transform.position.x - left) > WindowPlan.Width)
                    && balconies.All(b => b.transform.position.x >= left + width + 1 || b.transform.position.x + BalconyPlan.Width + 1 <= left);
                if (random.Chance(chance) && isFree) {
                    roof.AddPart(view.sprite, new Vector3(left, window.transform.position.y) + view.transform.localPosition + shift, order, Color.white, storey);
                }
            }
        }

        // Возвращает то, что висит на стенах
        private List<WallDecor> DrawStorey(HousePlan plan, PlacedHouse house, int storey) {
            Vector2Int position = GetPosition(house, storey);
            HouseStyle StyleAt(Vector2Int cell) => GetStyle(house, plan, FindRoomNear(plan, cell));
            List<WallDecor> decors = new();
            // Под внутренними стенами тоже пол: у срезанной стены виден её низ
            List<Vector2Int> floor = plan.Rooms.SelectMany(r => r.Cells)
                .Concat(plan.Passages.SelectMany(p => p.Area.GetCells()))
                .Concat(plan.Walls.Where(w => new RectInt(w - Vector2Int.one, Vector2Int.one * 3).GetCells().All(plan.IsInside)))
                .ToList();
            // И под дальней наружной стеной: иначе в зазоре между ней и полом видно траву
            floor.AddRange(plan.Walls.Where(w => plan.IsFloor(w + Vector2Int.down)).Except(floor).ToList());
            Fill(_tilemaps[TilemapType.Floor], floor.Select(c => c + position), _config.Floor);

            Walls.UnionWith(plan.Walls.Select(c => c + position));
            // Пока у подвала нет своей проводки, свет в нём общий со всем домом
            HouseElectricity power = AddWires(plan, house, storey) ?? (plan.IsBasement ? _powers.GetValueOrDefault(house) : null);
            HousePlumbing water = AddPipes(plan, house, storey);
            AddNetworks(plan, house, storey);
            DrainPipesView.Create(plan, position, _root, _config, house.Plan.IsApartments && !house.Plan.IsTall);

            // Стены подвала с улицы не видно: снаружи грунт
            bool IsOnStreet(Vector2Int wall) => !plan.IsBasement && !plan.IsInside(wall + Vector2Int.down);
            ILookup<bool, Vector2Int> walls = plan.Walls.ToLookup(IsOnStreet, c => c + position);
            Fill(_tilemaps[TilemapType.Other], walls[true], _config.StreetWall);
            Fill(_tilemaps[TilemapType.Other], walls[false], _config.InnerWall);

            // Над проёмом стена продолжается
            ILookup<bool, Vector2Int> lintels = plan.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells())
                .ToLookup(IsOnStreet, c => c + position);
            Fill(_tilemaps[TilemapType.Other], lintels[true], _config.StreetLintel);
            Fill(_tilemaps[TilemapType.Other], lintels[false], _config.InnerLintel);

            LayFloors(plan, position, house, floor);
            HangWallpapers(plan, position, house, storey > 0);
            HangAprons(plan, position, house);

            foreach (PassagePlan door in plan.Passages.Where(p => p.HasDoor)) {
                GridObject spawned = Spawn(new FurniturePlan { Type = door.Door, Position = door.Area.position, View = door.DoorView, IsMirrored = door.IsMirrored || door.Outside == Side.West }, position);
                if (_doors.IsOpen(house, plan, door, position)) {
                    // Внутри дома у пустых проёмов остаётся один наличник
                    Sprite frame = door.Door == FurnitureType.Door && !door.IsEntrance ? null : _loot.GetFrame(door.Door);
                    Doorway.Create(frame, spawned.transform.position, spawned.transform.Find("View").GetComponentInChildren<SpriteRenderer>(), _root, _loot.GetShade(door.Door),
                        door.IsInHorizontalWall && IsOnStreet(door.Area.position), _loot.GetEdgeOn(door.Door));
                    Object.DestroyImmediate(spawned.gameObject);
                }

                if (door.Door == FurnitureType.Door) {
                    SpawnDecor(_config.DoorFrame, door.Area.position + position);
                }
            }

            foreach (PassagePlan door in plan.Passages.Where(p => p.IsToBalcony)) {
                decors.Add(SpawnDecor(_config.BalconyDoor, door.Area.position + position));
            }

            foreach (WindowPlan window in plan.Windows) {
                List<WallDecor> parts = SpawnWindow(window, window.Position + position, StyleAt(window.Position)).ToList();
                decors.AddRange(parts);
                // Сквозь ближнюю стену на окно смотрят с улицы: шторы там перехватывали бы клики по мебели за ними
                if (window.Curtains != CurtainsType.None && !window.IsSeenFromOutside) {
                    HangCurtains(window, position, parts[^1]);
                }
            }

            foreach (RectInt window in plan.SideWindows) {
                SideWindow opening = new GameObject("SideWindow").AddComponent<SideWindow>();
                opening.transform.SetParent(_root, false);
                opening.Init(new RectInt(window.position + position, window.size));
            }

            foreach (Vector2Int lamp in plan.CeilingLamps) {
                SpawnCeilingLamp(lamp + position, plan.IsBasement, power == null ? null : WatchLamp(power, plan, storey, lamp, WirePointType.Lamp));
            }

            foreach (WallItemPlan item in plan.WallItems) {
                WallDecor decor = SpawnDecor(_config.WallItems[item.Type], item.Position + position, StyleAt(item.Position).GetWallItem(item.Type));
                decors.Add(decor);
                if (item.Type == WallItemType.ElectricMeter && !plan.IsBasement) {
                    _meters[house] = decor;
                }

                if (item.Type == WallItemType.BasementLamp && power != null) {
                    ConnectWallLamp(decor, WatchLamp(power, plan, storey, item.Position, WirePointType.WallLamp));
                }

                if (item.Type is WallItemType.WallRouter or WallItemType.FloorTelecomBox && decor.TryGetComponent(out AutoLamp signal)) {
                    ConnectSignal(signal, item, house, plan, storey);
                }

                if (decor.TryGetComponent(out SwitchPanel panel)) {
                    InitPanel(panel, item, house, plan, position);
                }
            }

            foreach (FurniturePlan item in plan.Furniture) {
                GridObject spawned = Spawn(item, position, StyleAt(item.Footprint.position));
                if (power != null && item.Type != FurnitureType.TelecomRack && spawned.TryGetComponent(out AutoLamp lamp)) {
                    // Лампа без своей розетки гаснет вместе со всей квартирой
                    lamp.Connect(plan.Wiring != null && plan.Wiring.Devices.TryGetValue(item, out WirePoint socket)
                        ? power.Get(storey, socket.Flat).Watch(socket.Circuit)
                        : power.Get(storey, plan.GetRoom(item.Footprint.position)?.Flat ?? 0).Watch(Circuits.Main));
                }

                if (water?.GetValve(item) is { } valve) {
                    spawned.gameObject.AddComponent<HouseTap>().Init(valve);
                }

                _nodes.ConnectInside(spawned, item, house, position);
                if (item.Type == FurnitureType.TelecomRack && spawned.TryGetComponent(out AutoLamp signal)) {
                    signal.Connect(GetTelecom(house).IsWorking);
                }
            }

            if (power != null && plan.Wiring != null) {
                PlaceSockets(plan, position, power, storey);
            }

            foreach (PipePoint meter in plan.Plumbing?.Points.Where(p => p.Type == PipePointType.Meter) ?? Enumerable.Empty<PipePoint>()) {
                Vector2Int cell = meter.Position + position;
                Object.Instantiate(_config.WaterMeter, new Vector3(cell.x, cell.y), Quaternion.identity, _root).Init(cell, water.Get(meter.Flat).Common);
            }

            return decors;
        }

        // null, если проводки в доме нет
        private HouseElectricity AddWires(HousePlan plan, PlacedHouse house, int storey) {
            if (storey == 0 && plan.Wiring != null) {
                _powers[house] = new HouseElectricity(plan, i => GetPosition(house, i), Utilities.Watch(house, NetworkKind.LowVoltage));
            }

            HouseElectricity power = _powers.GetValueOrDefault(house);
            Vector2Int position = GetPosition(house, storey);
            if (power != null && plan.IsBasement && plan.Wiring == null) {
                // Своей проводки нет, но лотки и ввод линза показывает
                Wires.Add(new HouseWires { House = plan, Power = power.Main, Main = power.Main, Plan = new WiringPlan(), Position = position, Area = new RectInt(position, plan.Size) });
            }

            if (power == null || plan.Wiring == null) {
                return null;
            }

            bool isFirst = storey == 0;
            foreach ((int flat, WiringPlan wiring) in FlatPlans.Get(plan.Wiring)) {
                Wires.Add(new HouseWires { House = plan, Flat = flat, Power = power.Get(storey, flat), Main = power.Main, Plan = wiring, HasUnder = isFirst, Position = position, Area = new RectInt(position, plan.Size) });
                isFirst = false;
            }

            return power;
        }

        // null, если водопровода на этаже нет
        private HousePlumbing AddPipes(HousePlan plan, PlacedHouse house, int storey) {
            if (plan.Plumbing == null) {
                return null;
            }

            if (!_waters.TryGetValue(house, out HousePlumbing water)) {
                IReadOnlyReactiveProperty<bool> cold = Utilities.Watch(house, NetworkKind.ColdWater);
                // Без котла и без горячей воды с улицы её греет свой водонагреватель
                IReadOnlyReactiveProperty<bool> hot = house.Plan.IsPrivate ? null : house.Plan.Inlets.Any(i => i.Kind == NetworkKind.HotWater) ? Utilities.Watch(house, NetworkKind.HotWater) : cold;
                _waters[house] = water = new HousePlumbing(cold, hot, Utilities.Watch(house, NetworkKind.Gas));
            }

            Vector2Int position = GetPosition(house, storey);
            water.AddStorey(plan, position);
            bool isFirst = storey == 0;
            foreach ((int flat, PlumbingPlan pipes) in FlatPlans.Get(plan.Plumbing)) {
                Pipes.Add(new HousePipes { House = plan, Flat = flat, Water = water.Get(flat), Plan = pipes, HasUnder = isFirst, Position = position, Area = new RectInt(position, plan.Size) });
                isFirst = false;
            }

            return water;
        }

        private void AddNetworks(HousePlan plan, PlacedHouse house, int storey) {
            Vector2Int position = GetPosition(house, storey);
            foreach (HouseNetwork network in plan.Networks) {
                if (network.Kind == NetworkKind.Telecom) {
                    AddTelecom(network, plan, house, storey);
                    continue;
                }

                // Частный дом топит газовый котёл
                NetworkKind supply = network.Kind == NetworkKind.Heat && house.Plan.IsPrivate ? NetworkKind.Gas : network.Kind;
                NetworkNode inlet = Utilities.GetInlet(house, supply);
                Networks.Add(new HouseNetworkStorey { House = plan, Plan = network, IsLive = Utilities.Watch(house, supply), IsClosed = () => inlet != null && !Utilities.Flow.IsOpen(inlet, supply), Position = position, Area = new RectInt(position, plan.Size) });
            }
        }

        // Каждый кусок связи гаснет сам: у кабеля квартиры и разводки от роутера свои хозяева и свои дорожки в общей стене
        private void AddTelecom(HouseNetwork network, HousePlan plan, PlacedHouse house, int storey) {
            HouseTelecom telecom = GetTelecom(house);
            NetworkNode inlet = Utilities.GetInlet(house, NetworkKind.Telecom);
            Vector2Int position = GetPosition(house, storey);
            foreach (HouseNetwork part in network.Parts.DefaultIfEmpty(network)) {
                Networks.Add(new HouseNetworkStorey {
                    House = plan, Plan = part, Flat = part.Flat, IsLive = telecom.Watch(part.Part, storey, part.Flat), IsRouterLive = telecom.WatchRouter(storey, part.Flat),
                    IsClosed = () => inlet != null && !Utilities.Flow.IsOpen(inlet, NetworkKind.Telecom), Position = position, Area = new RectInt(position, plan.Size)
                });
            }
        }

        // Звать, когда проводка дома уже собрана: подвал рисуется после первого этажа
        private HouseTelecom GetTelecom(PlacedHouse house) {
            if (!_telecoms.TryGetValue(house, out HouseTelecom telecom)) {
                _telecoms[house] = telecom = new HouseTelecom(Utilities.WatchSupply(house, NetworkKind.Telecom), Utilities.Watch(house, NetworkKind.Telecom), _powers.GetValueOrDefault(house));
            }

            return telecom;
        }

        // Огонёк на роутере и коробке горит, пока есть связь и ток
        private void ConnectSignal(AutoLamp signal, WallItemPlan item, PlacedHouse house, HousePlan plan, int storey) {
            HouseTelecom telecom = GetTelecom(house);
            HouseNode node = plan.Networks.Find(n => n.Kind == NetworkKind.Telecom)?.Nodes.Find(n => n.Item == item);
            signal.Connect(node?.Type == HouseNodeType.Router ? telecom.WatchRouter(storey, node.Flat) : telecom.IsWorking);
        }

        // Лампа берёт ток от того автомата, к которому её подключили
        private static IObservable<bool> WatchLamp(HouseElectricity power, HousePlan plan, int storey, Vector2Int cell, WirePointType type) {
            WirePoint point = plan.Wiring?.Points.Find(p => p.Type == type && p.Position == cell);
            return point == null ? power.Main.Watch(Circuits.Main) : power.Get(storey, point.Flat).Watch(point.Circuit);
        }

        // В подвале всегда темно, поэтому светильник горит, пока есть ток
        private static void ConnectWallLamp(WallDecor decor, IObservable<bool> power) {
            if (decor.GetComponentInChildren<AutoLamp>(true) is { } lamp) {
                lamp.Connect(power, true);
            }
        }

        // Фонари у входов: у магазина в жилом доме свой щиток. Без щитка фонарь от автоматов не зависит, а со щитком всегда исправен: игрок видит в линзе, что ток до него доходит
        private void ConnectPorchLamps(PlacedHouse house, int first) {
            if (!_powers.TryGetValue(house, out HouseElectricity power)) {
                return;
            }

            for (int i = first; i < _root.childCount; i++) {
                if (_root.GetChild(i).TryGetComponent(out AutoLamp lamp)) {
                    lamp.Connect(WatchLamp(power, house.Plan, 0, Vector2Int.RoundToInt(lamp.transform.position) - house.Position, WirePointType.WallLamp), true);
                }
            }
        }

        private void InitPanel(SwitchPanel panel, WallItemPlan item, PlacedHouse house, HousePlan plan, Vector2Int position) {
            Vector2Int cell = item.Position + position;
            switch (item.Type) {
                case WallItemType.HeatNode:
                    _nodes.ConnectHeatNode(panel, house, cell, WallItemShapes.Get(item.Type).Width);
                    break;
                case WallItemType.Boiler:
                    panel.Init(cell, _waters[house].Get(plan.Plumbing.Points.Find(p => p.Type == PipePointType.Boiler).Flat).Common);
                    break;
                case WallItemType.Radiator:
                    panel.Init(cell, new[] { Survival.RadiatorsFinder.GetValve(item, house, plan, position, Utilities) });
                    break;
                default:
                    panel.Init(cell, _powers[house].GetSwitches(cell));
                    break;
            }
        }

        // В занятые приборами розетки робот не включится
        private void PlaceSockets(HousePlan plan, Vector2Int position, HouseElectricity power, int storey) {
            foreach (WirePoint point in plan.Wiring.Points.Where(p => p.Type == WirePointType.Socket && !plan.Wiring.Devices.ContainsValue(p) && HouseSocket.HasPlace(plan, p))) {
                Vector2Int cell = point.Position + position;
                HouseSocket socket = Object.Instantiate(_config.Socket, new Vector3(cell.x, cell.y - SocketShift), Quaternion.identity, _root);
                socket.Init(power.Get(storey, point.Flat), plan, point, position);
            }
        }

        private void LayFloors(HousePlan plan, Vector2Int position, PlacedHouse house, IEnumerable<Vector2Int> cells) {
            foreach (Vector2Int cell in cells) {
                LayFloor(cell + position, GetFloor(house, plan, FindRoomNear(plan, cell)));
            }

            foreach (PassagePlan passage in plan.Passages) {
                // Дверь стоит на ближнем краю клетки, поэтому до неё доходит пол дальней комнаты. В боковой стене так же идёт пол левой
                Vector2Int side = passage.IsInHorizontalWall ? Vector2Int.up : Vector2Int.left;
                RoomPlan room = plan.GetRoom(passage.Area.position + side), other = plan.GetRoom(passage.Area.position - side);
                if (room == null) {
                    continue;
                }

                TileBase floor = GetFloor(house, plan, room);
                TileBase threshold = GetThreshold(house, plan, passage, room, other);
                foreach (Vector2Int cell in passage.Area.GetCells()) {
                    LayFloor(cell + position, floor);
                    _thresholds.SetTile((Vector3Int)(cell + position), threshold);
                }
            }
        }

        private void LayFloor(Vector2Int cell, TileBase floor) {
            if (floor != null) {
                _houseFloors.SetTile((Vector3Int)cell, floor);
            }
        }

        private TileBase GetFloor(PlacedHouse house, HousePlan plan, RoomPlan room) {
            return room != null && _config.Floors.TryGetValue(room.Floor, out TileBase floor) ? floor : GetStyle(house, plan, room).GetFloor(room?.Type ?? RoomType.Hall);
        }

        // null — порожка нет
        private TileBase GetThreshold(PlacedHouse house, HousePlan plan, PassagePlan passage, RoomPlan room, RoomPlan other) {
            if (plan.IsBasement || passage.IsToBalcony) {
                return null;
            }

            bool isWooden;
            if (other != null) {
                if (GetFloor(house, plan, room) == GetFloor(house, plan, other)) {
                    return null;
                }

                isWooden = FloorPlanner.HasWoodenThreshold(room.Floor, other.Floor);
            } else {
                // С улицы порог есть у всех, кроме гаражей, сараев и будок: там ворота
                if (house.Plan.IsUtility && !house.Plan.IsShop) {
                    return null;
                }

                isWooden = house.Plan.IsPrivate;
            }

            ThresholdTiles tiles = isWooden ? _config.WoodenThreshold : _config.MetalThreshold;
            return passage.IsInHorizontalWall ? tiles.Across : tiles.Along;
        }

        // Стена видна из комнаты, которая перед ней, а наружная — с улицы
        private void HangWallpapers(HousePlan plan, Vector2Int position, PlacedHouse house, bool isUpper) {
            HouseStyle style = GetStyle(house);
            HashSet<Vector2Int> lintels = plan.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells()).ToHashSet();
            Dictionary<Vector2Int, Wallpaper> hung = new();
            foreach (Vector2Int cell in plan.Walls.Concat(lintels)) {
                Vector2Int front = cell + Vector2Int.down;
                if (!plan.IsInside(front) && plan.IsBasement) {
                    // Целым спереди остаётся только угол: он такой же, как стены внутри
                    HouseStyle inner = GetBasementStyle(house);
                    HangWallpaper(inner.Facade != null ? inner.Facade : inner.GetWallpaper(FindRoomNear(plan, cell)?.Type ?? RoomType.BasementPassage), cell + position, lintels.Contains(cell));
                    continue;
                }

                if (!plan.IsInside(front)) {
                    Wallpaper facade = GetFacade(plan, cell, plan.IsEndOn && style.EndFacade != null ? style.EndFacade : style.Facade);
                    if (isUpper && facade != null && facade.UpperWall != null) {
                        _wallpapers.SetTile((Vector3Int)(cell + position), lintels.Contains(cell) ? facade.UpperLintel : facade.UpperWall);
                    } else {
                        HangWallpaper(facade, cell + position, lintels.Contains(cell));
                    }

                    continue;
                }

                if (!plan.IsFloor(front)) {
                    continue;
                }

                // Перед стеной может быть проём, тогда обои те же, что рядом с ним
                RoomPlan room = plan.GetRoom(front) ?? plan.GetRoom(front + Vector2Int.left) ?? plan.GetRoom(front + Vector2Int.right);
                hung[cell] = room == null ? null : _wallpaperPlanner.Get(house, room, GetStyle(house, plan, room));
                HangWallpaper(hung[cell], cell + position, lintels.Contains(cell));
            }

            // В подвале стены голые, обоев на них нет
            if (plan.IsBasement) {
                return;
            }

            foreach ((Vector2Int cell, Wallpaper wallpaper) in hung) {
                Vector2Int left = cell + Vector2Int.left, right = cell + Vector2Int.right;
                // В проёме боковой стены обои двух комнат встречаются на одной стене
                bool isChanging = hung.TryGetValue(right, out Wallpaper other) && other != null && other != wallpaper;
                Wallpaper edge = wallpaper == null ? null : _config.WallpaperEdges.Get(IsBeyondEnd(left), isChanging || IsBeyondEnd(right));
                if (edge != null) {
                    _wallpaperEdges.SetTile((Vector3Int)(cell + position), lintels.Contains(cell) || isChanging && lintels.Contains(right) ? edge.Lintel : edge.Wall);
                }
            }

            // Стена кончилась: дальше видно комнату за ней
            bool IsBeyondEnd(Vector2Int cell) => plan.IsFloor(cell) && !hung.ContainsKey(cell);
        }

        private void HangAprons(HousePlan plan, Vector2Int position, PlacedHouse house) {
            foreach (RoomPlan room in plan.Rooms.Where(r => r.Type == RoomType.Kitchen)) {
                HouseStyle style = GetStyle(house, plan, room);
                Apron apron = style.WallFinishes == null ? null : _wallpaperPlanner.GetApron(house, room, style);
                if (apron == null) {
                    continue;
                }

                foreach (RectInt run in KitchenApronPlanner.GetRuns(plan, room).Where(r => Apron.IsFit(r.width))) {
                    for (int x = 0; x < run.width; x++) {
                        if (!KitchenApronPlanner.EndsBehindWindow(plan, run, run.xMin + x)) {
                            _aprons.SetTile((Vector3Int)(run.position + Vector2Int.right * x + position), apron.GetTile(run.width, x));
                        }
                    }
                }
            }
        }

        // Плиты стыкуются на поперечных стенах. Комнаты с балконами на первом этаже того же цвета, что и над ним
        private static Wallpaper GetFacade(HousePlan plan, Vector2Int cell, Wallpaper facade) {
            bool HasWallBehind(int x) => plan.Walls.Contains(new Vector2Int(x, cell.y + 1));
            if (facade == null || facade.Seam == null) {
                return facade;
            }

            List<BalconyPlan> balconies = (plan.Upper ?? plan).Balconies;
            if (!HasWallBehind(cell.x)) {
                return IsAccent(cell.x) ? facade.Accent : facade;
            }

            if (facade.SeamAccentBoth == null) {
                return facade.Seam;
            }

            // У угла дома вторая сторона шва того же цвета, что первая
            bool isLeft = IsAccent(cell.x > 0 ? cell.x - 1 : cell.x + 1), isRight = IsAccent(cell.x < plan.Size.x - 1 ? cell.x + 1 : cell.x - 1);
            return isLeft && isRight ? facade.SeamAccentBoth : isLeft ? facade.SeamAccentLeft : isRight ? facade.SeamAccentRight : facade.Seam;

            bool IsAccent(int x) {
                int from = x, to = x;
                while (from > 0 && !HasWallBehind(from)) {
                    from--;
                }

                while (to < plan.Size.x && !HasWallBehind(to)) {
                    to++;
                }

                return balconies.Any(b => b.Position.y == cell.y && b.Position.x > from && b.Position.x < to);
            }
        }

        private void HangWallpaper(Wallpaper wallpaper, Vector2Int cell, bool isLintel) {
            if (wallpaper != null) {
                _wallpapers.SetTile((Vector3Int)cell, isLintel ? wallpaper.Lintel : wallpaper.Wall);
            }
        }

        // Общий пол рисует доски поверх любого тайла, поэтому у полов в домах свой слой
        private Tilemap CreateTilemap(string name, TilemapType like) {
            Transform existing = _grid.Find(name);
            if (existing != null) {
                Object.DestroyImmediate(existing.gameObject);
            }

            Tilemap tilemap = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
            tilemap.transform.SetParent(_grid, false);
            tilemap.tileAnchor = _tilemaps[like].tileAnchor;
            tilemap.GetComponent<TilemapRenderer>().sharedMaterial = _config.TileMaterial;
            return tilemap;
        }

        private Tilemap CreateWallCover(string name, float shift) {
            Tilemap tilemap = CreateTilemap(name, TilemapType.Other);
            tilemap.gameObject.AddComponent<WallCover>();
            // Чуть ближе к камере, чем стена, но дальше, чем окна и двери
            tilemap.transform.localPosition = Vector3.down * shift;
            TilemapRenderer walls = _tilemaps[TilemapType.Other].GetComponent<TilemapRenderer>();
            TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
            renderer.mode = walls.mode;
            renderer.sortingLayerID = walls.sortingLayerID;
            renderer.sortingOrder = walls.sortingOrder;
            // Стёкла окон прозрачные: в этих местах стены нет
            walls.maskInteraction = renderer.maskInteraction = SpriteMaskInteraction.VisibleOutsideMask;
            return tilemap;
        }

        private static void Fill(Tilemap tilemap, IEnumerable<Vector2Int> cells, TileBase tile) {
            Vector3Int[] positions = cells.Distinct().Select(c => (Vector3Int)c).ToArray();
            TileBase[] tiles = new TileBase[positions.Length];
            Array.Fill(tiles, tile);
            tilemap.SetTiles(positions, tiles);
        }

        // Потолка сверху не видно, рисовать нечего, есть только свет
        private void SpawnCeilingLamp(Vector2Int position, bool isInBasement, IObservable<bool> power) {
            GameObject lamp = new("CeilingLamp");
            lamp.SetActive(false);
            lamp.transform.SetParent(_root, false);
            lamp.transform.position = new Vector3(position.x, position.y);
            lamp.AddComponent<LightSource>().Init(isInBasement ? BasementLampColor : CeilingLampColor, isInBasement ? BasementLampRadius : CeilingLampRadius);
            lamp.SetActive(true);
            power?.Subscribe(lamp.SetActive).AddTo(lamp);
        }

        private GridObject Spawn(FurniturePlan item, Vector2Int offset, HouseStyle style = null) {
            GridObject prefab = _config.Prefabs[item.Type];
            Vector2Int position = item.Position + offset;
            GridObject spawned = Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root);
            LootContainer.TryAttach(spawned, item.Type, _loot);
            BreakableDoor.TryAttach(spawned, item.Type, _loot);
            FurnitureShape shape = FurnitureShapes.Get(item.Type);
            // Дверь в боковой стене закрывает все клетки проёма, обычная и так занимает свой ряд
            if (!spawned.BlocksView || shape.Depth > 1) {
                spawned.SetFootprint(new RectInt(0, shape.FootprintOffset, shape.Width, shape.Depth));
            }

            // Пока сцена загружается, сеть приняла бы включённый объект за расставленный в самой сцене
            if (spawned.TryGetComponent(out NetworkObject networkObject)) {
                networkObject.enabled = false;
            }

            if (style != null) {
                FurnitureView.SetSprite(spawned, style.GetFurniture(item.Type));
            }

            if (item.Type == FurnitureType.FlowerBed) {
                FurnitureView.SetSprite(spawned, _config.FlowerBeds[(position.x & int.MaxValue) % _config.FlowerBeds.Count]);
            }

            List<Sprite> views = item.Type switch { FurnitureType.CarSedan => _config.Sedans, FurnitureType.CarHatchback => _config.Hatchbacks, FurnitureType.Kiosk => _config.Kiosks, FurnitureType.Birch => _config.Birches, FurnitureType.GarageGate => _config.Gates, FurnitureType.ShedDoor => _config.ShedDoors, FurnitureType.ShopShelf => _config.ShopShelves, FurnitureType.ShopFridge => _config.ShopFridges, FurnitureType.KidsLockers => _config.KidsLockers, _ => _config.Views.TryGetValue(item.Type, out FurnitureViews set) ? set.Sprites : null };
            if (item.Type == FurnitureType.RegularTree) {
                // Рисунки парами: простой ствол и побелённый
                FurnitureView.SetSprite(spawned, _config.BigTrees[item.View * 2 + (_plan.Whitewashed.Contains(item.Position) ? 1 : 0)]);
            }

            if (item.Type == FurnitureType.Bush) {
                FurnitureView.SetSprite(spawned, _config.Bushes[GetHedgeView(position)]);
            }

            if (item.Type == FurnitureType.FlowerStrip) {
                FurnitureView.SetSprite(spawned, _config.FlowerStrips[GetFlowerStripView(item)]);
            }

            if (views != null) {
                FurnitureView.SetSprite(spawned, views[item.View % views.Count]);
            }

            if (item.Type is FurnitureType.RegularTree or FurnitureType.Birch or FurnitureType.YoungTree or FurnitureType.FlowerStrip) {
                // Крона шире ствола, поэтому дерево отражается вокруг него. Клумба отражается на своём месте: сдвинь её на пиксель, и между кусками видна трава
                if (item.IsMirrored) {
                    FurnitureView.Mirror(spawned, shape.Width);
                }

                return spawned;
            }

            // Ручка боковой двери торчит за стену, по краю рисунка её не выровнять
            if (spawned.IsEdgeOn) {
                if (item.IsMirrored) {
                    FurnitureView.Mirror(spawned, shape.Width);
                }

                return spawned;
            }

            FurnitureView.Align(spawned, item, shape.Width);
            FurnitureView.Shift(spawned, item.Shift, item.Lift);
            return spawned;
        }

        // Сначала середины клумб, потом кончающиеся слева, справа и с обеих сторон. У отражённого рисунка стороны меняются местами
        private int GetFlowerStripView(FurniturePlan item) {
            const int count = 4;
            _flowers ??= _plan.Objects.Where(o => o.Type == FurnitureType.FlowerStrip).Select(o => o.Position).ToHashSet();
            Vector2Int next = new(item.Footprint.width, 0);
            int left = _flowers.Contains(item.Position - next) ? 0 : 1, right = _flowers.Contains(item.Position + next) ? 0 : 1;
            return item.View % count + count * (item.IsMirrored ? right + 2 * left : left + 2 * right);
        }

        // Номер рисунка куста в конфиге
        private int GetHedgeView(Vector2Int position) {
            // Рисунки лежат в конфиге в том порядке, в каком их сохраняет Tools/ArtGeneration/greens.py
            const int variants = 3, phases = 16, across = 4, along = 12;
            int part = GetHedgePart(position);
            if (part < across) {
                return across * GetRemainder(Mathf.FloorToInt(position.y / (float)FurnitureShapes.Get(FurnitureType.Bush).Depth) * 2 + position.x, variants) + part;
            }

            // Вдоль экрана верх изгороди — одна длинная лента, и куст берёт из неё своё место. Соседние изгороди начинают её в разных местах
            return across * variants + along * GetRemainder(position.x * 5 - position.y, phases) + part - across;
        }

        private static int GetRemainder(int value, int count) => (value % count + count) % count;

        // Рисунок куска изгороди зависит от того, с каких сторон она продолжается. Последний куст границы заходит на соседний на клетку, если длина нечётная
        private int GetHedgePart(Vector2Int position) {
            _bushes ??= _plan.Objects.Where(o => o.Type == FurnitureType.Bush).Select(o => o.Position).ToHashSet();
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            return (IsBush(0, bush.Depth) || IsBush(0, bush.Depth - 1) ? 8 : 0) + (IsBush(0, -bush.Depth) || IsBush(0, 1 - bush.Depth) ? 4 : 0) + (IsBush(-bush.Width, 0) ? 2 : 0) + (IsBush(bush.Width, 0) ? 1 : 0);

            bool IsBush(int x, int y) => _bushes.Contains(position + new Vector2Int(x, y));
        }

        private IEnumerable<WallDecor> SpawnWindow(WindowPlan window, Vector2Int position, HouseStyle style) {
            // Задёрнутые шторы закрывают окно целиком, поэтому стоят вместо него
            if (window.Curtains == CurtainsType.Closed) {
                yield return SpawnDecor(_config.ClosedCurtains, position, style.ClosedCurtains);
                yield break;
            }

            yield return SpawnDecor(window.IsSeenFromOutside ? _config.StreetWindow : _config.InnerWindow, position);
            if (window.Curtains == CurtainsType.Open) {
                yield return SpawnDecor(_config.OpenCurtains, position, style.OpenCurtains);
            }
        }

        private void HangCurtains(WindowPlan window, Vector2Int position, WallDecor curtains) {
            GridObject spawned = Spawn(new FurniturePlan { Type = FurnitureType.Curtains, Position = window.Position }, position);
            spawned.gameObject.AddComponent<CurtainRod>().Init(() => {
                Object.DestroyImmediate(curtains.gameObject);
                if (window.Curtains == CurtainsType.Closed) {
                    SpawnDecor(_config.InnerWindow, window.Position + position);
                }
            });
        }

        private WallDecor SpawnDecor(WallDecor prefab, Vector2Int position, Sprite sprite = null) {
            WallDecor decor = Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root);
            FurnitureView.SetSprite(decor, sprite);
            return decor;
        }

        private void MoveCreatures() {
            PlacedHouse start = _plan.StartHouse;
            List<AI.Settler> settlers = Object.FindObjectsByType<AI.Settler>(FindObjectsInactive.Include, FindObjectsSortMode.None).ToList();
            Start = new Survival.StartPlaces(_plan, StartGroup, StartGroup);
            Place(settlers.Where(s => s.Race == Race.Plants), Start.Plants);
            Place(settlers.Where(s => s.Race == Race.Robots), Start.Robots);

            Transform camera = Camera.main!.transform;
            bool isRobots = ServiceLocator.Container.Single<INetworkService>().MyRace.Value == Race.Robots;
            Vector2 center = Survival.StartPlaces.GetCenter(isRobots ? Start.Robots : Start.Plants);
            camera.position = new Vector3(center.x, center.y, camera.position.z);
        }

        private static void Place(IEnumerable<AI.Settler> settlers, List<Vector2Int> cells) {
            int number = 0;
            foreach (AI.Settler settler in settlers) {
                settler.transform.position = ToWorld(cells[number++ % cells.Count]);
            }
        }

        private static Vector3 ToWorld(Vector2Int cell) => new(cell.x, cell.y);
    }
}
