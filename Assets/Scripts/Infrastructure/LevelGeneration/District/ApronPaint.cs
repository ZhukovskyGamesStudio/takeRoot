using UnityEngine;

namespace LevelGeneration {
    // Красит отмостку. Без лямбд и выделений памяти: вызывается на каждый пиксель
    public static class ApronPaint {
        private const int Pixels = 32;
        private const float Pixel = 1f / Pixels;

        private static readonly Look OldConcrete = new(new(114, 113, 108, 255), new(120, 119, 113, 255), new(107, 106, 102, 255), new(80, 80, 77, 255), new(74, 74, 70, 255));
        private static readonly Look Concrete = new(new(126, 126, 122, 255), new(131, 131, 126, 255), new(121, 121, 118, 255), new(99, 99, 97, 255), new(88, 88, 85, 255));
        private static readonly Look Asphalt = new(new(93, 94, 94, 255), new(99, 100, 99, 255), new(88, 89, 90, 255), new(69, 70, 71, 255), new(66, 67, 67, 255));
        private static readonly Look GreyTiles = new(new(117, 117, 115, 255), new(124, 124, 121, 255), new(110, 110, 109, 255), new(97, 97, 96, 255), new(84, 84, 82, 255));
        private static readonly Look WarmTiles = new(new(128, 114, 103, 255), new(135, 121, 109, 255), new(120, 106, 97, 255), new(104, 93, 86, 255), new(88, 79, 73, 255));
        private static readonly Color32 Border = new(133, 132, 128, 255);
        private static readonly Color32 NewPatch = new(128, 127, 121, 255), TarPatch = new(94, 95, 94, 255), PaleAsphalt = new(106, 107, 106, 255), FreshAsphalt = new(79, 80, 82, 255), Pore = new(112, 112, 109, 255);
        private static readonly Color32 Weed = new(90, 101, 58, 255), WeedLight = new(107, 117, 66, 255);

        private readonly struct Look {
            public readonly Color32 Base, Light, Dark, Seam, Face;

            public Look(Color32 tone, Color32 light, Color32 dark, Color32 seam, Color32 face) => (Base, Light, Dark, Seam, Face) = (tone, light, dark, seam, face);
        }

        // Место на полосе: сколько от стены, сколько вдоль неё и чья это стена
        private struct Place {
            public float Out, Along, Length;

            // Сколько до межи, где полоса обрывается
            public float ToLimit;
            public int Wall;

            // Насколько далеко до диагонали угла. У прямой стены бесконечность
            public float ToCorner;
            public bool IsFront, IsSide;
        }

        public static Color32 GetColor(Vector2 point, ApronPlan[] aprons) => GetColor(point, aprons, out _);

        // isBeyond — за полосой, в промежутке до тротуара
        public static Color32 GetColor(Vector2 point, ApronPlan[] aprons, out bool isBeyond) {
            isBeyond = false;
            foreach (ApronPlan apron in aprons) {
                if (TryFind(apron, point, out Place place) && GetColor(apron, place, point) is { a: > 0 } color) {
                    isBeyond = place.Out >= apron.Width;
                    return color;
                }
            }

            return default;
        }

        private static bool TryFind(ApronPlan apron, Vector2 point, out Place place) {
            // Полоса чуть заходит под стену, иначе между ними просвечивает трава
            const float under = 2f * Pixel;
            place = new Place { Out = float.MaxValue };
            RectInt limit = apron.Limit;
            place.ToLimit = Mathf.Min(Mathf.Min(point.x - limit.xMin, limit.xMax - point.x - 1f), Mathf.Min(point.y - limit.yMin, limit.yMax - point.y - 1f)) + 0.5f;
            if (point.x < limit.xMin - 0.5f || point.x > limit.xMax - 0.5f || point.y < limit.yMin - 0.5f || point.y > limit.yMax - 0.5f) {
                return false;
            }

            for (int i = 0; i < apron.Blocks.Count; i++) {
                RectInt block = apron.Blocks[i];
                float left = block.xMin - 0.5f - point.x, right = point.x - block.xMax + 0.5f, below = block.yMin - 0.5f - point.y, above = point.y - block.yMax + 0.5f;
                float across = Mathf.Max(left, right), upright = Mathf.Max(below, above), distance = Mathf.Max(across, upright);
                if (distance < -under) {
                    return false;
                }

                distance = Mathf.Max(distance, 0f);

                if (distance >= place.Out) {
                    continue;
                }

                bool isSide = across > upright;
                place.Out = distance;
                place.IsSide = isSide;
                place.IsFront = !isSide && below > above;
                place.Along = isSide ? -below : -left;
                place.Length = isSide ? block.height : block.width;
                place.Wall = i * 4 + (isSide ? left > right ? 0 : 1 : below > above ? 2 : 3);
                place.ToCorner = across > 0f && upright > 0f ? Mathf.Abs(across - upright) : float.MaxValue;
            }

            return place.Out < apron.Width || IsJoined(apron, place);
        }

        // Тротуар рядом, и до него замощено без полоски травы
        private static bool IsJoined(ApronPlan apron, Place place) {
            bool[] wall = apron.Joined?[place.Wall];
            return place.Out < ApronPlan.Reach && GetBeyond(place) < apron.Width && wall != null && wall[Mathf.Clamp(Mathf.FloorToInt(place.Along), 0, wall.Length - 1)];
        }

        // Насколько точка дальше конца стены. Напротив стены меньше нуля
        private static float GetBeyond(Place place) => Mathf.Max(-place.Along, place.Along - place.Length);

        private static Color32 GetColor(ApronPlan apron, Place place, Vector2 point) {
            // Глубже трава из шва не достаёт, как бы ни искрошился край
            const float mostLost = 1.35f;
            bool isOld = apron.Kind is SurfaceKind.ApronOldConcrete or SurfaceKind.ApronAsphalt, isSeamless = apron.Kind == SurfaceKind.ApronAsphalt, isJoined = IsJoined(apron, place);
            // Плита, в которой лежит точка. За углом стены плита та же, что у её конца
            int count = Mathf.Max(1, Mathf.RoundToInt(place.Length / apron.Slab));
            float slab = place.Length / count, along = place.Along;
            int number = Mathf.Clamp(Mathf.FloorToInt(along / slab), 0, count - 1), wall = apron.Seed * 8 + place.Wall;
            float inside = along - number * slab;
            float edge = isJoined ? apron.Width - Mathf.Max(0f, GetBeyond(place)) : apron.Width - place.Out - (isOld && apron.Width - place.Out < mostLost ? GetLoss(apron, place, point, number, count, slab, inside, wall) : 0f);
            bool isFront = place.IsFront && !isJoined && edge <= place.ToLimit;
            edge = Mathf.Min(edge, place.ToLimit);
            if (edge <= 0f) {
                return default;
            }

            Look look = GetLook(apron);
            // Полоса чуть выше земли: к нам обращён её торец, с остальных сторон только тонкая линия
            if (edge < (isFront ? 3f : 1f) * Pixel) {
                return apron.Kind == SurfaceKind.ApronTiles ? GreyTiles.Face : look.Face;
            }

            if (apron.Kind == SurfaceKind.ApronTiles) {
                return GetTile(look, apron, place, edge);
            }

            if (!isJoined && IsWeed(apron, point, place, edge, number, count, inside, slab, wall)) {
                return GetNoise(point, 4.7f) > 0.55f ? WeedLight : Weed;
            }

            // Асфальт кладут сплошной полосой, стык в нём редкий и неровный
            bool isSeam = number > 0 && along < place.Length && (!isSeamless || IsAsphaltSeam(number));
            float fromSeam = isSeamless ? inside - Pixel * Mathf.Floor(3f * GetNoise(Snap(point), 1.9f)) : inside;
            if (!isSeamless && place.ToCorner < Pixel * 0.75f || isSeam && fromSeam is >= 0f and < Pixel) {
                return look.Seam;
            }

            // Кромка шва, на которую падает свет
            if (!isSeamless && (isSeam && inside < 2f * Pixel || !isOld && isFront && edge < 4f * Pixel)) {
                return look.Light;
            }

            if (isOld) {
                Color32 worn = GetWorn(look, apron, place, number, count, slab, inside, wall, point);
                if (worn.a > 0) {
                    return worn;
                }
            }

            int tone = isSeamless ? 0 : GetTone(number, wall);
            Color32 color = tone == 0 ? look.Base : tone == 1 ? look.Dark : look.Light;
            if (!isSeamless) {
                // У цоколя намыло грязи, дальше редкие поры
                if (place.Out < Pixel * (2f + 5f * GetNoise(Snap(point), 1.3f))) {
                    return Darken(tone == 2 ? look.Base : look.Dark, tone == 1 ? 6 : 0);
                }

                if (RoadPainter.GetHash(Mathf.FloorToInt(point.x * Pixels), Mathf.FloorToInt(point.y * Pixels), 219) < 0.0014f) {
                    return isOld ? look.Seam : Pore;
                }
            }

            // Пятна в полметра и больше: у старой полосы заметные, у новой едва
            float stain = GetNoise(Snap(point), 0.55f) + (GetNoise(Snap(point), 2.9f) - 0.5f) * 0.25f;
            return stain > (isOld ? 0.66f : 0.72f) ? look.Dark : isSeamless && stain < 0.3f ? look.Light : color;
        }

        // Ноль обычный, один темнее, два светлее. У соседних плит он всегда разный
        private static int GetTone(int number, int wall) {
            int own = Mathf.FloorToInt(Hash(number, wall, 0) * 3f);
            if (number % 2 == 0) {
                return own;
            }

            int before = GetTone(number - 1, wall), after = GetTone(number + 1, wall);
            while (own == before || own == after) {
                own = (own + 1) % 3;
            }

            return own;
        }

        private static Color32 Darken(Color32 color, int step) => new((byte)(color.r - step), (byte)(color.g - step), (byte)(color.b - step), 255);

        private static bool IsAsphaltSeam(int number) => number % 4 == 3;

        private static Look GetLook(ApronPlan apron) => apron.Kind switch {
            SurfaceKind.ApronConcrete => Concrete,
            SurfaceKind.ApronAsphalt => Asphalt,
            SurfaceKind.ApronTiles => apron.Seed % 2 == 0 ? GreyTiles : WarmTiles,
            _ => OldConcrete
        };

        // Насколько край искрошился и зарос. По углам ноль, иначе две стороны там не сошлись бы
        private static float GetLoss(ApronPlan apron, Place place, Vector2 point, int number, int count, float slab, float inside, int wall) {
            const float ragged = 0.2f, grown = 0.4f, calm = 1.5f, facet = 0.45f;
            Vector2 snapped = Snap(point);
            float line = (place.IsSide ? snapped.y : snapped.x) + apron.Seed * 0.37f;
            // Излом прямыми кусками, а не волной
            int knot = Mathf.FloorToInt(line / facet);
            float loss = Mathf.Lerp(GetGrown(knot), GetGrown(knot + 1), line / facet - knot) * grown * 2f + Mathf.Max(0f, Mathf.PerlinNoise(line * 1.3f + 100f, wall * 1.7f) - 0.42f) * ragged;
            loss *= Mathf.Clamp01(Mathf.Min(place.Along, place.Length - place.Along) / calm);
            // Отколотый угол плиты, с любой стороны шва и любого размера
            float toSeam = Mathf.Min(inside, slab - inside);
            int seam = inside > slab / 2f ? number + 1 : number;
            bool isLeft = seam > number, isChipped = seam > 0 && seam < count && Hash(seam, wall, 1) < 0.22f && isLeft == Hash(seam, wall, 13) < 0.5f;
            if (isChipped && (apron.Kind != SurfaceKind.ApronAsphalt || IsAsphaltSeam(seam))) {
                float chip = Mathf.Lerp(0.18f, 0.5f, Hash(seam, wall, 14)), slope = Mathf.Lerp(0.6f, 1.5f, Hash(seam, wall, 15));
                loss = Mathf.Max(loss, chip - toSeam * slope + 0.16f * (GetNoise(snapped, 2.3f) - 0.5f));
            }

            return loss;

            float GetGrown(int index) => Mathf.Max(0f, Mathf.PerlinNoise(index * facet * 0.5f + 300f, wall * 1.7f) - 0.5f);
        }

        // Трава в шве у самого края и редкие кустики вдоль кромки
        private static bool IsWeed(ApronPlan apron, Vector2 point, Place place, float edge, int number, int count, float inside, float slab, int wall) {
            const float width = 0.17f;
            bool isNew = apron.Kind == SurfaceKind.ApronConcrete, isSeamless = apron.Kind == SurfaceKind.ApronAsphalt;
            float chance = isNew ? 0.12f : isSeamless ? 0.6f : 0.3f;
            int seam = inside > slab / 2f ? number + 1 : number;
            // В двух швах подряд она не растёт
            if (seam <= 0 || seam >= count || Hash(seam, wall, 2) > chance || Hash(seam - 1, wall, 2) <= chance && seam % 2 == 0 || isSeamless && !IsAsphaltSeam(seam)) {
                return false;
            }

            float aside = Mathf.Abs(seam > number ? slab - inside : inside), length = isNew ? 0.2f : 0.15f + 0.6f * Hash(seam, wall, 3);
            return edge < length && aside < width * (1f - edge / length) + 0.12f * (GetNoise(Snap(point), 4.7f) - 0.5f);
        }

        // Трещины и заплаты. Прозрачное — плита целая
        private static Color32 GetWorn(Look look, ApronPlan apron, Place place, int number, int count, float slab, float inside, int wall, Vector2 point) {
            const float patchChance = 0.14f, crackChance = 0.5f, alongChance = 0.1f;
            float kind = Hash(number, wall, 4);
            // Две заплаты подряд читаются узором
            if (kind < patchChance && (number == 0 || Hash(number - 1, wall, 4) >= patchChance)) {
                // Залито от шва до шва или куском посередине
                bool isWhole = kind < patchChance * 0.4f && number > 0 && number < count - 1, isAsphalt = apron.Kind == SurfaceKind.ApronAsphalt;
                float from = isWhole ? 0f : slab * (0.12f + 0.3f * Hash(number, wall, 5)), to = isWhole ? slab : from + slab * (0.25f + 0.25f * Hash(number, wall, 6));
                float near = isWhole || Hash(number, wall, 7) < 0.5f ? 0f : apron.Width * 0.35f;
                float rough = Pixel * 5f * (GetNoise(Snap(point), 1.9f) - 0.5f), toEdge = Mathf.Min(Mathf.Min(inside - from, to - inside), place.Out - near);
                // Углы у заплаты срезаны
                toEdge = Mathf.Min(toEdge, (Mathf.Min(inside - from, to - inside) + place.Out - near - 5f * Pixel) * 0.7f) + rough;
                if (place.Along > 0f && place.Along < place.Length && toEdge > 0f) {
                    bool isTar = Hash(number, wall, 8) < 0.5f;
                    if (toEdge < Pixel) {
                        return look.Seam;
                    }

                    // И на заплате свои пятна, иначе она читается дырой
                    float stain = GetNoise(Snap(point), 1.1f) + (GetNoise(Snap(point), 2.9f) - 0.5f) * 0.3f;
                    return Darken(isTar ? isAsphalt ? FreshAsphalt : TarPatch : isAsphalt ? PaleAsphalt : NewPatch, stain > 0.6f ? 6 : stain < 0.38f ? -6 : 0);
                }

                return default;
            }

            if (kind < patchChance + crackChance) {
                // Поперёк полосы, от стены к краю
                float length = Hash(number, wall, 9) < 0.35f ? apron.Width * 0.6f : apron.Width, slope = (Hash(number, wall, 10) - 0.5f) * 1.2f;
                return RoadPainter.IsOnCrack(inside - slab * (0.3f + 0.4f * Hash(number, wall, 11)), place.Out, length, slope, wall * 31 + number) ? look.Seam : default;
            }

            if (kind < patchChance + crackChance + alongChance) {
                // Полоса осела, и трещина идёт вдоль дома
                const float step = 1.3f, bend = 0.5f;
                float passed = inside / step;
                int knot = Mathf.FloorToInt(passed);
                float from = Hash(number * 8 + knot, wall, 16), tilt = (Hash(number * 8 + knot + 1, wall, 16) - from) * bend / step;
                float line = apron.Width * 0.4f + from * bend + tilt * (inside - knot * step);
                return inside < slab * 0.75f && Mathf.Abs(place.Out - line) < Pixel * 0.55f * Mathf.Sqrt(1f + tilt * tilt) ? look.Seam : default;
            }

            return default;
        }

        // Бордюрный камень по краю, внутри кирпичики в перевязку, длинной стороной вдоль стены
        private static Color32 GetTile(Look look, ApronPlan apron, Place place, float edge) {
            const int length = 16, depth = 8, border = 8, stone = 2 * Pixels;
            int along = Mathf.FloorToInt(place.Along * Pixels), fromEdge = Mathf.FloorToInt(edge * Pixels), outwards = Mathf.FloorToInt(place.Out * Pixels);
            if (place.ToCorner < Pixel * 0.75f) {
                return look.Seam;
            }

            if (fromEdge < border) {
                return fromEdge == border - 1 ? look.Seam : GetPart(along, stone) == 0 ? GreyTiles.Seam : Border;
            }

            int row = outwards / depth, shifted = along + (row % 2 == 0 ? 0 : length / 2), brick = Mathf.FloorToInt(shifted / (float)length);
            if (outwards % depth == 0 || GetPart(shifted, length) == 0) {
                return look.Seam;
            }

            float tone = Hash(brick, row + place.Wall * 16, 12);
            return tone > 0.8f ? look.Light : tone < 0.15f ? look.Dark : look.Base;
        }

        private static int GetPart(int value, int step) => value - Mathf.FloorToInt(value / (float)step) * step;

        private static float Hash(int number, int wall, int salt) => RoadPainter.GetHash(number, wall, 220 + salt);

        private static float GetNoise(Vector2 point, float scale) => RoadPainter.GetNoise(point, scale);

        private static Vector2 Snap(Vector2 point) => RoadPainter.Snap(point);
    }
}
