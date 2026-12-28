using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Общее для тех, кто расставляет мебель по комнатам плана
    public abstract class RoomFurnisher {
        private static readonly FurnitureType[] Seats = { FurnitureType.SofaFront, FurnitureType.SofaSide1, FurnitureType.SofaSide2, FurnitureType.Bed, FurnitureType.BedDouble };

        protected readonly HousePlan Plan;
        protected readonly FurniturePlacer Placer;
        protected readonly Random Random;

        protected RoomFurnisher(HousePlan plan, FurniturePlacer placer, Random random) {
            Plan = plan;
            Placer = placer;
            Random = random;
        }

        // false — в комнату не поместилось главное
        public abstract bool TryFurnish(RoomPlan room);

        protected bool TryPlaceAnySide(RoomPlan room, FurnitureGroup group, Func<Vector2Int, float> preference = null) {
            FurnitureGroup mirrored = group.Mirror();
            return Random.Chance(0.5f)
                ? Placer.TryPlace(room, group, preference) || Placer.TryPlace(room, mirrored, preference)
                : Placer.TryPlace(room, mirrored, preference) || Placer.TryPlace(room, group, preference);
        }

        // Первое, что поместится
        protected bool TryPlaceFirst(RoomPlan room, params FurnitureGroup[] groups) => groups.Any(g => TryPlaceAnySide(room, g));

        protected void Chance(float probability, RoomPlan room, FurnitureGroup group, Func<Vector2Int, float> preference = null) {
            if (Random.Chance(probability)) {
                TryPlaceAnySide(room, group, preference);
            }
        }

        protected Func<Vector2Int, float> CloseToCenter(RoomPlan room, int width, int height) {
            return position => 3f * Placer.GetDistanceToWalls(room, new RectInt(position, new Vector2Int(width, height)));
        }

        // Торшер стоит там, где сидят и читают перед сном
        protected Func<Vector2Int, float> NearSofaOrBed(RoomPlan room) {
            List<Vector2> places = Plan.Furniture.Where(f => Seats.Contains(f.Type) && room.Cells.Contains(f.Footprint.position)).Select(f => f.Footprint.center).ToList();
            return position => places.Count == 0 ? 0f : -0.6f * places.Min(s => Vector2.Distance(s, position));
        }

        // Одного такого предмета квартире хватает
        protected bool HasInFlat(FurnitureType type) => Plan.Furniture.Any(f => f.Type == type);

        protected bool Has(RoomPlan room, params FurnitureType[] types) {
            return Plan.Furniture.Any(f => types.Contains(f.Type) && room.Cells.Contains(f.Footprint.position));
        }
    }
}
