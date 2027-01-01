using System.Collections.Generic;
using System.Linq;
using Random = System.Random;

namespace LevelGeneration {
    // Какой пол в какой комнате. Зависит только от места дома и номера квартиры, поэтому у обоих игроков одинаков
    public static class FloorPlanner {
        private enum Taste {
            Dated,
            Ordinary,
            Renovated
        }

        private const float OwnTambourChance = 0.35f, SameToiletChance = 0.75f, HallLikeKitchenChance = 0.35f, OtherLinoChance = 0.6f, LaidThroughChance = 0.85f;
        private const float ParquetInHallChance = 0.35f, LaminateInHallChance = 0.5f;

        // Чаще встречается то, что записано несколько раз
        private static readonly Dictionary<HouseAge, FloorType[]> Stairs = new() {
            { HouseAge.Old, new[] { FloorType.Metlakh, FloorType.Metlakh, FloorType.Terrazzo, FloorType.StairConcrete } },
            { HouseAge.Soviet, new[] { FloorType.StairConcrete, FloorType.StairConcrete, FloorType.StairConcrete, FloorType.StairConcrete, FloorType.StairConcrete, FloorType.Terrazzo } },
            { HouseAge.New, new[] { FloorType.StairConcrete, FloorType.StairConcrete, FloorType.Gres } }
        };

        // В тамбуре на две квартиры жильцы стелют своё
        private static readonly FloorType[] Tambours = { FloorType.LinoNineties, FloorType.LinoParquet, FloorType.LinoTile, FloorType.TileTerracotta };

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
            { Taste.Ordinary, new[] { FloorType.LinoTile, FloorType.LinoNineties, FloorType.LinoOak, FloorType.TileTerracotta, FloorType.TileSand } },
            { Taste.Renovated, new[] { FloorType.TileSand, FloorType.TileGraphite, FloorType.TileTerracotta, FloorType.LinoOak } }
        };

        private static readonly Dictionary<Taste, FloorType[]> Halls = new() {
            { Taste.Dated, new[] { FloorType.LinoNineties, FloorType.LinoParquet, FloorType.LinoTile } },
            { Taste.Ordinary, new[] { FloorType.LinoNineties, FloorType.LinoParquet, FloorType.LinoTile, FloorType.LinoSpeckGrey, FloorType.TileTerracotta } },
            { Taste.Renovated, new[] { FloorType.TileSand, FloorType.TileGraphite, FloorType.Gres } }
        };

        private static readonly Dictionary<Taste, FloorType[]> Bathrooms = new() {
            { Taste.Dated, new[] { FloorType.MetlakhBrown, FloorType.MetlakhBrown, FloorType.Metlakh, FloorType.TileBlue } },
            { Taste.Ordinary, new[] { FloorType.TileBlue, FloorType.TileWhite, FloorType.TileSand, FloorType.MetlakhBrown } },
            { Taste.Renovated, new[] { FloorType.TileWhite, FloorType.TileGraphite, FloorType.TileSand } }
        };

        private static readonly FloorType[] RoomLino = { FloorType.LinoParquet, FloorType.LinoNineties, FloorType.LinoOak, FloorType.LinoTile };

        // У плитки, бетона и ламината планка металлическая, у паркета и досок рядом с линолеумом и деревом — деревянная
        public static bool HasWoodenThreshold(FloorType a, FloorType b) => IsWooden(a) && (IsWooden(b) || IsLino(b)) || IsWooden(b) && IsLino(a);

        // age — для домов с подъездами. Магазины, школы и будки берут пол из своего стиля
        public static void Plan(PlacedHouse house, HouseAge age) {
            if (!house.Plan.IsApartments && !house.Plan.IsPrivate) {
                return;
            }

            foreach (IGrouping<int, RoomPlan> flat in house.Plan.AllStoreys.SelectMany(p => p.Rooms).Where(r => !r.IsInShop).GroupBy(r => r.Flat)) {
                Random random = new(house.Position.x * 73856093 ^ house.Position.y * 19349663 ^ flat.Key * 83492791);
                if (house.Plan.IsApartments && flat.Key == 0) {
                    PlanCommon(flat, age, house.Plan.IsTall, random);
                } else {
                    Household household = flat.First().Household;
                    PlanHome(flat.ToList(), household, house.Plan.IsPrivate ? GetPrivateAge(household) : age, random);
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

        // Тамбур за своей дверью жильцы отделывают сами, холл у лифта общий
        private static void PlanCommon(IEnumerable<RoomPlan> rooms, HouseAge age, bool isHallOpen, Random random) {
            FloorType stairs = random.Pick(Stairs[age]);
            foreach (RoomPlan room in rooms) {
                room.Floor = room.Type switch {
                    RoomType.LiftShaft => FloorType.Concrete,
                    RoomType.Tambour when !isHallOpen && random.Chance(OwnTambourChance) => random.Pick(Tambours),
                    _ => stairs
                };
            }
        }

        private static void PlanHome(List<RoomPlan> rooms, Household household, HouseAge age, Random random) {
            // Старые полы сняты, новые ещё не постелены
            if (household == Household.Renovation) {
                rooms.ForEach(r => r.Floor = FloorType.Concrete);
                return;
            }

            Taste taste = GetTaste(household);
            FloorType living = random.Pick(Living[(taste, age)]), kitchen = PickOther(Kitchens[taste], random, living), bathroom = random.Pick(Bathrooms[taste]);
            bool isLaminate = living is FloorType.LaminateOak or FloorType.LaminateGrey, isLino = IsLino(living);
            FloorType hall = !isLino && random.Chance(isLaminate ? LaminateInHallChance : ParquetInHallChance) ? living
                : IsLino(kitchen) && random.Chance(HallLikeKitchenChance) ? kitchen
                : PickOther(Halls[taste], random, living, kitchen, bathroom);
            FloorType toilet = random.Chance(SameToiletChance) ? bathroom : PickOther(Bathrooms[taste], random, bathroom, hall);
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
                        room.Floor = isFirst || !random.Chance(isLino ? OtherLinoChance : 1f - LaidThroughChance) ? living : PickOther(RoomLino, random, living, hall);
                        isFirst = false;
                        break;
                }
            }
        }

        private static bool IsWooden(FloorType floor) => floor is >= FloorType.Parquet and <= FloorType.BoardsOchre;

        private static bool IsLino(FloorType floor) => floor is >= FloorType.LinoParquet and <= FloorType.LinoSpeckGrey;

        private static FloorType PickOther(FloorType[] floors, Random random, params FloorType[] taken) => random.Pick(floors.Except(taken).ToArray());
    }
}
