using System;
using System.Collections.Generic;
using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Какой пол в какой комнате. Зависит только от места дома, номера квартиры и того, какие в ней обои и мебель, поэтому у обоих игроков одинаков
    public static class FloorPlanner {
        private enum Taste {
            Dated,
            Ordinary,
            Renovated
        }

        private const float OwnTambourChance = 0.35f, SameToiletChance = 0.75f, HallLikeKitchenChance = 0.35f, OtherLinoChance = 0.6f, LaidThroughChance = 0.85f;
        private const float ParquetInHallChance = 0.35f, LaminateInHallChance = 0.5f, OtherPrivateChance = 0.5f, LaidAtRepairChance = 0.6f;

        // Такая доля мебели в цвет пола ещё не бросается в глаза
        private const float SmallClash = 0.3f;

        // Сначала ищется пол, с которым не сливается ничего
        private static readonly float[] ClashLimits = { 0f, SmallClash };

        // Чаще встречается то, что записано несколько раз
        private static readonly Dictionary<HouseAge, FloorType[]> Stairs = new() {
            { HouseAge.Old, new[] { FloorType.Metlakh, FloorType.Metlakh, FloorType.Terrazzo, FloorType.StairConcrete } },
            { HouseAge.Soviet, new[] { FloorType.StairConcrete, FloorType.StairConcrete, FloorType.StairConcrete, FloorType.StairConcrete, FloorType.StairConcrete, FloorType.Terrazzo } },
            { HouseAge.New, new[] { FloorType.StairConcrete, FloorType.StairConcrete, FloorType.Gres } }
        };

        // Общее место за дверью с лестницы: там ходят в уличной обуви
        private static readonly FloorType[] Tambours = { FloorType.StairConcrete, FloorType.Terrazzo, FloorType.TileTerracotta };

        private static readonly Dictionary<(Taste, HouseAge), FloorType[]> Living = new() {
            { (Taste.Dated, HouseAge.Old), new[] { FloorType.HerringboneOak, FloorType.HerringboneDark, FloorType.BoardsBrown, FloorType.BoardsBrown, FloorType.BoardsOchre } },
            { (Taste.Dated, HouseAge.Soviet), new[] { FloorType.Parquet, FloorType.Parquet, FloorType.HerringboneOak, FloorType.BoardsBrown, FloorType.LinoParquet, FloorType.LinoNineties } },
            { (Taste.Dated, HouseAge.New), new[] { FloorType.LinoParquet, FloorType.LinoOak, FloorType.PlanksLight } },
            { (Taste.Ordinary, HouseAge.Old), new[] { FloorType.HerringboneOak, FloorType.BoardsOchre, FloorType.PlanksOak, FloorType.LinoParquet, FloorType.LaminateOak } },
            { (Taste.Ordinary, HouseAge.Soviet), new[] { FloorType.Parquet, FloorType.PlanksOak, FloorType.LinoParquet, FloorType.LinoOak, FloorType.LaminateOak, FloorType.BoardsOchre } },
            { (Taste.Ordinary, HouseAge.New), new[] { FloorType.LaminateOak, FloorType.LaminateGrey, FloorType.LinoOak, FloorType.PlanksLight } },
            { (Taste.Renovated, HouseAge.Old), new[] { FloorType.HerringboneOak, FloorType.HerringboneDark, FloorType.LaminateOak, FloorType.PlanksWalnut } },
            { (Taste.Renovated, HouseAge.Soviet), new[] { FloorType.LaminateOak, FloorType.LaminateGrey, FloorType.PlanksLight, FloorType.PlanksWalnut } },
            { (Taste.Renovated, HouseAge.New), new[] { FloorType.LaminateOak, FloorType.LaminateGrey, FloorType.PlanksGrey, FloorType.PlanksWalnut, FloorType.HerringboneOak } }
        };

        private static readonly Dictionary<Taste, FloorType[]> Kitchens = new() {
            { Taste.Dated, new[] { FloorType.LinoTile, FloorType.LinoNineties, FloorType.LinoParquet, FloorType.MetlakhBrown } },
            { Taste.Ordinary, new[] { FloorType.LinoTile, FloorType.LinoNineties, FloorType.LinoOak, FloorType.LinoParquet, FloorType.TileTerracotta, FloorType.TileSand, FloorType.MetlakhBrown } },
            { Taste.Renovated, new[] { FloorType.TileSand, FloorType.TileGraphite, FloorType.TileTerracotta, FloorType.LinoOak, FloorType.PlanksWalnut } }
        };

        private static readonly Dictionary<Taste, FloorType[]> Halls = new() {
            { Taste.Dated, new[] { FloorType.LinoNineties, FloorType.LinoParquet, FloorType.LinoTile } },
            { Taste.Ordinary, new[] { FloorType.LinoNineties, FloorType.LinoParquet, FloorType.LinoTile, FloorType.TileTerracotta } },
            { Taste.Renovated, new[] { FloorType.TileSand, FloorType.TileGraphite } }
        };

        // Серого здесь нет: рядом с бетоном подъезда прихожая казалась бы его продолжением
        private static readonly FloorType[] SpareHalls = { FloorType.TileTerracotta, FloorType.MetlakhBrown, FloorType.TileGraphite, FloorType.BoardsBrown };

        // С улицы сразу в дом, без подъезда
        private static readonly FloorType[] PrivateHalls = { FloorType.TileTerracotta, FloorType.TileTerracotta, FloorType.BoardsBrown, FloorType.BoardsOchre, FloorType.LinoNineties, FloorType.LinoParquet, FloorType.LinoTile };

        private static readonly Dictionary<Taste, FloorType[]> Bathrooms = new() {
            { Taste.Dated, new[] { FloorType.MetlakhBrown, FloorType.Metlakh, FloorType.TileBlue, FloorType.TileTerracotta } },
            { Taste.Ordinary, new[] { FloorType.TileBlue, FloorType.TileWhite, FloorType.TileSand, FloorType.MetlakhBrown } },
            { Taste.Renovated, new[] { FloorType.TileWhite, FloorType.TileGraphite, FloorType.TileSand } }
        };

        // Что уже успели постелить там, где ремонт
        private static readonly FloorType[] Laid = { FloorType.LaminateOak, FloorType.LinoOak, FloorType.PlanksOak }, LaidDark = { FloorType.PlanksWalnut, FloorType.Parquet };

        private static readonly FloorType[] RoomLino = { FloorType.LinoParquet, FloorType.LinoNineties, FloorType.LinoOak, FloorType.LinoTile };

        // У плитки, бетона и ламината планка металлическая, у паркета и досок рядом с линолеумом и деревом — деревянная
        public static bool HasWoodenThreshold(FloorType a, FloorType b) => IsWooden(a) && (IsWooden(b) || IsLino(b)) || IsWooden(b) && IsLino(a);

        // age — для домов с подъездами. Магазины, школы и будки берут пол из своего стиля
        public static void Plan(PlacedHouse house, HouseAge age, FloorMatcher matcher) {
            if (!house.Plan.IsApartments && !house.Plan.IsPrivate) {
                return;
            }

            foreach (IGrouping<int, RoomPlan> flat in house.Plan.AllStoreys.SelectMany(p => p.Rooms).Where(r => !r.IsInShop).GroupBy(r => r.Flat)) {
                Random random = new(house.Position.x * 73856093 ^ house.Position.y * 19349663 ^ flat.Key * 83492791);
                if (house.Plan.IsApartments && flat.Key == 0) {
                    PlanCommon(house.Plan, flat.ToHashSet(), age, matcher, random);
                } else {
                    Household household = flat.First().Household;
                    PlanHome(flat.ToList(), household, house.Plan.IsPrivate ? GetPrivateAge(household) : age, house.Plan.IsPrivate, matcher, random);
                }
            }
        }

        private static HouseAge GetPrivateAge(Household household) => household switch {
            Household.Pensioners => HouseAge.Old,
            Household.Couple => HouseAge.New,
            _ => HouseAge.Soviet
        };

        private static Taste GetTaste(Household household) => household switch {
            Household.Pensioners or Household.Vacant => Taste.Dated,
            Household.Couple => Taste.Renovated,
            _ => Taste.Ordinary
        };

        private static void PlanCommon(HousePlan house, HashSet<RoomPlan> rooms, HouseAge age, FloorMatcher matcher, Random random) {
            FloorType stairs = random.Pick(Stairs[age]);
            foreach (HousePlan storey in house.AllStoreys) {
                RoomPlan[] common = storey.Rooms.Where(rooms.Contains).ToArray(), tambours = common.Where(r => r.Type == RoomType.Tambour).ToArray();
                // На этаже все тамбуры одинаковые
                FloorType[] fitting = ClashLimits.Select(l => Tambours.Where(f => tambours.All(r => matcher.GetClash(f, r) <= l)).ToArray()).FirstOrDefault(f => f.Length > 0) ?? Array.Empty<FloorType>();
                // В девятиэтажке это открытый холл у лифта, пол там общий с лестницей
                FloorType tambour = house.IsTall ? stairs : fitting.Length == 0 ? FloorType.StairConcrete : !fitting.Contains(stairs) || random.Chance(OwnTambourChance) ? random.Pick(fitting) : stairs;
                foreach (RoomPlan room in common) {
                    room.Floor = room.Type switch {
                        RoomType.LiftShaft => FloorType.Concrete,
                        RoomType.Tambour => tambour,
                        _ => stairs
                    };
                }
            }
        }

        private static void PlanHome(List<RoomPlan> rooms, Household household, HouseAge age, bool isPrivate, FloorMatcher matcher, Random random) {
            // Старые полы сняты, новый постелен разве что в одной комнате
            if (household == Household.Renovation) {
                rooms.ForEach(r => r.Floor = FloorType.Concrete);
                List<RoomPlan> dry = rooms.Where(r => r.Type is RoomType.LivingRoom or RoomType.Bedroom or RoomType.Study).ToList();
                if (dry.Count > 0 && random.Chance(LaidAtRepairChance)) {
                    RoomPlan done = random.Pick(dry);
                    done.Floor = PickOther(Laid, LaidDark, new[] { done });
                }

                return;
            }

            Taste taste = GetTaste(household);
            RoomPlan[] GetAll(params RoomType[] types) => rooms.Where(r => types.Contains(r.Type)).ToArray();
            RoomPlan[] halls = GetAll(RoomType.Hall, RoomType.Pantry), kitchens = GetAll(RoomType.Kitchen), bathrooms = GetAll(RoomType.Bathroom), toilets = GetAll(RoomType.Toilet);
            RoomPlan[] dwelling = rooms.Except(halls.Concat(kitchens).Concat(bathrooms).Concat(toilets)).Where(r => r.Type is not (RoomType.Workshop or RoomType.Porch)).ToArray();

            FloorType[] anyLiving = Living.Where(l => l.Key.Item2 == age).SelectMany(l => l.Value).ToArray();
            FloorType living = PickOther(Living[(taste, age)], anyLiving, dwelling), kitchen = PickOther(Kitchens[taste], GetAny(Kitchens), kitchens, living);
            FloorType bathroom = PickOther(Bathrooms[taste], GetAny(Bathrooms), bathrooms);
            bool isLaminate = living is FloorType.LaminateOak or FloorType.LaminateGrey, isLino = IsLino(living);
            FloorType hall = PickHall();
            FloorType toilet = random.Chance(SameToiletChance) ? bathroom : PickOther(Bathrooms[taste], GetAny(Bathrooms), toilets, bathroom, hall);
            FloorType[] others = isPrivate ? Living[(taste, age)].Concat(RoomLino).ToArray() : RoomLino;
            float otherChance = isLino ? OtherLinoChance : isPrivate ? OtherPrivateChance : 1f - LaidThroughChance;
            bool isFirst = true;
            foreach (RoomPlan room in rooms) {
                switch (room.Type) {
                    case RoomType.Kitchen:
                        room.Floor = kitchen;
                        break;
                    case RoomType.Bathroom:
                        room.Floor = bathroom;
                        break;
                    case RoomType.Toilet:
                        room.Floor = toilet;
                        break;
                    case RoomType.Hall or RoomType.Pantry:
                        room.Floor = hall;
                        break;
                    case RoomType.Workshop:
                        room.Floor = FloorType.Concrete;
                        break;
                    case RoomType.Porch:
                        room.Floor = FloorType.BoardsBrown;
                        break;
                    default:
                        // Паркет и ламинат идут по всем комнатам сразу, а линолеум в каждой свой
                        bool isOther = !isFirst && random.Chance(otherChance) || GetClash(living, room) > SmallClash;
                        room.Floor = isOther ? PickOther(others, anyLiving, new[] { room }, hall) : living;
                        isFirst = false;
                        break;
                }
            }

            FloorType PickHall() {
                if (isPrivate) {
                    return PickOther(PrivateHalls, PrivateHalls, halls, kitchen, bathroom);
                }

                bool isThrough = !isLino && random.Chance(isLaminate ? LaminateInHallChance : ParquetInHallChance), isLikeKitchen = IsLino(kitchen) && random.Chance(HallLikeKitchenChance);
                if (isThrough && halls.All(r => GetClash(living, r) == 0f)) {
                    return living;
                }

                return isLikeKitchen && halls.All(r => GetClash(kitchen, r) == 0f) ? kitchen : PickOther(Halls[taste], SpareHalls, halls, living, kitchen, bathroom);
            }

            float GetClash(FloorType floor, RoomPlan room) => matcher.GetClash(floor, room);

            // Сначала из своего, потом из того, что стелят другие, потом такой же, как в соседней комнате. Ничего не подошло — что сливается меньше всего
            FloorType PickOther(FloorType[] floors, FloorType[] spare, RoomPlan[] where, params FloorType[] taken) {
                FloorType[] all = floors.Concat(spare).ToArray();
                foreach (float limit in ClashLimits) {
                    foreach (IEnumerable<FloorType> set in new[] { floors.Where(IsFree), spare.Where(IsFree), all }) {
                        FloorType[] fitting = set.Where(f => where.All(r => GetClash(f, r) <= limit)).ToArray();
                        if (fitting.Length > 0) {
                            return random.Pick(fitting);
                        }
                    }
                }

                return all.OrderBy(f => where.Max(r => GetClash(f, r))).ThenByDescending(IsFree).First();

                bool IsFree(FloorType floor) => !taken.Contains(floor);
            }
        }

        private static FloorType[] GetAny(Dictionary<Taste, FloorType[]> floors) => floors.Values.SelectMany(f => f).ToArray();

        private static bool IsWooden(FloorType floor) => floor is >= FloorType.Parquet and <= FloorType.BoardsOchre;

        private static bool IsLino(FloorType floor) => floor is >= FloorType.LinoParquet and <= FloorType.LinoSpeckGrey;
    }
}
