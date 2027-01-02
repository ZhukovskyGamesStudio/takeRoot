using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // План дома в клетках: из него потом ставятся стены, полы, двери и мебель. Одна клетка — полметра
    public class HousePlan {
        private const int LiftClearDepth = 3;

        public readonly List<RoomPlan> Rooms = new();
        public readonly List<PassagePlan> Passages = new();
        public readonly List<FurniturePlan> Furniture = new();
        public readonly List<WindowPlan> Windows = new();
        // Боковых стен не видно, окна в них не нарисованы, но свет через них проходит
        public readonly List<RectInt> SideWindows = new();

        // Лампы под потолком там, куда не доходит дневной свет
        public readonly List<Vector2Int> CeilingLamps = new();

        // Левые клетки окон фасада, если они на всех этажах друг под другом
        public IReadOnlyList<int> FrontWindows;
        public readonly List<WallItemPlan> WallItems = new();
        public readonly List<BalconyPlan> Balconies = new();

        // Чего в доме нет, то null
        public WiringPlan Wiring;
        public PlumbingPlan Plumbing;

        // Отопление, стоки, газ и связь
        public readonly List<HouseNetwork> Networks = new();
        public readonly List<FloorPipe> FloorPipes = new();

        // Только у первого этажа
        public readonly List<HouseInlet> Inlets = new();

        // Готовят на газе
        public bool HasGas;
        public readonly HashSet<Vector2Int> Walls = new();
        public Vector2Int Size;
        public HouseScheme Scheme;

        // Этаж над этим и лестницы туда. На верхнем этаже на их месте проёмы в полу
        public HousePlan Upper;
        public readonly List<StairsPlan> Stairs = new(), StairsBelow = new();

        // Подвал, этаж −1. Клетки те же, что у дома: стена подвала стоит ровно под стеной первого этажа. Нет подвала — null.
        // В AllStoreys он не входит, его марш наверх лежит в Stairs подвала и в StairsBelow первого этажа
        public HousePlan Basement;
        public bool IsBasement;

        // У подвала: прямой проход вдоль всего дома, где идут магистрали. Его дальняя стена глухая и пустая, а у дома торцом — боковая, что напротив подъездов
        public RectInt Mains;

        // Трубы и кабели подвала, которые видно и в мире, и в линзе
        public readonly List<BasementPipe> Pipes = new();

        // Кто живёт в этой квартире или доме. У дома с квартирами у каждой свои хозяева, они записаны в комнатах
        public Household Household;

        // У отдельной квартиры: весь дом вокруг неё, чтобы стена к соседям не считалась наружной
        public RectInt? Surroundings;

        // У отдельной квартиры: клетки, которые закрывает лестница подъезда. Поставленное там было бы разрезано её площадкой
        public RectInt BehindStairs;

        // Стена, в которой подъезды: у дома торцом к нам это длинная боковая
        public Side Entrances = Side.South;
        public bool IsEndOn => Entrances is Side.West or Side.East;

        // Подъезды с дальней от нас стороны, к нам дом обращён комнатами
        public bool IsFromBehind => Entrances == Side.North;

        // Два-три этажа под шатровой крышей, остальные дома с подъездами — пятиэтажки
        public bool IsLowRise;

        // Девятиэтажка с лифтом
        public bool IsTall;
        public int SectionLength;

        public bool IsApartments => Scheme == HouseScheme.Apartments;

        public bool IsShop => Scheme == HouseScheme.Shop || IsSupermarket;

        // Отдельное здание с большим залом и стоянкой
        public bool IsSupermarket => Scheme == HouseScheme.Supermarket;

        // Гаражи, будки и магазины: ничей двор, плоская крыша, номера нет
        public bool IsUtility => Scheme is HouseScheme.Garages or HouseScheme.Transformer or HouseScheme.HeatPoint || IsShop || IsSheds;

        // Дощатые клети в ряд
        public bool IsSheds => Scheme == HouseScheme.Sheds;
        public bool IsSchool => Scheme == HouseScheme.School;

        // Школа и детский сад: свой огороженный участок, никто не живёт
        public bool IsPublic => IsSchool || Scheme == HouseScheme.Kindergarten;
        public bool IsPrivate => !IsApartments && !IsUtility && !IsPublic;
        public IEnumerable<StairsPlan> AllStairs => Stairs.Concat(StairsBelow);

        // Снизу вверх, начиная с этого
        public IEnumerable<HousePlan> AllStoreys {
            get {
                for (HousePlan plan = this; plan != null; plan = plan.Upper) {
                    yield return plan;
                }
            }
        }

        // Здесь и в проверках ниже без лямбд: их зовут сотни тысяч раз, и каждая выделяла бы память
        public RoomPlan GetRoom(Vector2Int cell) {
            foreach (RoomPlan room in Rooms) {
                if (room.Cells.Contains(cell)) {
                    return room;
                }
            }

            return null;
        }

        public bool IsInside(Vector2Int cell) => Walls.Contains(cell) || IsFloor(cell) || Surroundings?.Contains(cell) == true;

        // Стены — всё, что вплотную окружает комнаты
        public void BuildWalls() {
            HashSet<Vector2Int> floor = new(Rooms.SelectMany(r => r.Cells).Concat(Passages.SelectMany(p => p.Area.GetCells())));
            foreach (Vector2Int cell in Rooms.SelectMany(r => r.Cells).ToList()) {
                for (int x = -1; x <= 1; x++) {
                    for (int y = -1; y <= 1; y++) {
                        Vector2Int neighbour = cell + new Vector2Int(x, y);
                        if (!floor.Contains(neighbour)) {
                            Walls.Add(neighbour);
                        }
                    }
                }
            }
        }

        public bool IsFloor(Vector2Int cell) => GetRoom(cell) != null || IsPassage(cell);

        // Прямоугольные части дома вместе со стенами: у каждой своя крыша. Стена между домом и пристройкой принадлежит дому. Первая часть — сам дом
        public List<RectInt> GetBlocks() {
            if (IsUtility) {
                return new List<RectInt> { new(Vector2Int.zero, Size) };
            }

            ILookup<bool, RoomPlan> rooms = Rooms.ToLookup(r => r.Type is RoomType.Workshop or RoomType.Porch or RoomType.Gym);
            List<RoomPlan> main = rooms[false].ToList();
            RectInt house = new() {
                min = new Vector2Int(main.Min(r => r.Bounds.xMin), main.Min(r => r.Bounds.yMin)) - Vector2Int.one,
                max = new Vector2Int(main.Max(r => r.Bounds.xMax), main.Max(r => r.Bounds.yMax)) + Vector2Int.one
            };
            List<RectInt> blocks = new() { house };
            foreach (RoomPlan annex in rooms[true]) {
                bool isOnRight = annex.Bounds.xMin >= house.xMax;
                blocks.Add(new RectInt(annex.Bounds.xMin - (isOnRight ? 0 : 1), annex.Bounds.yMin - 1, annex.Bounds.width + 1, annex.Bounds.height + 2));
            }

            return blocks;
        }

        // В мастерскую заезжают по бетонной дорожке, остальные входы с крыльцом
        public bool IsWorkshopEntrance(PassagePlan passage) {
            return passage.IsEntrance && passage.Area.GetCells().Any(c => GetRoom(c + Vector2Int.up)?.Type == RoomType.Workshop || GetRoom(c + Vector2Int.down)?.Type == RoomType.Workshop);
        }

        // В этой клетке стены окно или витрина
        // Место перед дверями лифта, где ничего не стоит
        public IEnumerable<RectInt> LiftEntrances => WallItems.Where(w => w.Type == WallItemType.LiftDoors)
            .Select(w => new RectInt(w.Position.x, w.Position.y - LiftClearDepth, WallItemShapes.Get(w.Type).Width, LiftClearDepth));

        public bool IsUnderWindow(Vector2Int cell) => Windows.Any(w => cell.y == w.Position.y && cell.x >= w.Position.x && cell.x < w.Position.x + WindowPlan.Width) || SideWindows.Any(w => w.Contains(cell));

        public bool IsPassage(Vector2Int cell) {
            foreach (PassagePlan passage in Passages) {
                if (passage.Area.Contains(cell)) {
                    return true;
                }
            }

            return false;
        }
    }

    public class RoomPlan {
        public RoomType Type;
        public HashSet<Vector2Int> Cells;
        public RectInt Bounds;

        // Номер квартиры, 0 — общее место или отдельный дом
        public int Flat;

        // Чья это комната и какая у квартиры отделка: номер стиля в конфиге. Имеют смысл, если Flat не ноль
        public Household Household;
        public int Style;

        // Магазин на первом этаже жилого дома
        public bool IsInShop;

        // Пол выбирает FloorPlanner. None — такой, как записано в стиле дома
        public FloorType Floor;

        public RoomPlan(RoomType type, IReadOnlyCollection<RectInt> parts) {
            Type = type;
            Cells = parts.SelectMany(p => p.GetCells()).ToHashSet();
            Bounds = new RectInt {
                min = new Vector2Int(parts.Min(p => p.xMin), parts.Min(p => p.yMin)),
                max = new Vector2Int(parts.Max(p => p.xMax), parts.Max(p => p.yMax))
            };
        }
    }

    // Проём в стене: с дверью или просто арка
    public class PassagePlan {
        public RectInt Area;
        public bool HasDoor;

        // Какая дверь стоит и какой по счёту её рисунок
        public FurnitureType Door = FurnitureType.Door;
        public int DoorView;

        // Вторая створка двойных дверей
        public bool IsMirrored;
        public bool IsEntrance;
        public bool IsToShop => Door is FurnitureType.ShopDoor or FurnitureType.SideShopDoor;

        // У входа: с какой стороны от него улица
        public Side Outside = Side.South;

        // Выход на балкон: стеклянная дверь, нарисованная вместе с окнами
        public bool IsToBalcony;

        public bool IsInHorizontalWall => Area.height == 1 && Area.width > 1;

        // Место перед входом: на depth клеток от стены, с каждого бока шире проёма на margin
        public RectInt GetApproach(int depth, int margin = 0) => Outside switch {
            Side.North => new RectInt(Area.xMin - margin, Area.yMax, Area.width + 2 * margin, depth),
            Side.West => new RectInt(Area.xMin - depth, Area.yMin - margin, depth, Area.height + 2 * margin),
            Side.East => new RectInt(Area.xMax, Area.yMin - margin, depth, Area.height + 2 * margin),
            _ => new RectInt(Area.xMin - margin, Area.yMin - depth, Area.width + 2 * margin, depth)
        };
    }

    // Лестница между этажами: прямой марш вдоль дальней стены, приставная или два марша вглубь с площадкой
    public class StairsPlan {
        public const int Width = 7, Depth = 3;

        public RectInt Area;
        public bool IsRisingRight;

        // Приставная лестница в погреб под люком в полу: занимает LadderSize клеток
        public bool IsLadder;
        public static readonly Vector2Int LadderSize = new(2, 2);

        // Два марша рядом: по одному поднимаются от нас к площадке у дальней стены, по другому возвращаются уже на следующий этаж.
        // На всех этажах лестница на одном месте. IsRisingRight — первый марш слева
        public bool IsDouble;
        public const int DoubleDepth = 7, NarrowWidth = 5, WideWidth = 7;

        // За площадкой, которая не доходит до стены, её всё равно не видно
        private const int HiddenBehind = 2;

        // Вместе со срезанной стеной над площадкой. В школе и детском саду стена над ней настоящая
        public const int CoveredBehind = 5;

        // В этих рядах за лестницей поселенца из-за неё не видно
        public int RowsBehind => Area.width == NarrowWidth ? CoveredBehind - 1 : Storeys.Height / 2;

        // На марш вдоль стены заходят сбоку, посередине его ширины, на двойной — спереди
        public Vector2Int Foot => IsDouble ? GetLane(IsRisingRight) : new Vector2Int(IsRisingRight ? Area.xMin - 1 : Area.xMax, Area.yMin + 1);
        public Vector2Int Top => IsDouble ? GetLane(!IsRisingRight) : new Vector2Int(IsRisingRight ? Area.xMax : Area.xMin - 1, Area.yMin + 1);

        public bool IsHidingWall(int wallY) => !IsLadder && wallY >= Area.yMax && wallY <= Area.yMax + (IsDouble ? HiddenBehind : 0);

        private Vector2Int GetLane(bool isLeft) {
            int left = Area.xMin + (Area.width - Storeys.LanesDistance - 1) / 2;
            return new Vector2Int(isLeft ? left : left + Storeys.LanesDistance, Area.yMin - 1);
        }
    }

    public class FurniturePlan {
        public FurnitureType Type;
        public Vector2Int Position;

        // Постоянный номер вещи на улице: номер куска города и номер внутри него. Ноль, пока кусок не готов
        public int Id;
        public bool IsMirrored;
        public Side Wall;

        // Какой по счёту рисунок, если их несколько
        public int View;

        // На сколько клеток вправо сдвинут рисунок. Само место прежнее
        public float Shift;

        // И на сколько поднят: оградка палисадника стоит у самого края дорожки
        public float Lift;

        public RectInt Footprint => FurnitureShapes.Get(Type).GetFootprint(Position);

        // Вместе с тем, что рисунок закрывает позади
        public RectInt Drawn => new(Footprint.position, new Vector2Int(Footprint.width, Mathf.CeilToInt(FurnitureShapes.Get(Type).Height)));
    }

    // Балкон у передней стены. Position — левая из клеток стены за ним, стоят на ряду клеток перед ней
    public class BalconyPlan {
        public const int Width = 6;

        public Vector2Int Position;

        public bool IsDoorOnRight;

        // Какой по счёту рисунок из конфига
        public int View;

        public RectInt Floor => new(Position + Vector2Int.down, new Vector2Int(Width, 1));
    }

    // Окно в наружной стене. Position — левая из клеток стены под ним
    public class WindowPlan {
        public const int Width = 3;

        public Vector2Int Position;
        public bool IsSeenFromOutside;
        public CurtainsType Curtains;
    }

    // Предмет на стене. Position — левая из клеток стены под ним
    public class WallItemPlan {
        public WallItemType Type;
        public Vector2Int Position;
    }

    public enum CurtainsType {
        None,
        Open,
        Closed
    }

    public enum RoomType {
        Hall,
        LivingRoom,
        Kitchen,
        Bedroom,
        Study,
        Bathroom,
        Pantry,
        Workshop,
        Landing,
        Stairwell,
        Tambour,
        Porch,
        Garage,
        Transformer,
        Shop,
        Storeroom,
        StaffRoom,
        Shed,
        Corridor,
        Vestibule,
        Classroom,
        Toilets,
        Canteen,
        CanteenKitchen,
        Gym,
        ChangingRoom,
        Library,
        Playroom,
        Dormitory,
        Cloakroom,
        MusicHall,
        MedicalRoom,
        Laundry,
        LiftShaft,
        HeatPoint,

        // Подвал: проход с магистралями, узел ввода воды и тепла, электрощитовая со связью, кладовые жильцов, погреб частного дома
        BasementPassage,
        BasementUtility,
        BasementSwitchroom,
        BasementStorage,
        Cellar,
        Toilet = 250
    }

    public enum Side {
        None,
        North,
        South,
        West,
        East
    }

    public static class SideExtensions {
        public static Vector2Int GetDirection(this Side side) => side switch { Side.North => Vector2Int.up, Side.West => Vector2Int.left, Side.East => Vector2Int.right, _ => Vector2Int.down };
        public static Side GetOpposite(this Side side) => side switch { Side.North => Side.South, Side.West => Side.East, Side.East => Side.West, _ => Side.North };
    }

    public static class RectIntExtensions {
        public static RectCells GetCells(this RectInt rect) => new(rect);
    }

    // Клетки прямоугольника столбцами. Структура, чтобы foreach не выделял память
    public readonly struct RectCells : IEnumerable<Vector2Int> {
        private readonly RectInt _rect;

        public RectCells(RectInt rect) {
            _rect = rect;
        }

        public Enumerator GetEnumerator() => new(_rect);
        IEnumerator<Vector2Int> IEnumerable<Vector2Int>.GetEnumerator() => GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public struct Enumerator : IEnumerator<Vector2Int> {
            private readonly int _yMin, _xMax, _yMax;
            private int _x, _y;

            public Enumerator(RectInt rect) {
                _yMin = rect.yMin;
                _xMax = rect.xMax;
                _yMax = rect.yMax;
                _x = _yMin < _yMax ? rect.xMin : _xMax;
                _y = _yMin - 1;
            }

            public Vector2Int Current => new(_x, _y);
            object IEnumerator.Current => Current;

            public bool MoveNext() {
                _y++;
                if (_y >= _yMax) {
                    _y = _yMin;
                    _x++;
                }

                return _x < _xMax;
            }

            public void Reset() => throw new System.NotSupportedException();
            public void Dispose() { }
        }
    }
}
