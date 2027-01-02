using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // План клетки города: улицы, дома с участками и всё, что стоит снаружи. Одна клетка плана — полметра
    public class DistrictPlan {
        // Клеток газона вокруг любой площадки: два метра
        private const int PlaygroundLawn = 4;

        // Обрубок забора короче этого не ставится
        public const int ShortestFence = 3;

        // Всегда от нуля. Origin — с какой клетки города начинается план
        public RectInt Area;
        public Vector2Int Origin;

        // Чья каждая клетка плана, номера из CityPieces.Draw. Пусто — всё своё
        private int[] _owners;
        private HashSet<int> _own, _near;
        public readonly List<RoadLine> Roads = new();

        // Где вдоль улицы лежат зебры
        public readonly Dictionary<RoadLine, List<float>> Zebras = new();

        // Стоп-линии: место вдоль улицы и куда едут те, кто перед ней стоит
        public readonly Dictionary<RoadLine, List<(float along, int heading)>> StopLines = new();

        // Клетки, которых касается дорога вместе с обочиной и своими тротуарами
        public readonly HashSet<Vector2Int> RoadCells = new();

        // Протоптанные дорожки к домам: занятые клетки и середины
        public readonly HashSet<Vector2Int> Paths = new();
        public readonly List<TrailLine> Trails = new();
        public readonly List<FencePlan> Fences = new();

        // Калитки и ворота в заборах частных домов
        public readonly List<GatePlan> Gates = new();

        // Земля у проходов в заборах: трава примята, вещей не ставят. Это не дорожка: снег на ней лежит, и сажать можно
        public readonly HashSet<Vector2Int> Passes = new();

        // Проёмы без створок
        public readonly List<RectInt> Gaps = new();
        public readonly List<PlacedHouse> Houses = new();
        public readonly List<FurniturePlan> Objects = new();

        // Провода на столбах и вводы в дома
        public readonly List<StreetLine> PowerLines = new();

        // Водопровод под улицами и вводы в частные дома
        public readonly List<StreetLine> WaterLines = new();
        // Все сети клетки: под землёй и на столбах
        public readonly DistrictNetworks Networks = new();
        public readonly List<RectInt> Playgrounds = new();

        // Большие деревья с побелённым стволом
        public readonly HashSet<Vector2Int> Whitewashed = new();

        // Остановки и ларьки, они есть и в Objects
        public readonly List<FurniturePlan> Pavilions = new();

        // Мягкое цветное покрытие детских площадок
        public readonly List<RectInt> Surfaces = new();

        // Вид покрытия по площадке из Surfaces. Кого здесь нет, те красные
        public readonly Dictionary<RectInt, SurfaceKind> SurfaceKinds = new();

        // Отмостка вокруг домов и клетки, которых она касается
        public readonly List<ApronPlan> Aprons = new();
        public readonly HashSet<Vector2Int> ApronCells = new();

        // Пустые места между домами: гуща деревьев и скверы с дорожками
        public readonly List<RectInt> Groves = new(), Gardens = new();

        // Асфальт автостоянок
        public readonly List<RectInt> Lots = new();

        // Белые линии: места на стоянках и разметка школьного поля
        public readonly List<Rect> Markings = new();

        // Спортивное поле школы и площадки групп детского сада
        public readonly List<RectInt> Grounds = new();

        // Вытоптанная земля с рваным краем. Ничего не занимает, на ней можно стоять и расти
        public readonly List<WornGround> Worn = new();
        public PlacedHouse StartHouse;

        private readonly HashSet<Vector2Int> _built = new(), _occupied = new();

        // near — готовые соседи: их вещи в плане уже стоят, поэтому копать и тянуть провода можно и через них
        public void SetOwners(int[] owners, IEnumerable<int> own, IEnumerable<int> near) => (_owners, _own, _near) = (owners, own.ToHashSet(), near.ToHashSet());

        public bool IsKnown(Vector2Int cell) => Area.Contains(cell) && (_owners == null || _owners[cell.y * Area.width + cell.x] is var owner && (_own.Contains(owner) || _near.Contains(owner)));

        // Стоит ли клетка на земле тех кусков, ради которых план строят. На чужую ничего не ставят, но ходить по ней можно
        public bool Owns(Vector2Int cell) => Area.Contains(cell) && (_owners == null || _own.Contains(_owners[cell.y * Area.width + cell.x]));

        // Кусок сплошной, поэтому хватает края
        public bool OwnsEdge(RectInt area) {
            return Enumerable.Range(area.xMin, area.width).All(x => Owns(new Vector2Int(x, area.yMin)) && Owns(new Vector2Int(x, area.yMax - 1))) && Enumerable.Range(area.yMin, area.height).All(y => Owns(new Vector2Int(area.xMin, y)) && Owns(new Vector2Int(area.xMax - 1, y)));
        }

        // Из метров города в клетки плана
        public Vector2 ToLocal(Vector2 point) => point * CityCells.TilesPerMeter - Origin;

        public void AddHouse(PlacedHouse house) {
            Houses.Add(house);
            foreach (Vector2Int cell in house.Plan.Rooms.SelectMany(r => r.Cells).Concat(house.Plan.Walls).Concat(house.Plan.Passages.SelectMany(p => p.Area.GetCells()))) {
                _built.Add(cell + house.Position);
            }
        }

        // Вся своя земля, сложенная из прямоугольников
        public List<RectInt> GetLand() {
            List<RectInt> land = new();
            Dictionary<(int from, int to), int> previous = new();
            for (int y = Area.yMin; y < Area.yMax; y++) {
                Dictionary<(int from, int to), int> current = new();
                for (int x = Area.xMin; x < Area.xMax; x++) {
                    if (!Owns(new Vector2Int(x, y))) {
                        continue;
                    }

                    int from = x;
                    while (x + 1 < Area.xMax && Owns(new Vector2Int(x + 1, y))) {
                        x++;
                    }

                    // Такая же полоса рядом ниже: прямоугольник растёт вверх
                    if (previous.TryGetValue((from, x), out int index)) {
                        land[index] = new RectInt(land[index].position, land[index].size + Vector2Int.up);
                    } else {
                        index = land.Count;
                        land.Add(new RectInt(from, y, x + 1 - from, 1));
                    }

                    current[(from, x)] = index;
                }

                previous = current;
            }

            return land;
        }

        // Здесь улица уходит за край карты
        public bool IsExit(Vector2Int cell) {
            const int width = 4;
            return Owns(cell) && RoadCells.Contains(cell) && new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }.Select(s => cell + s * width).Any(c => !Area.Contains(c) || !Owns(c) && RoadCells.Contains(c));
        }

        // Карта собрана: за её краем ничего не посадить и не поставить
        public void CloseUnknown() => _built.UnionWith(Area.GetCells().Where(c => !Owns(c)));

        // Дом соседнего куска: комнат у него здесь нет, он только занимает место
        public void AddStub(PlacedHouse house) {
            Houses.Add(house);
            _built.UnionWith(house.Area.GetCells().Where(Area.Contains));
        }

        public void AddApron(ApronPlan apron) {
            Aprons.Add(apron);
            ApronCells.UnionWith(apron.GetCells().Where(c => Area.Contains(c) && !RoadCells.Contains(c)));
        }

        // На сколько клеток от стены отступают растения и вещи
        public int GetApronDepth(PlacedHouse house) => Aprons.Any(a => a.Blocks[0].Overlaps(house.Area)) ? ApronPlan.Depth : 0;

        public void AddFence(FencePlan fence) {
            Fences.Add(fence);
            _built.UnionWith(fence.Area.GetCells());
        }

        // Продлить готовый забор до нового края на его же строке
        public bool TryExtendFence(FencePlan fence, int xMin, int xMax) {
            List<Vector2Int> cells = new RectInt(xMin, fence.Area.y, xMax - xMin, 1).GetCells().Where(c => !fence.Area.Contains(c)).ToList();
            if (!cells.All(IsFree)) {
                return false;
            }

            fence.Area.SetMinMax(new Vector2Int(xMin, fence.Area.yMin), new Vector2Int(xMax, fence.Area.yMax));
            _built.UnionWith(cells);
            return true;
        }

        // Проход в готовом заборе. Обрубки короче пары клеток не остаются
        public RectInt OpenFence(Vector2Int cell, int width) {
            FencePlan fence = Fences.Find(f => f.Area.Contains(cell));
            RectInt area = fence.Area;
            int left = Mathf.Clamp(cell.x - width / 2, area.xMin, Mathf.Max(area.xMin, area.xMax - width)), right = Mathf.Min(left + width, area.xMax);
            Fences.Remove(fence);
            _built.ExceptWith(area.GetCells());
            foreach (RectInt part in new[] { new RectInt(area.xMin, area.y, left - area.xMin, 1), new RectInt(right, area.y, area.xMax - right, 1) }.Where(p => p.width >= ShortestFence)) {
                AddFence(new FencePlan { Area = part, Owner = fence.Owner });
            }

            return new RectInt(left, area.y, right - left, 1);
        }

        public void AddObject(FurniturePlan item) {
            Objects.Add(item);
            _occupied.UnionWith(item.Footprint.GetCells());
        }

        public void AddGate(GatePlan gate) {
            gate.Item = new FurniturePlan { Type = gate.Type, Position = gate.Area.min, View = gate.Owner.FenceNumber % GatePlan.Kinds };
            AddObject(gate.Item);
            if (!Gates.Contains(gate)) {
                Gates.Add(gate);
            }
        }

        // Где створке открываться некуда, остаётся пустой проём
        public void OpenGate(GatePlan gate) {
            RemoveObjects(o => o == gate.Item);
            gate.IsOpen = true;
            if (gate.CanOpen) {
                AddGate(gate);
            } else {
                Gates.Remove(gate);
                Gaps.Add(gate.Area);
            }
        }

        public void RemoveObjects(System.Func<FurniturePlan, bool> isExtra) {
            // Готовое на соседних кусках не трогают
            foreach (FurniturePlan item in Objects.Where(o => o.Id == 0 && isExtra(o)).ToList()) {
                Objects.Remove(item);
                _occupied.ExceptWith(item.Footprint.GetCells());
            }
        }

        // Столб за домом торчал бы из-за крыши одной верхушкой
        public bool IsPoleBehindRoof(FurniturePlan item) => item.Type is FurnitureType.PowerPole or FurnitureType.Lamppost or FurnitureType.TallLamp && Houses.Any(h => item.Position.y >= h.Area.yMax && h.Drawn.Contains(item.Position));

        // Через ограду школы и детского сада соседи не ходят: там вытоптано только своё (isBehindHedge)
        public void AddWorn(Vector2 from, Vector2 to, float radius, bool isBehindHedge = false) {
            List<RectInt> hedged = isBehindHedge ? new List<RectInt>() : Houses.Where(h => h.Plan.IsPublic).Select(h => h.Grounds).ToList();
            Worn.Add(new WornGround { From = from, To = to, Radius = radius, Hedged = hedged });
        }

        public void AddTrail(List<Vector2> points, float halfWidth = TrailLine.Narrow, bool isPaved = false) => Trails.Add(new TrailLine { Points = points, HalfWidth = halfWidth, IsPaved = isPaved });

        // Где дорожка встречает другую: скруглённый конец не торчит с той стороны. Пусто — впереди не дорожка
        public Vector2? GetJoint(Vector2 point, Vector2 way, float halfWidth) {
            const float kerb = 1.2f, inside = 0.2f;
            TrailLine met = Trails.Where(t => t.IsPaved && !t.IsPatch && CityCurve.IsNear(t.Points, point, t.HalfWidth + kerb)).OrderBy(t => CityCurve.GetNearest(t.Points, point).distance).FirstOrDefault();
            return met == null ? null : point + way * (CityCurve.GetNearest(met.Points, point).distance - Mathf.Max(0f, halfWidth - met.HalfWidth + inside));
        }

        // Прямоугольник плитки из узких полос: у одной широкой скруглённые концы торчали бы на газон
        public void Pave(Vector2 from, Vector2 to, Vector2 across, float half) {
            const float strip = 1f;
            for (float shift = -half + strip; shift < half - strip + 0.5f; shift += 0.5f) {
                AddTrail(new List<Vector2> { from + across * shift, to + across * shift }, strip, true);
                Trails[^1].IsPatch = true;
            }

            RectInt cells = new() { min = Vector2Int.FloorToInt(Vector2.Min(from, to) - VectorAbs(across) * half), max = Vector2Int.CeilToInt(Vector2.Max(from, to) + VectorAbs(across) * half) + Vector2Int.one };
            Paths.UnionWith(cells.GetCells().Where(c => Area.Contains(c) && !RoadCells.Contains(c)));
        }

        private static Vector2 VectorAbs(Vector2 value) => new(Mathf.Abs(value.x), Mathf.Abs(value.y));

        // Ни стены, ни забора, ни вещи: здесь ходят и ездят
        public bool IsWalkable(Vector2Int cell) => Area.Contains(cell) && !_built.Contains(cell) && !_occupied.Contains(cell);

        public bool IsBuilt(Vector2Int cell) => _built.Contains(cell) || RoadCells.Contains(cell) || Paths.Contains(cell) || Passes.Contains(cell) || ApronCells.Contains(cell);

        // Ничем не занято, хоть и на чужой земле: сюда можно протянуть дорожку
        public bool IsOpen(Vector2Int cell) => Area.Contains(cell) && !IsBuilt(cell) && !_occupied.Contains(cell);

        public bool IsFree(Vector2Int cell) => Owns(cell) && !IsBuilt(cell) && !_occupied.Contains(cell);

        public bool IsFree(RectInt area) => area.GetCells().All(IsFree);

        // Между площадкой и проездом, стоянкой или тротуаром полоса газона. Дорога шире этой полосы, поэтому хватает рамки вокруг
        public bool IsNearRoad(RectInt area, int gap = PlaygroundLawn) {
            RectInt wide = new(area.xMin - gap, area.yMin - gap, area.width + 2 * gap, area.height + 2 * gap);
            return Enumerable.Range(wide.xMin, wide.width).Any(x => RoadCells.Contains(new Vector2Int(x, wide.yMin)) || RoadCells.Contains(new Vector2Int(x, wide.yMax - 1))) ||
                   Enumerable.Range(wide.yMin, wide.height).Any(y => RoadCells.Contains(new Vector2Int(wide.xMin, y)) || RoadCells.Contains(new Vector2Int(wide.xMax - 1, y)));
        }

        // Дорожка подходит к площадке, но не идёт впритирку: между ними тот же газон
        public bool IsNearTrail(RectInt area, int gap = PlaygroundLawn) {
            const float step = 1f;
            foreach (TrailLine trail in Trails) {
                float reach = gap + trail.HalfWidth, length = CityCurve.GetLength(trail.Points);
                Rect wide = new(area.xMin - reach, area.yMin - reach, area.width + 2 * reach, area.height + 2 * reach);
                for (float along = 0f; along < length + step; along += step) {
                    if (wide.Contains(CityCurve.GetPoint(trail.Points, Mathf.Min(along, length)).point)) {
                        return true;
                    }
                }
            }

            return false;
        }

        // Кусты либо смыкаются в ровную изгородь, либо стоят порознь: вплотную со сдвигом они читаются ступенями. Две изгороди рядом не сажают: между ними хотя бы gap клеток
        public bool IsBreakingHedge(Vector2Int position, int gap = 0) {
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            return Objects.Any(o => {
                if (o.Type != FurnitureType.Bush) {
                    return false;
                }

                Vector2Int offset = o.Position - position;
                int across = Mathf.Abs(offset.x), along = Mathf.Abs(offset.y);
                bool isJoined = across == bush.Width && along == 0 || across == 0 && along == bush.Depth || across == bush.Width && along == bush.Depth;
                bool isDoubled = across > bush.Width && across <= bush.Width + gap && along <= bush.Depth;
                return isDoubled || !isJoined && across <= bush.Width && along <= bush.Depth;
            });
        }

        // Изгородь дома не срастается боком с чужой
        private bool IsBesideHedge(Vector2Int position, int gap) {
            FurnitureShape bush = FurnitureShapes.Get(FurnitureType.Bush);
            return Objects.Any(o => o.Type == FurnitureType.Bush && o.Position.x != position.x && Mathf.Abs(o.Position.x - position.x) <= bush.Width + gap && Mathf.Abs(o.Position.y - position.y) <= bush.Depth);
        }

        // Изгородь вдоль экрана. Обрубки короче нескольких кустов не ставятся
        public void AddHedge(int x, IEnumerable<int> rows, int gap = 0, int minBushes = 2) {
            int depth = FurnitureShapes.Get(FurnitureType.Bush).Depth;
            List<FurniturePlan> run = new();
            List<List<FurniturePlan>> runs = new() { run };
            foreach (FurniturePlan bush in rows.Select(y => new FurniturePlan { Type = FurnitureType.Bush, Position = new Vector2Int(x, y) })) {
                if (!IsFree(bush.Footprint) || IsTouchingPavilion(bush.Drawn) || IsBreakingHedge(bush.Position, gap) || gap > 0 && IsBesideHedge(bush.Position, gap)) {
                    continue;
                }

                if (run.Count > 0 && run[^1].Position.y + depth != bush.Position.y) {
                    runs.Add(run = new List<FurniturePlan>());
                }

                run.Add(bush);
            }

            foreach (FurniturePlan bush in runs.Where(r => r.Count >= minBushes).SelectMany(r => r)) {
                AddObject(bush);
            }
        }

        // Граница участка: сплошная, даже если это один куст. С изгородью соседа она может сойтись уступом
        public void AddBorder(int x, IEnumerable<int> rows) {
            foreach (FurniturePlan bush in rows.Select(y => new FurniturePlan { Type = FurnitureType.Bush, Position = new Vector2Int(x, y) })) {
                if (!IsTouchingPavilion(bush.Drawn)) {
                    AddObject(bush);
                }
            }
        }

        // Заслоняет остановку с ларьком или торчит из-за них
        public bool IsTouchingPavilion(RectInt drawn) => Pavilions.Any(p => new RectInt(p.Drawn.xMin - 1, p.Drawn.yMin, p.Drawn.width + 2, p.Drawn.height).Overlaps(drawn));
    }

    // Дорожка: к крыльцу узкая, через двор шире. Мощёная или протоптанная
    public class TrailLine {
        public const float Narrow = 1.1f, Wide = 1.75f;

        public List<Vector2> Points;
        public float HalfWidth;
        public bool IsPaved;

        // Идёт вплотную к бордюру проезда, а не прячется под дорогой
        public bool IsAtKerb;

        // Полоса мощёной площадки: соседние полосы её не удлиняют
        public bool IsPatch;

        public IEnumerable<Vector2Int> GetCells() {
            const float step = 0.5f;
            float length = CityCurve.GetLength(Points);
            int reach = Mathf.CeilToInt(HalfWidth);
            HashSet<Vector2Int> cells = new();
            for (float along = 0f; along <= length; along += step) {
                cells.UnionWith(new RectInt(Vector2Int.RoundToInt(CityCurve.GetPoint(Points, along).point) - Vector2Int.one * reach, Vector2Int.one * (2 * reach + 1)).GetCells());
            }

            return cells;
        }
    }

    // Полоса земли, которая гуще всего посередине
    public struct WornGround {
        // У ограды глубина падает быстро: у клетки с такой в углу ещё бывает земля
        public const float Reach = -0.9f;

        public Vector2 From, To;
        public float Radius;

        // Чужие участки за оградой: там земля быстро сходит на нет
        public List<RectInt> Hedged;

        // Далеко ли точка внутри участка от его края, край неровный
        private static float GetInside(RectInt area, Vector2 point) {
            return Mathf.Min(point.x - area.xMin, area.xMax - 1 - point.x, Mathf.Min(point.y - area.yMin, area.yMax - 1 - point.y)) + 1.7f + (Mathf.PerlinNoise(point.x * 0.4f + 300f, point.y * 0.4f + 300f) - 0.5f) * 3f;
        }

        // Единица на середине, ноль на краю
        public float GetDepth(Vector2 point) {
            Vector2 along = To - From;
            const float fading = 0.6f;
            float part = Mathf.Clamp01(Vector2.Dot(point - From, along) / Mathf.Max(along.sqrMagnitude, 0.01f));
            return 1f - (From + along * part - point).magnitude / Radius - Hedged.Sum(h => Mathf.Max(0f, GetInside(h, point)) * fading);
        }
    }

    // Дорога любой формы в клетках. Рисуется по пикселям, поэтому может идти под любым углом
    public class RoadLine {
        public List<Vector2> Points;
        public float Width;

        // С бордюром и тротуарами, иначе по краям обочина
        public bool HasSidewalks;

        // Асфальт у дома: бордюр есть, тротуаров нет
        public bool IsDrive;

        // Асфальт без бордюра с обочинами: улица частного сектора, подъезд к гаражам
        public bool IsRough;
        public bool HasMarking;

        // С какой стороны тротуар у улицы без бордюров. Одна на всю улицу, в каждой клетке карты
        public int WalkSide = 1;

        // Улица старого центра: от бордюра до домов плитка
        public bool IsCentral;

        // Сплошная площадка перед гаражами, без колеи
        public bool IsYard;

        // Беговая дорожка с красным покрытием
        public bool IsTrack;

        // Общий проезд двора: каждый подъезд уже стоит у него
        public bool IsCourt;

        // Земля, которую обходит проезд двора. Пусто, если он прямой
        public RectInt CourtGround {
            get {
                (Vector2 min, Vector2 max) = CityCurve.GetBounds(Points);
                int half = Mathf.CeilToInt(Width / 2f);
                RectInt ground = new(Mathf.CeilToInt(min.x) + half, Mathf.CeilToInt(min.y), Mathf.FloorToInt(max.x - min.x) - 2 * half, Mathf.FloorToInt(max.y - min.y) - half);
                return IsCourt && ground is { width: > 0, height: > 0 } ? ground : default;
            }
        }

        // Стоянка сбоку от проезда
        public bool IsPocket;

        // Подъезд к гаражам: столбов вдоль него нет
        public bool IsLane;
        public string Name;

        // Какая это улица или проезд города. Пусто, если дорогу проложил сам кусок
        public CityStreet Street;
        public CityDrive Drive;

        // Трещины и заплаты улицы не зависят от того, какой её кусок загружен: номер узора и сколько отрезано от её начала
        public const int PatternPeriod = 360;
        public int Pattern;
        public int Skipped;

        public const float ShoulderWidth = 0.7f;

        // Газон между бордюром и тротуаром и сам тротуар
        private const float LawnWidth = 3f, SidewalkWidth = 4f;
        public float Lawn = LawnWidth, Sidewalk = SidewalkWidth;

        public RoadLine Clone() => (RoadLine)MemberwiseClone();

        public bool IsPaved => HasSidewalks || IsDrive || IsRough;

        // Настоящая улица, а не проезд во дворе
        public bool IsStreet => !IsDrive && !IsLane && !IsYard;

        // От середины до внешнего края
        public float Reach => Width / 2f + (HasSidewalks ? Lawn + Sidewalk : ShoulderWidth);
    }

    // Прямой кусок забора вдоль улицы. Цвет — как в стиле дома, которому он принадлежит.
    // Проём в заборе. Закрытая створка — препятствие, у открытой занята только клетка у петли
    public class GatePlan {
        // Дерево, зелёный и белый: в том же порядке заборы в конфиге
        public const int Kinds = 3;
        private const int Leaf = 4, Steps = 4, LeafDepth = 2;

        public RectInt Area;
        public bool IsCar, IsOpen;
        public PlacedHouse Owner;

        // К чьему дому открывается, если забор владельца зашёл на чужую межу
        public PlacedHouse Yard;
        public FurniturePlan Item;

        // Створка открывается к дому: где он ниже забора, вниз по экрану. Ворота такими не нарисованы. У самого дома створка легла бы на ступени
        public bool CanOpen => IsDown ? !IsCar : IsCar || ToHouse >= Leaf + Steps || !IsAtDoor;

        public FurnitureType Type => (IsCar, IsOpen) switch {
            (true, true) => FurnitureType.CarGateOpen,
            (true, false) => FurnitureType.CarGateClosed,
            (false, true) => IsDown ? FurnitureType.WicketOpenDown : FurnitureType.WicketOpen,
            _ => FurnitureType.WicketClosed
        };

        // Над чем висит створка
        public RectInt Swing => new(Area.xMin, IsDown ? Area.y - LeafDepth : Area.yMax, Area.width, LeafDepth);

        // Проём со столбами и створкой: это игрок должен видеть
        public RectInt View => new(Area.xMin - 1, IsDown ? Swing.yMin : Area.y, Area.width + 2, IsDown ? LeafDepth + 3 : Leaf);

        // У самых ступеней не встанет и закрытая
        public bool IsAtSteps => !Owner.IsStreetOnNorth && ToHouse is >= 0 and <= Steps;

        private bool IsDown => ToHouse < 0;

        private bool IsAtDoor => House.Plan.Passages.Any(p => p.IsEntrance && House.Position.x + p.Area.xMin - 1 < Area.xMax && House.Position.x + p.Area.xMax + 1 > Area.xMin);

        private PlacedHouse House => Yard ?? Owner;

        // Клеток от забора до фасада. Меньше нуля, если забор за домом
        private int ToHouse => House.Area.yMin - Area.y;
    }

    public class FencePlan {
        public RectInt Area;
        public PlacedHouse Owner;
    }

    // Чем живут хозяева: из этого следует всё, что стоит во дворе
    public enum YardCharacter {
        Flowers,
        Gardener,
        Family,
        Neglected
    }

    public class PlacedHouse {
        // Стены и крыша нарисованы поверх стольких клеток за домом
        public const int RoofHeight = 8;

        public HousePlan Plan;
        public Vector2Int Position;

        // Как у FurniturePlan
        public int Id;

        // С какой стороны от дома его улица
        public Side Street;

        // Участок вместе с домом
        public RectInt Plot;

        // Огороженный участок школы или детского сада, у остальных пустой
        public RectInt Grounds;

        public string StreetName;
        public int Number;

        // Какой по счёту стиль из конфига, по кругу
        public int StyleNumber;

        public YardCharacter Yard;

        // Какой по счёту забор из тех, что есть у стилей частных домов
        public int FenceNumber;

        // Козырёк на столбах есть не у всех
        public bool HasCanopy;

        // Комната, в которой начинают поселенцы
        public RoomPlan GetStartRoom() => Plan.Rooms.Find(r => r.Type == RoomType.LivingRoom) ?? Plan.Rooms[0];

        // Дверь смотрит на нас, если улица не позади дома
        public bool IsStreetOnNorth => Street == Side.North;

        public RectInt Area => new(Position, Plan.Size);

        // Вместе с полосой у боковых подъездов и магазина напротив них
        public RectInt AreaWithPorches {
            get {
                int GetStrip(Side side) => Plan.Passages.Any(p => p.IsEntrance && p.Outside == side) ? EndOnApartmentSection.PorchStrip : 0;
                int west = GetStrip(Side.West);
                return new RectInt(Position - Vector2Int.right * west, Plan.Size + Vector2Int.right * (west + GetStrip(Side.East)));
            }
        }

        // Дом вместе с крышей, которая закрывает двор за ним
        public RectInt Drawn => new(Position, Plan.Size + Vector2Int.up * (RoofHeight + Lift));

        // На сколько клеток крыша нарисована выше обычной
        public int Lift => (Plan.AllStoreys.Count() - 1) * Storeys.Height;
    }
}
