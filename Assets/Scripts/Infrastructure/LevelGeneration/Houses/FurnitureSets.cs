using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Готовые наборы: предметы, которые имеют смысл только вместе, и место, с которого ими пользуются
    public static class FurnitureSets {
        public static readonly FurnitureType[] SideSofas = { FurnitureType.SofaSide1, FurnitureType.SofaSide2 };
        private static readonly FurnitureType[] SideDesks = { FurnitureType.OfficeTable4, FurnitureType.OfficeTable5 };
        private static readonly FurnitureType[] FrontDesks = { FurnitureType.OfficeTable1, FurnitureType.OfficeTable2, FurnitureType.OfficeTable3 };

        // От дивана до телевизора полтора-два с половиной метра
        private const int MinDistanceToTv = 3, MaxDistanceToTv = 5;
        private const int TvDepth = 2, SofaDepth = 2;

        // Один предмет спиной к дальней стене
        public static FurnitureGroup AtBackWall(FurnitureType type) {
            return new FurnitureGroup().Add(type, 0, 0, Side.North).KeepClear(0, -1, FurnitureShapes.Get(type).Width);
        }

        // Один предмет спиной к боковой стене
        public static FurnitureGroup AtSideWall(FurnitureType type) {
            return new FurnitureGroup().Add(type, 1, 0, Side.East).KeepClear(0, 0, 1, FurnitureShapes.Get(type).Depth);
        }

        // Шкаф боком: дверцы распахиваются, и мимо него ещё надо пройти
        public static FurnitureGroup SideWardrobe() {
            return new FurnitureGroup().Add(FurnitureType.WardrobeSide, 2, 0, Side.East).KeepClear(0, 0, 2, 3);
        }

        // Ящики и коробки ставят к боковой стене вплотную друг к другу, подойти можно со стороны комнаты
        public static FurnitureGroup InCorner(FurnitureType type) {
            FurnitureShape shape = FurnitureShapes.Get(type);
            return new FurnitureGroup().Add(type, 0, 0, Side.West).KeepClear(shape.Width, 0, 1, shape.Depth);
        }

        // Ящики на поддонах: длинный ряд или два коротких, чтобы в середине не остался недоступный. Спереди проходит тележка, с боков человек
        public static FurnitureGroup Pallet(Random random) {
            FurnitureGroup group = new();
            int rows = random.Range(1, 2), columns = rows == 2 ? 2 : random.Range(2, 4);
            for (int row = 0; row < rows; row++) {
                int first = row == 0 ? random.Range(0, 1) : 0, last = row == 0 ? columns - random.Range(0, 1) : columns;
                for (int column = first; column < Mathf.Max(first + 1, last); column++) {
                    group.Add(FurnitureType.HumanCrate, column * 2, row);
                }
            }

            return group.KeepClear(0, -2, columns * 2, 2).KeepClear(-1, 0, 1, rows).KeepClear(columns * 2, 0, 1, rows);
        }

        public static FurnitureGroup Flat(FurnitureType type) => new FurnitureGroup().Add(type);

        // Диван напротив телевизора, а в глубокой комнате посередине, лицом к нему
        public static FurnitureGroup SofaAndTv(RoomPlan room, FurnitureType? rug, bool hasTable) {
            int distance = Mathf.Clamp(room.Bounds.height - TvDepth - SofaDepth, MinDistanceToTv, MaxDistanceToTv);
            if (room.Bounds.height > TvDepth + MaxDistanceToTv + SofaDepth) {
                distance = MaxDistanceToTv - 1;
            }

            FurnitureGroup group = new FurnitureGroup()
                .Add(FurnitureType.TvTableBack, 0, 0, Side.South)
                .Add(FurnitureType.SofaFront, 0, TvDepth + distance)
                .KeepClear(0, TvDepth, 4, distance);
            if (hasTable) {
                group.Add(FurnitureType.CoffeeTable, 1, TvDepth + distance - 2);
            }

            return AddRug(group, rug, 0, TvDepth + distance - 3);
        }

        // Телевизор у дальней стены, диван у боковой
        public static FurnitureGroup SofaByTv(Random random, FurnitureType? rug, bool hasTable) {
            FurnitureGroup group = new FurnitureGroup()
                .Add(FurnitureType.TvTable, 2, 5, Side.North)
                .Add(random.Pick(SideSofas), 6, 0, Side.East)
                .KeepClear(2, 1, 4, 4);
            if (hasTable) {
                group.Add(FurnitureType.CoffeeTable, 3, 1);
            }

            return AddRug(group, rug, 2, 0);
        }

        // Стенка во всю дальнюю стену, диван сбоку от неё
        public static FurnitureGroup SofaByWallUnit(Random random, FurnitureType? rug, bool hasTable) {
            FurnitureGroup group = new FurnitureGroup()
                .Add(FurnitureType.WallUnit, 0, 5, Side.North)
                .Add(random.Pick(SideSofas), 6, 0, Side.East)
                .KeepClear(1, 1, 5, 4);
            if (hasTable) {
                group.Add(FurnitureType.CoffeeTable, 3, 1);
            }

            return AddRug(group, rug, 2, 0);
        }

        // Большой ковёр шириной с диван, маленький по его середине
        private static FurnitureGroup AddRug(FurnitureGroup group, FurnitureType? rug, int x, int y) {
            return rug == null ? group : group.Add(rug.Value, rug == FurnitureType.Carpet ? x + 1 : x, y);
        }

        // Плита, столешница с мойкой и холодильник в одном углу: рабочий треугольник, как в любой кухне
        public static FurnitureGroup KitchenLine() {
            return new FurnitureGroup()
                .Add(FurnitureType.KitchenStove, 0, 3, Side.North)
                .Add(FurnitureType.Kitchen, 2, 2, Side.North)
                .Add(FurnitureType.Fridge, 7, 0, Side.East)
                .KeepClear(0, 2, 7);
        }

        // То, что не увозят при переезде
        public static FurnitureGroup KitchenWithoutFridge() {
            return new FurnitureGroup().Add(FurnitureType.KitchenStove, 0, 1, Side.North).Add(FurnitureType.Kitchen, 2, 0, Side.North).KeepClear(0, 0, 8);
        }

        // Стол посреди кухни, стулья с трёх сторон
        public static FurnitureGroup DiningTable(int chairs) {
            FurnitureGroup group = new FurnitureGroup().Add(FurnitureType.TableDining, 1, 0).Add(FurnitureType.ChairSide, 0, 0);
            if (chairs > 1) {
                group.Add(FurnitureType.ChairSide, 4, 0, Side.None, true);
            }

            return chairs > 2 ? group.Add(FurnitureType.ChairFront, 2, 2) : group;
        }

        // Стол торцом к боковой стене, чтобы осталось место пройти
        public static FurnitureGroup DiningTableAtWall(int chairs) {
            FurnitureGroup group = new FurnitureGroup().Add(FurnitureType.TableDining, 1, 0, Side.East).Add(FurnitureType.ChairSide, 0, 0).KeepClear(-1, 0);
            return chairs > 1 ? group.Add(FurnitureType.ChairFront, 2, 2) : group;
        }

        public static FurnitureGroup SmallTable(int chairs) {
            FurnitureGroup group = new FurnitureGroup().Add(FurnitureType.TableSmall, 1, 0, Side.East).Add(FurnitureType.ChairSide, 0, 0).KeepClear(-1, 0);
            return chairs > 1 ? group.Add(FurnitureType.ChairFront, 1, 2) : group;
        }

        public static FurnitureGroup SideDesk(Random random) {
            return new FurnitureGroup().Add(random.Pick(SideDesks), 1, 0, Side.East).Add(FurnitureType.ChairSide, 0, 1).KeepClear(-1, 1);
        }

        public static FurnitureGroup FrontDesk(Random random) {
            return new FurnitureGroup().Add(random.Pick(FrontDesks), 0, 1, Side.North).Add(FurnitureType.ChairSide, 1, 0).KeepClear(0, 0);
        }

        // Кресло не втискивают между шкафом и тумбой: с боков остаётся по клетке
        public static FurnitureGroup FrontArmchair() {
            return new FurnitureGroup().Add(FurnitureType.Armchair, 1, 1, Side.North).KeepClear(0, 0, 4).KeepClear(0, 1, 1, 2).KeepClear(3, 1, 1, 2);
        }

        public static FurnitureGroup SideArmchair() {
            return new FurnitureGroup().Add(FurnitureType.ArmchairSide, 1, 1, Side.East).KeepClear(0, 0, 1, 4).KeepClear(1, 0, 2).KeepClear(1, 3, 2);
        }

        public static FurnitureGroup ComputerDesk() {
            return new FurnitureGroup().Add(FurnitureType.ComputerDesk, 0, 1, Side.North).Add(FurnitureType.ChairSide, 1, 0).KeepClear(0, 0);
        }

        // Изголовьем к стене, с проходом с каждой стороны
        public static FurnitureGroup DoubleBed(int drawers) {
            FurnitureGroup group = new FurnitureGroup().Add(FurnitureType.BedDouble, 1, 0, Side.North)
                .KeepClear(0, 0, 1, 3)
                .KeepClear(1, -1, 4);
            if (drawers > 0) {
                group.Add(FurnitureType.Drawer, 0, 3, Side.North, true);
            }

            return drawers > 1 ? group.Add(FurnitureType.Drawer, 5, 3, Side.North).KeepClear(5, 0, 1, 3) : group;
        }

        // Двухъярусная кровать: спереди место для лесенки
        public static FurnitureGroup BunkBed() {
            return new FurnitureGroup().Add(FurnitureType.BunkBed, 1, 1, Side.East).KeepClear(0, 1, 1, 4).KeepClear(1, 0, 2);
        }

        // Матрас прямо на полу
        public static FurnitureGroup Mattress() {
            return new FurnitureGroup().Add(FurnitureType.Mattress, 1, 0, Side.East).KeepClear(0, 0, 1, 4);
        }

        // Боком к стене, подход только с одной стороны
        public static FurnitureGroup SingleBed(bool hasDrawer) {
            FurnitureGroup group = new FurnitureGroup().Add(FurnitureType.Bed, 1, 0, Side.East).KeepClear(0, 0, 1, 3);
            return hasDrawer ? group.Add(FurnitureType.Drawer, 0, 3, Side.North, true) : group;
        }
    }
}
