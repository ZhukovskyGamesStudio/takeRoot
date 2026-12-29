using UnityEngine;

namespace LevelGeneration {
    // Поперечник улицы: на каком расстоянии от оси лежит каждая сеть. Плюс — слева по ходу улицы, минус — справа, поэтому в соседних клетках города всё сходится
    public static class StreetSection {
        // Стоки под проезжей частью, вода с газом под одним газоном, тепло под другим, кабели под тротуарами
        public static float GetPlace(RoadLine road, NetworkKind kind) {
            float half = road.Width / 2f;
            return road.HasSidewalks ? GetCityPlace(road, half, kind) : GetRuralPlace(half, kind);
        }

        // Ближе к оси новым постройкам не место: под ними окажутся трубы
        public static float GetHalfWidth(RoadLine road) {
            const float spare = 2f;
            return Mathf.Max(GetPlace(road, NetworkKind.Telecom), -GetPlace(road, NetworkKind.Lighting)) + spare;
        }

        // Столбы 10 кВ по другую сторону улицы от обычных
        public static float GetPolePlace(RoadLine road) {
            const float aside = 1.6f;
            return -(road.Reach + aside);
        }

        // Полоса вдоль проезда или через поле
        public static float GetOwnPlace(NetworkKind kind) => kind switch {
            NetworkKind.Telecom => 10f,
            NetworkKind.Gas => 7f,
            NetworkKind.ColdWater => 4f,
            NetworkKind.Sewer => 0f,
            NetworkKind.Storm => -3f,
            NetworkKind.Heat => -6.5f,
            NetworkKind.HotWater => -7.5f,
            _ => -12f
        };

        private static float GetCityPlace(RoadLine road, float half, NetworkKind kind) {
            const float toKerb = 1.5f, besideWater = 2.5f, besideGas = 2.3f, channel = 2.2f, besideHeat = 5.4f, underWalk = 1.2f, middleOfWalk = 2f;
            float water = half + toKerb, gas = water + besideWater, heat = half + channel, walk = half + road.Lawn;
            return kind switch {
                NetworkKind.Sewer => half * 0.28f,
                NetworkKind.Storm => -half * 0.4f,
                NetworkKind.ColdWater => water,
                NetworkKind.Gas => gas,
                NetworkKind.Telecom => Mathf.Max(gas + besideGas, walk + middleOfWalk),
                NetworkKind.Heat => -heat,
                NetworkKind.HotWater => -heat - 1f,
                NetworkKind.Lighting => -Mathf.Max(heat + besideHeat, walk + underWalk) - 1f,
                _ => -Mathf.Max(heat + besideHeat, walk + underWalk)
            };
        }

        // Тротуаров нет: вода под краем асфальта, газ и связь под обочинами
        private static float GetRuralPlace(float half, NetworkKind kind) {
            const float shoulder = 2.3f, gasShoulder = 1.6f, beyondGas = 3f;
            return kind switch {
                NetworkKind.Sewer => -half * 0.25f,
                NetworkKind.Storm => -half * 0.6f,
                NetworkKind.ColdWater => half * 0.68f,
                NetworkKind.Telecom => half + shoulder,
                NetworkKind.Gas => -half - gasShoulder,
                NetworkKind.Heat => half + 2f * beyondGas,
                NetworkKind.HotWater => half + 2f * beyondGas + 1f,
                _ => -half - gasShoulder - beyondGas
            };
        }
    }
}
