using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Где на листе труб какой кусок. Лист рисует Tools/ArtGeneration/pipes.py: менять вместе. Всё в пикселях, y листа сверху вниз
    public static class PipeSheet {
        public const int Cell = 24, LongStrip = 192, TallStrip = 168;
        private const int BlockWidth = 256, BlockHeight = 168, Columns = 4, CommonY = BlockHeight * 5;

        // Радиус трубы и колена у каждого вида, в том же порядке, что на листе
        private static readonly (int Radius, int Bend)[] Sizes = {
            (6, 11), (6, 11), (4, 9), (4, 9), (3, 7), (3, 7), (4, 9), (3, 7), (4, 9), (3, 7), (5, 8), (4, 7), (3, 6), (5, 8), (4, 7), (4, 7), (3, 6), (6, 0), (2, 6), (2, 6)
        };

        // Задвижка со штурвалом и краны: у лежащей трубы и у стояка. Ось трубы — по GateAxis от низа рисунка
        public static readonly RectInt Gate = new(0, CommonY, 32, 48), LevelTap = new(32, CommonY + 20, 32, 24), UprightTap = new(64, CommonY + 12, 32, 24);
        public const int GateAxis = 16;

        // Стойка на стене, тяга подвеса, полка под трубами с торцом, крепление тяги к потолку
        public static readonly RectInt Rail = new(96, CommonY, 6, TallStrip), Rod = new(104, CommonY, 2, TallStrip), ShelfEnd = new(110, CommonY, 1, 5), Shelf = new(144, CommonY + 112, LongStrip, 5), RodPlate = new(110, CommonY + 8, 8, 6);
        public static readonly RectInt Shadow = new(144, CommonY, LongStrip, 48);

        public static int GetRadius(PipeLook look) => Sizes[(int)look].Radius;
        public static int GetBend(PipeLook look) => Sizes[(int)look].Bend;

        public static bool HasSockets(PipeLook look) => look is >= PipeLook.SewerBig and <= PipeLook.PaintedIronThin;
        public static bool HasRings(PipeLook look) => look <= PipeLook.ReturnThin;
        public static bool IsReturn(PipeLook look) => look is PipeLook.Return or PipeLook.ReturnMiddle or PipeLook.ReturnThin;
        public static bool IsCable(PipeLook look) => look >= PipeLook.Tray;

        // Полоса трубы от начала from длиной length: вдоль стены отсчёт слева, у остальных сверху
        public static RectInt GetStrip(PipeLook look, PipeAxis axis, int from, int length) {
            Vector2Int block = GetBlock(look);
            return axis switch {
                PipeAxis.Across => new RectInt(block.x + Cell * 2 + from, block.y, length, Cell),
                PipeAxis.Deep => new RectInt(block.x, block.y + from, Cell, length),
                _ => new RectInt(block.x + Cell, block.y + from, Cell, length)
            };
        }

        public static RectInt GetPart(PipeLook look, PipePart part) {
            const int row = 8;
            Vector2Int block = GetBlock(look);
            return new RectInt(block.x + Cell * (2 + (int)part % row), block.y + Cell * (1 + (int)part / row), Cell, Cell);
        }

        // Чей это кусок листа. axis — у полосы её направление, у остальных деталей пусто. Общие детали ничьи
        public static bool TryGetLook(RectInt source, out PipeLook look, out PipeAxis? axis) {
            look = (PipeLook)(source.y / BlockHeight * Columns + source.x / BlockWidth);
            Vector2Int place = source.position - GetBlock(look);
            axis = place.x < Cell ? PipeAxis.Deep : place.x < Cell * 2 ? PipeAxis.Up : place.y < Cell ? PipeAxis.Across : null;
            return source.y < CommonY;
        }

        // Кусок, который у каждого направления свой: первым идёт тот, что вдоль стены
        public static PipePart GetPart(PipePart first, PipeAxis axis) => first + (int)axis;

        // Открытые трубы подвала. В девятиэтажках канализация пластиковая, в домах постарше чугунная
        public static IEnumerable<(BasementPipe, PipeLook)> GetLooks(HousePlan basement) {
            bool isOld = basement.IsApartments && !basement.IsTall;
            return basement.Pipes.Where(p => !p.IsBuried).Select(p => (p, GetLook(p, isOld)));
        }

        public static PipeLook GetLook(BasementPipe pipe, bool isOld) {
            bool isBig = pipe.Thickness == PipeThickness.Big, isMiddle = pipe.Thickness == PipeThickness.Middle;
            int side = pipe.IsReturn ? 1 : 0;
            return pipe.Kind switch {
                NetworkKind.Heat => (isBig ? PipeLook.Supply : isMiddle ? PipeLook.SupplyMiddle : PipeLook.SupplyThin) + side,
                NetworkKind.HotWater => isBig || isMiddle ? PipeLook.Hot : PipeLook.HotThin,
                NetworkKind.ColdWater => isBig || isMiddle ? PipeLook.Cold : PipeLook.ColdThin,
                NetworkKind.Sewer or NetworkKind.Storm => isBig ? isOld ? PipeLook.IronBig : PipeLook.SewerBig : isMiddle ? isOld ? PipeLook.Iron : PipeLook.Sewer : PipeLook.SewerThin,
                NetworkKind.Gas => PipeLook.HotThin,
                _ => isBig || isMiddle ? PipeLook.Tray : pipe.Kind == NetworkKind.Telecom ? PipeLook.CableGrey : PipeLook.Cable
            };
        }

        private static Vector2Int GetBlock(PipeLook look) => new((int)look % Columns * BlockWidth, (int)look / Columns * BlockHeight);
    }

    // Виды труб в том порядке, в каком они лежат на листе
    public enum PipeLook {
        Supply,
        Return,
        SupplyMiddle,
        ReturnMiddle,
        SupplyThin,
        ReturnThin,
        Cold,
        ColdThin,
        Hot,
        HotThin,
        SewerBig,
        Sewer,
        SewerThin,
        IronBig,
        Iron,

        // Чугун, крашенный вместе со стеной квартиры
        PaintedIron,
        PaintedIronThin,
        Tray,
        Cable,
        CableGrey
    }

    public enum PipeAxis {
        // Вдоль стены, вглубь и вверх
        Across,
        Deep,
        Up
    }

    // Клетки блока по порядку
    public enum PipePart {
        // Колена: вправо-вверх, влево-вверх, вправо-вниз, влево-вниз. Сначала с ногой вверх, потом вглубь
        ElbowUp,
        ElbowDeep = 4,

        // Из ближней трубы вверх и из дальней вниз
        TurnUp = 8,
        TurnDown,

        // Обе ноги на экране идут вниз или вверх
        CapTop,
        CapBottom,
        Joint,
        Clamp = 15,
        Tee = 18,
        PlugLeft = 21,
        PlugRight,
        Cleanout,
        WallHole,
        CeilingHole,
        FloorHole,

        // Стена справа и слева от трубы
        SideHoleRight,
        SideHoleLeft,

        // Красная или синяя метка отопления
        Ring,

        // Срез стояка вровень со срезанной стеной
        CutTop = 32,

        // Гильза в ближней стене
        FrontHole,

        // Коробка на развилке кабеля
        Box,

        // Кольцо на полу, если труба приходит к нему от зрителя
        FloorHoleFar
    }

    // Кусок листа на карте дома
    public class PipePiece {
        public RectInt Source;

        // Левый нижний пиксель, 32 на клетку
        public Vector2Int Target;

        // На какой глубине стоит, в пикселях: по ней решается, кто кого закрывает
        public int Depth;
        public PipeRank Rank;
        public PipeGroup Group;
    }

    // Отвесный на экране кусок трубы или её кран, в пикселях
    public class PipeColumn {
        public PipeLook Look;
        public RectInt Area;
        public bool IsTap;
    }

    // Что рисуется позже, то лежит выше
    public enum PipeRank {
        Shadow,
        Support,
        Hole,
        Run,
        Elbow,
        Tee,
        Joint,
        Clamp,
        Tap
    }

    // Куски, которые гаснут вместе: перед одной и той же стеной одной и той же комнаты. Без стены Wall пустой
    public readonly struct PipeGroup : IEquatable<PipeGroup> {
        public readonly int From, Row;
        public readonly bool IsOnFloor;
        public readonly int? Wall;
        public readonly RoomPlan Behind;

        // Клетки стены, вместе с которой гаснет вся сетка. Пусто — стена прямо над ней
        public readonly (int Left, int Width)? Span;

        public PipeGroup(int from, int row, int? wall, RoomPlan behind, bool isOnFloor = false, (int, int)? span = null) {
            From = from;
            Row = row;
            Wall = wall;
            Behind = behind;
            IsOnFloor = isOnFloor;
            Span = span;
        }

        public bool Equals(PipeGroup other) => From == other.From && Row == other.Row && Wall == other.Wall && Behind == other.Behind && IsOnFloor == other.IsOnFloor && Span == other.Span;
        public override bool Equals(object other) => other is PipeGroup group && Equals(group);
        public override int GetHashCode() => HashCode.Combine(From, Row, Wall, Behind, IsOnFloor, Span);
    }
}
