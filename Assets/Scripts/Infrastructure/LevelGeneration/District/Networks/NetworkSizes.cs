namespace LevelGeneration {
    // Размеры труб и отступы для трасс клетки, всё в клетках игры
    public static class NetworkSizes {
        private const float Tiles = CityCells.TilesPerMeter;

        // Половина ширины трубы, кабеля или канала с двумя трубами
        public static float GetRadius(NetworkKind kind) => kind switch {
            NetworkKind.Heat => 0.9f,
            NetworkKind.HotWater => 0.2f,
            NetworkKind.Storm => 0.4f,
            NetworkKind.Sewer => 0.2f,
            NetworkKind.ColdWater or NetworkKind.Gas => 0.15f,
            _ => 0.05f
        };

        // Сколько должно быть между серединами двух сетей, если они идут рядом
        public static float GetSpacing(NetworkKind a, NetworkKind b) {
            if (a == b || IsSharedTrench(a, b)) {
                return NextInTrench;
            }

            return NetworkKinds.GetGap(a, b) * Tiles + GetRadius(a) + GetRadius(b);
        }

        // Соседи по траншее лежат через клетку
        private const float NextInTrench = 0.9f;

        // Силовые кабели кладут рядом, горячую воду — в канал отопления
        public static bool IsSharedTrench(NetworkKind a, NetworkKind b) => a != b && NetworkKinds.GetGap(a, b) == 0f;

        // От фундамента до трубы
        public static float GetSetback(NetworkKind kind) => kind switch {
            NetworkKind.ColdWater => 10f,
            NetworkKind.Sewer or NetworkKind.Storm => 6f,
            NetworkKind.Heat or NetworkKind.HotWater or NetworkKind.Gas => 4f,
            _ => 1.2f
        };
    }
}
