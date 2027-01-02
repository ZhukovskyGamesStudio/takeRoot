using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Верхние плоскости посреди рисунка: по силуэту их не найти. В пикселях от левого верхнего угла файла: лево, верх, право, низ
    public static class SnowyTops {
        // Длинные имена раньше коротких, с которых они начинаются
        private static readonly (string sprite, Vector4[] areas)[] Tops = {
            ("car_city_hatch_rear", new Vector4[] { new(22, 114, 106, 222), new(20, 58, 108, 93) }),
            ("car_city_hatch_front", new Vector4[] { new(24, 38, 104, 137), new(18, 205, 110, 266) }),
            ("car_city_sedan_rear", new Vector4[] { new(24, 95, 104, 172), new(20, 232, 108, 260), new(20, 54, 108, 75) }),
            ("car_city_sedan_front", new Vector4[] { new(28, 78, 100, 157), new(18, 216, 110, 264), new(20, 38, 108, 57) }),
            ("car_crossover_rear", new Vector4[] { new(22, 112, 106, 220), new(20, 54, 108, 83) }),
            ("car_crossover_front", new Vector4[] { new(22, 22, 106, 128), new(18, 201, 110, 260) }),
            ("car_hatch", new Vector4[] { new(52, 20, 160, 89), new(213, 46, 264, 124) }),
            ("car_sedan", new Vector4[] { new(93, 19, 176, 86), new(14, 44, 64, 124), new(215, 44, 272, 124) }),
            ("barrel", new Vector4[] { new(24, 7, 39, 21), new(19, 9, 44, 19), new(16, 11, 47, 17) }),
            ("bench", new Vector4[] { new(3, 0, 90, 4), new(4, 11, 92, 14), new(3, 24, 92, 45) }),
            ("woodpile", new Vector4[] { new(11, 7, 51, 21), new(51, 7, 84, 21), new(6, 5, 11, 9), new(84, 5, 90, 9) }),
            ("sandbox", new Vector4[] { new(20, 92, 74, 150), new(86, 92, 145, 176) }),
            ("canopy_side_east", new Vector4[] { new(1, 5, 91, 136) }),
            ("canopy_side_west", new Vector4[] { new(5, 5, 95, 136) }),
            ("canopy_behind", new Vector4[] { new(1, 5, 151, 84) }),
            ("canopy_concrete", new Vector4[] { new(8, 49, 152, 106) }),
            ("canopy", new Vector4[] { new(14, 2, 146, 48) }),
            ("supermarket_canopy", new Vector4[] { new(2, 2, 142, 32) }),
            ("dog_house", new Vector4[] { new(4, 24, 75, 52) }),
            // Площадка под козырьком, снег достаёт только до ступени
            ("porch_side_east", new Vector4[] { new(77, 13, 94, 119) }),
            ("porch_side_west", new Vector4[] { new(2, 13, 19, 119) }),
            ("porch_behind", new Vector4[] { new(1, 13, 122, 18) }),
            ("porch_concrete", new Vector4[] { new(2, 66, 126, 79) }),
            ("porch", new Vector4[] { new(2, 38, 126, 56), new(18, 67, 112, 82) }),
            ("machine_room", new Vector4[] { new(2, 2, 190, 134) }),
            ("roof_vent", new Vector4[] { new(5, 4, 119, 61) }),
            ("roof_hatch", new Vector4[] { new(5, 8, 75, 68) }),
            ("roof_unit", new Vector4[] { new(7, 12, 105, 65) }),
            ("trash_site", new Vector4[] { new(30, 94, 107, 124), new(132, 91, 214, 122), new(245, 92, 327, 122), new(8, 198, 344, 228) }),
            ("bus_stop", new Vector4[] { new(4, 2, 196, 87) }),
            ("kiosk", new Vector4[] { new(14, 20, 144, 136), new(144, 58, 206, 136) }),
            ("pavilion", new Vector4[] { new(12, 14, 142, 122), new(142, 78, 210, 122) })
        };

        private static readonly int[] Areas = { Shader.PropertyToID("_TopA"), Shader.PropertyToID("_TopB"), Shader.PropertyToID("_TopC"), Shader.PropertyToID("_TopD") };
        private static readonly int Cap = Shader.PropertyToID("_Cap"), Base = Shader.PropertyToID("_Base"), OnWall = Shader.PropertyToID("_OnWall");
        private static readonly string[] NotTops = { "bus_stop_back", "bus_stop_side", "porch_back", "porch_lamp", "porch_shadow", "porch_supermarket" };

        // Снег только на перечисленных местах: по силуэту он лёг бы на отвесные доски и бока
        private static readonly string[] OnlyTops = { "barrel", "bench", "woodpile", "porch_side_east", "porch_side_west", "porch_behind" };
        private const string Canopy = "canopy";
        private const float NoCap = 0.5f;

        // Лежит на крыше плашмя, и снег его засыпает вместе с ней
        private static readonly string[] Lying = { "roof_patch", "roof_stain", "roof_rust", "roof_moss", "roof_drain" };

        // Доска с надписью: обычная шапка закрыла бы буквы
        private static readonly string[] Boards = { "shop_sign", "shop_blade", "shop_band", "supermarket_roof_sign" };

        public static bool IsLying(string sprite) => Lying.Any(sprite.StartsWith);

        // Кромка крыши: снег на ней такой же, как на самой крыше
        public static bool IsEdge(string sprite) => sprite.StartsWith("roof_edge");

        public static bool IsBoard(string sprite) => Boards.Any(sprite.StartsWith);

        // null, если всё, на что ложится снег, видно по силуэту
        public static Material Find(string sprite, Material usual, Dictionary<string, Material> found) {
            (string name, Vector4[] areas) = NotTops.Any(sprite.StartsWith) ? default : Tops.FirstOrDefault(t => sprite.StartsWith(t.sprite));
            if (name == null) {
                return null;
            }

            if (!found.TryGetValue(name, out Material material)) {
                found[name] = material = new Material(usual);
                if (OnlyTops.Contains(name)) {
                    material.SetFloat(Cap, NoCap);
                    material.SetFloat(Base, 0f);
                }

                // Тень козырька нарисована вместе с ним и лежит на стене, а не на снегу
                if (name.Contains(Canopy)) {
                    material.SetFloat(OnWall, 1f);
                }

                for (int i = 0; i < areas.Length; i++) {
                    material.SetVector(Areas[i], areas[i]);
                }
            }

            return material;
        }
    }
}
