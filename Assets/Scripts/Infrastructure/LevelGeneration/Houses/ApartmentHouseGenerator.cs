using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Пятиэтажка из одинаковых секций. Стены на всех этажах одни и те же, мебель в каждой квартире своя
    public class ApartmentHouseGenerator {
        private const int MaxAttempts = 400;
        private const float ConditionersChance = 0.5f;

        private readonly Random _random;
        private readonly HouseFurnisher _furnisher;

        public ApartmentHouseGenerator(Random random) {
            _random = random;
            _furnisher = new HouseFurnisher(random);
        }

        // План первого этажа, остальные в его Upper. Entrances — с какой стороны подъезды
        public HousePlan Generate(int sections, int storeys, Side entrances = Side.South) {
            ApartmentSection section = entrances == Side.South ? new FrontApartmentSection(_random) : new EndOnApartmentSection(_random, entrances == Side.East);
            HousePlan above = null;
            for (int storey = storeys - 1; storey >= 0; storey--) {
                HousePlan plan = GenerateStorey(section, entrances, sections, storey, storey == storeys - 1);
                MakeBalconiesDiffer(plan, above);
                plan.Upper = above;
                above = plan;
            }

            return above;
        }

        // Два одинаковых балкона друг над другом выглядят копией
        private void MakeBalconiesDiffer(HousePlan plan, HousePlan above) {
            foreach (BalconyPlan balcony in plan.Balconies) {
                if (above != null && above.Balconies.Any(b => b.Position == balcony.Position && b.View == balcony.View)) {
                    balcony.View = (balcony.View + _random.Range(1, FrontApartmentSection.BalconyViews - 1)) % FrontApartmentSection.BalconyViews;
                }
            }
        }

        private HousePlan GenerateStorey(ApartmentSection layout, Side entrances, int sections, int storey, bool isLast) {
            HousePlan plan = new() { Size = layout.GetSize(sections), Scheme = HouseScheme.Apartments, Entrances = entrances };
            for (int section = 0; section < sections; section++) {
                System.Func<HousePlan>[] flats = layout.GetFlats(section, storey);
                for (int i = 0; i < flats.Length; i++) {
                    AddFlat(plan, flats[i], (storey * sections + section) * flats.Length + i + 1);
                }

                layout.AddCommon(plan, section, storey, isLast);
            }

            plan.BuildWalls();
            new WindowPlacer(plan).PlaceAll();
            new CurtainsPlacer(_random).HangAll(plan);
            new WallItemsPlacer(plan, _random).HangAll(ConditionersChance);
            return plan;
        }

        private void AddFlat(HousePlan plan, System.Func<HousePlan> create, int number) {
            for (int i = 0; i < MaxAttempts; i++) {
                HousePlan flat = create();
                flat.Surroundings = new RectInt(Vector2Int.zero, plan.Size);
                flat.BuildWalls();
                if (!_furnisher.TryFurnish(flat)) {
                    continue;
                }

                foreach (RoomPlan room in flat.Rooms) {
                    room.Flat = number;
                    plan.Rooms.Add(room);
                }

                foreach (PassagePlan passage in flat.Passages) {
                    // На улицу ведёт только дверь подъезда
                    passage.IsEntrance = false;
                    plan.Passages.Add(passage);
                }

                plan.Furniture.AddRange(flat.Furniture);
                plan.Balconies.AddRange(flat.Balconies);
                return;
            }

            throw new System.InvalidOperationException($"No furnished flat {number}");
        }
    }
}
