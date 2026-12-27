using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Машины у домов: какая, какого цвета и какой стороной к нам
    public static class CityCars {
        private const float OldChance = 0.25f, FrontChance = 0.25f;
        private const int OldColors = 5, Colors = 8;

        // Белых и серых рисунков по два: их в городе больше
        private const int Repeated = 4, RepeatedEnd = 6;
        private static readonly FurnitureType[] Old = { FurnitureType.CarSedan, FurnitureType.CarHatchback };
        private static readonly FurnitureType[] Modern = { FurnitureType.CityHatch, FurnitureType.CitySedan, FurnitureType.Crossover };
        private static readonly FurnitureType[] Rear = { FurnitureType.CityHatchRear, FurnitureType.CitySedanRear, FurnitureType.CrossoverRear };
        private static readonly FurnitureType[] Front = { FurnitureType.CityHatchFront, FurnitureType.CitySedanFront, FurnitureType.CrossoverFront };
        private static readonly HashSet<FurnitureType> All = Old.Concat(Modern).Concat(Rear).Concat(Front).ToHashSet();

        public static bool IsCar(FurnitureType type) => All.Contains(type);

        // Боком к нам. Та же машина рядом не стоит
        public static FurniturePlan CreateAcross(Random random, Vector2Int position, FurniturePlan previous) {
            return Create(random, position, previous, () => random.Pick(random.Chance(OldChance) ? Old : Modern));
        }

        // Вдоль экрана
        public static FurniturePlan CreateAlong(Random random, Vector2Int position, bool isFront, FurniturePlan previous) {
            return Create(random, position, previous, () => random.Pick(isFront ? Front : Rear));
        }

        // На стоянку чаще заезжают носом вперёд
        public static FurniturePlan CreateParked(Random random, Vector2Int position, bool isNoseUp, FurniturePlan previous) {
            return CreateAlong(random, position, random.Chance(FrontChance) == isNoseUp, previous);
        }

        private static FurniturePlan Create(Random random, Vector2Int position, FurniturePlan previous, System.Func<FurnitureType> pick) {
            FurniturePlan car;
            do {
                FurnitureType type = pick();
                car = new FurniturePlan { Type = type, Position = position, View = random.Next(Old.Contains(type) ? OldColors : Colors) };
            } while (previous != null && GetColor(previous) == GetColor(car));

            return car;
        }

        private static int GetColor(FurniturePlan car) => Old.Contains(car.Type) ? Colors + car.View : car.View is >= Repeated and < RepeatedEnd ? car.View - Repeated : car.View;
    }
}
