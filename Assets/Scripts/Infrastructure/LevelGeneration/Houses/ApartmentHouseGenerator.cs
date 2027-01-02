using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Дом из одинаковых секций с подъездами. Стены на всех этажах одни и те же, мебель в каждой квартире своя
    public class ApartmentHouseGenerator {
        private const int MaxAttempts = 400, AttemptsPerHousehold = 60;
        private const float ConditionersChance = 0.5f, ShopChance = 0.4f;
        public const int MaxWithoutLift = 5;

        // Больше квартир на этаже секции не бывает
        private const int MaxFlats = 4;

        private readonly Random _random;
        private readonly HouseFurnisher _furnisher;

        public ApartmentHouseGenerator(Random random) {
            _random = random;
            _furnisher = new HouseFurnisher(random);
        }

        // План первого этажа, остальные в его Upper. entrances — с какой стороны подъезды, shops — куда смотрит магазин.
        // Запад и восток у дома торцом к нам, юг и север у дома длинной стороной. Девятиэтажка с лифтом входом назад не бывает
        public HousePlan Generate(int sections, int storeys, Side entrances = Side.South, bool isLowRise = false, bool hasShop = false, Side shops = Side.South) {
            bool isFromBehind = entrances == Side.North;
            ApartmentSection section;
            if (entrances is Side.West or Side.East) {
                section = new EndOnApartmentSection(_random, entrances == Side.East, hasShop, shops != entrances.GetOpposite());
            } else if (isLowRise) {
                bool isOpposite = shops != entrances;
                section = new LowRiseSection(_random, hasShop && (isOpposite || sections > 1) ? _random.Range(0, sections - (isOpposite ? 1 : 2)) : null, isFromBehind, isOpposite);
            } else {
                section = new FrontApartmentSection(_random, storeys > MaxWithoutLift, hasShop ? PickShops(sections) : new HashSet<int>(), isFromBehind, shops != entrances);
            }

            HousePlan above = null;
            for (int storey = storeys - 1; storey >= 0; storey--) {
                HousePlan plan = GenerateStorey(section, entrances, sections, storey, above);
                plan.IsLowRise = isLowRise;
                plan.IsTall = storeys > MaxWithoutLift;
                MakeBalconiesDiffer(plan, above);
                plan.Upper = above;
                above = plan;
            }

            BasementGenerator.TryAdd(above);
            return above;
        }

        // На первом этаже нежилыми бывают несколько однокомнатных квартир. Их номера по две на секцию слева направо
        private HashSet<int> PickShops(int sections) {
            HashSet<int> shops = Enumerable.Range(0, sections * 2).Where(_ => _random.Chance(ShopChance)).ToHashSet();
            shops.Add(_random.Range(0, sections * 2 - 1));
            return shops;
        }

        // Два одинаковых балкона друг над другом выглядят копией
        private void MakeBalconiesDiffer(HousePlan plan, HousePlan above) {
            foreach (BalconyPlan balcony in plan.Balconies) {
                if (above != null && above.Balconies.Any(b => b.Position == balcony.Position && b.View == balcony.View)) {
                    balcony.View = (balcony.View + _random.Range(1, FrontApartmentSection.BalconyViews - 1)) % FrontApartmentSection.BalconyViews;
                }
            }
        }

        private HousePlan GenerateStorey(ApartmentSection layout, Side entrances, int sections, int storey, HousePlan above) {
            HousePlan plan = new() { Size = layout.GetSize(sections), Scheme = HouseScheme.Apartments, Entrances = entrances, SectionLength = layout.SectionLength };
            for (int section = 0; section < sections; section++) {
                System.Func<Household, HousePlan>[] flats = layout.GetFlats(section, storey);
                for (int i = 0; i < flats.Length; i++) {
                    AddFlat(plan, above, flats[i], (storey * sections + section) * MaxFlats + i + 1, above == null ? default : layout.GetBehindStairs(section));
                }

                layout.AddCommon(plan, section, storey, above == null);
            }

            plan.BuildWalls();
            new CommonFurnisher(plan, new FurniturePlacer(plan, _random), _random).FurnishAll();
            new WindowPlacer(plan).PlaceAll();
            new CurtainsPlacer(_random).HangAll(plan);
            new WallItemsPlacer(plan, _random).HangAll(ConditionersChance);
            new CeilingLampsPlacer(plan, _random).PlaceAll();
            return plan;
        }

        private void AddFlat(HousePlan plan, HousePlan above, System.Func<Household, HousePlan> create, int number, RectInt behindStairs) {
            Household household = Households.Pick(_random);
            for (int i = 0; i < MaxAttempts; i++) {
                // Этим жильцам в такой планировке не разместиться
                if (i > 0 && i % AttemptsPerHousehold == 0) {
                    household = Households.Pick(_random);
                }

                HousePlan flat = create(household);
                flat.Household = household;
                flat.BehindStairs = behindStairs;
                flat.Surroundings = new RectInt(Vector2Int.zero, plan.Size);
                flat.BuildWalls();
                if (!_furnisher.TryFurnish(flat)) {
                    continue;
                }

                int style = Households.PickStyle(household, _random, GetStylesNearby(plan, above, flat));
                foreach (RoomPlan room in flat.Rooms) {
                    room.Flat = flat.IsShop ? 0 : number;
                    room.Household = household;
                    room.Style = style;
                    room.IsInShop = flat.IsShop;
                    plan.Rooms.Add(room);
                }

                foreach (PassagePlan passage in flat.Passages) {
                    // На улицу ведут только двери подъезда и магазина
                    passage.IsEntrance &= passage.IsToShop;
                    plan.Passages.Add(passage);
                }

                plan.Furniture.AddRange(flat.Furniture);
                plan.Balconies.AddRange(flat.Balconies);
                return;
            }

            throw new System.InvalidOperationException($"No furnished flat {number}");
        }

        // Отделка соседей по этажу и тех, кто живёт над этой квартирой
        private static HashSet<int> GetStylesNearby(HousePlan plan, HousePlan above, HousePlan flat) {
            HashSet<int> styles = plan.Rooms.Where(r => r.Flat > 0).Reverse().Select(r => r.Style).Distinct().Take(MaxFlats - 1).ToHashSet();
            RoomPlan roomAbove = above?.GetRoom(flat.Rooms[0].Cells.First());
            if (roomAbove is { Flat: > 0 }) {
                styles.Add(roomAbove.Style);
            }

            return styles;
        }
    }
}
