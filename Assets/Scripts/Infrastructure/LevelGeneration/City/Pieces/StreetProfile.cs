using UnityEngine;

namespace LevelGeneration {
    // Какой дорогой в игре становится улица города: ширина, газон, тротуар
    public static class StreetProfile {
        // Без точек: их у куска свои
        public static RoadLine Create(CityStreet street) {
            RoadLine road = new() {
                Street = street, Name = street.Name, HasSidewalks = !street.IsRural, IsRough = street.IsRural && !street.IsDirt, HasMarking = street.Kind <= StreetKind.Local && !street.IsRural,
                Width = street.Kind switch { StreetKind.Main => 18f, StreetKind.District => 14f, StreetKind.Local => street.IsRural ? 11f : 12f, _ => 8f },
                // Чётность начала улицы случайна, но одна и та же для всех кусков
                WalkSide = Mathf.RoundToInt(street.Points[0].x) % 2 == 0 ? 1 : -1
            };
            // Между бордюром и тротуаром газон под ряд деревьев, а между дворами места мало: тротуар сразу за бордюром
            (road.Lawn, road.Sidewalk) = street.Kind switch { StreetKind.Main => (8f, 4f), StreetKind.District => (6.5f, 4f), StreetKind.Local => (4.5f, 3.5f), _ => (0.5f, 3f) };
            if (road.HasSidewalks && street.IsCentral) {
                // В старом центре газона у дороги нет, от бордюра до домов всё замощено
                const float lawn = 0.5f;
                (road.Lawn, road.Sidewalk, road.IsCentral) = (lawn, road.Sidewalk + road.Lawn - lawn, true);
            }

            return road;
        }
    }
}
