using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Красит покрытие площадки внутри бордюра. Без лямбд и выделений памяти: вызывается на каждый пиксель
    public static class SurfacePaint {
        private const int Pixels = 32;
        private const float Line = 0.19f, Center = 3f;

        // От края площадки до поля; снизу остаётся место для турника и лавок
        private const int Aside = 2, Yard = 8, Behind = 3;

        private static readonly Color32 White = new(190, 192, 186, 255), WornWhite = new(150, 152, 149, 255);
        private static readonly Rubber Red = new(new(136, 82, 66, 255), new(154, 98, 78, 255), new(120, 71, 58, 255));
        private static readonly Rubber Green = new(new(74, 98, 82, 255), new(90, 114, 95, 255), new(64, 86, 72, 255));
        private static readonly Rubber Blue = new(new(72, 93, 114, 255), new(88, 109, 129, 255), new(62, 81, 101, 255));
        private static readonly Rubber Sand = new(new(166, 140, 98, 255), new(181, 156, 114, 255), new(150, 125, 87, 255));
        private static readonly Rubber Grey = new(new(92, 93, 95, 255), new(105, 106, 107, 255), new(81, 82, 84, 255));
        private static readonly Rubber Asphalt = new(new(88, 89, 90, 255), new(99, 100, 100, 255), new(79, 80, 82, 255));
        private static readonly Color32 Seam = new(74, 75, 77, 255), Crack = new(64, 65, 67, 255);
        private static readonly Rubber Patch = new(new(78, 79, 81, 255), new(88, 89, 90, 255), new(69, 70, 72, 255));

        // Поле внутри спортплощадки: по нему ставят ворота и щиты
        public static RectInt GetField(RectInt ground) => new(ground.xMin + Aside, ground.yMin + Yard, ground.width - 2 * Aside, ground.height - Yard - Behind);

        public static Color32 GetColor(SurfaceKind kind, RectInt area, Vector2 point, List<Vector3> islands) {
            // Середина клетки в целых координатах, а площадка начинается с её угла
            Vector2 local = point - area.min + Vector2.one / 2f;
            Vector2Int pixel = Vector2Int.FloorToInt(point * Pixels);
            switch (kind) {
                case SurfaceKind.GreenRubber:
                    return Green.Get(pixel);
                case SurfaceKind.SandRubber:
                    return Sand.Get(pixel);
                case SurfaceKind.GreenWithIslands:
                    return (IsIsland(local, islands) ? Sand : Green).Get(pixel);
                case SurfaceKind.BlueWithIslands:
                    return (IsIsland(local, islands) ? Sand : Blue).Get(pixel);
                case SurfaceKind.RubberTiles:
                    return GetTile(pixel);
                case SurfaceKind.FootballGreen:
                    return GetFootball(area, local, pixel);
                case SurfaceKind.BasketballBlue:
                    return GetBasketball(area, local, pixel, false);
                case SurfaceKind.BasketballAsphalt:
                    return GetBasketball(area, local, pixel, true);
                default:
                    return Red.Get(pixel);
            }
        }

        // Круги другого цвета лежат под качелями и горкой: там мягче. x, y — середина, z — радиус
        public static List<Vector3> GetIslands(RectInt area, IEnumerable<FurniturePlan> objects) {
            const float spare = 0.5f, toEdge = 1f;
            List<Vector3> islands = new();
            foreach (FurniturePlan item in objects) {
                RectInt footprint = item.Footprint;
                if (item.Type is not (FurnitureType.Swing or FurnitureType.Slide or FurnitureType.PlayTown) || !area.Overlaps(footprint)) {
                    continue;
                }

                // До бордюра не меньше клетки, иначе от круга отрезается узкий ломтик
                float radius = Mathf.Min(footprint.width / 2f + spare, area.height / 2f - toEdge);
                Vector2 middle = footprint.center - area.min;
                islands.Add(new Vector3(Mathf.Clamp(middle.x, radius + toEdge, area.width - radius - toEdge), Mathf.Clamp(middle.y, radius + toEdge, area.height - radius - toEdge), radius));
            }

            return islands;
        }

        // Укладчики режут круги по шнуру, поэтому край ровный
        private static bool IsIsland(Vector2 local, List<Vector3> islands) {
            foreach (Vector3 island in islands) {
                if ((local - (Vector2)island).sqrMagnitude < island.z * island.z) {
                    return true;
                }
            }

            return false;
        }

        // Плитка из крошки полметра на полметра. Отдельные плитки темнее
        private static Color32 GetTile(Vector2Int pixel) {
            // Клетка начинается на полклетки раньше своей целой точки
            pixel += new Vector2Int(Pixels / 2, Pixels / 2);
            int x = pixel.x >> 5, y = pixel.y >> 5;
            if ((pixel.x & 31) == 0 || (pixel.y & 31) == 0) {
                return Seam;
            }

            Color32 color = Grey.Get(pixel);
            int shade = GetHash(x, y, 31) > 0.86f ? -5 : GetHash(x, y, 32) > 0.9f ? 5 : 0;
            return new Color32((byte)(color.r + shade), (byte)(color.g + shade), (byte)(color.b + shade), 255);
        }

        private static Color32 GetFootball(RectInt area, Vector2 local, Vector2Int pixel) {
            const float goal = 11f, depth = 7f;
            Vector2 size = new(area.width - 2 * Aside, area.height - Yard - Behind), at = local - new Vector2(Aside, Yard);
            if (!IsWithin(at, size)) {
                return Red.Get(pixel);
            }

            float toEnd = Mathf.Min(at.y, size.y - at.y), fromAxis = Mathf.Abs(at.x - size.x / 2f), side = Mathf.Min(at.x, size.x - at.x);
            bool isLine = side < Line || toEnd < Line || Mathf.Abs(at.y - size.y / 2f) < Line / 2f || IsRing(at - size / 2f, Center)
                || toEnd < depth + Line / 2f && Mathf.Abs(fromAxis - goal / 2f) < Line / 2f || fromAxis < (goal + Line) / 2f && Mathf.Abs(toEnd - depth) < Line / 2f;
            return isLine ? White : Green.Get(pixel);
        }

        private static Color32 GetBasketball(RectInt area, Vector2 local, Vector2Int pixel, bool isAsphalt) {
            const float key = 6.4f, depth = 7.6f, hoop = 2.6f, arc = 8.8f;
            Vector2 size = new(area.width - 2 * Aside, area.height - Yard - Behind), at = local - new Vector2(Aside, Yard);
            if (!IsWithin(at, size)) {
                return isAsphalt ? GetAsphalt(local, pixel) : Grey.Get(pixel);
            }

            bool isFar = at.y > size.y / 2f;
            float toEnd = isFar ? size.y - at.y : at.y, fromAxis = Mathf.Abs(at.x - size.x / 2f), side = Mathf.Min(at.x, size.x - at.x);
            Vector2 toHoop = new(fromAxis, toEnd - hoop), toFreeThrow = new(fromAxis, toEnd - depth);
            bool isKey = fromAxis < key / 2f && toEnd < depth;
            bool isLine = side < Line || toEnd < Line || Mathf.Abs(at.y - size.y / 2f) < Line / 2f || IsRing(at - size / 2f, Center)
                || toEnd < depth + Line / 2f && Mathf.Abs(fromAxis - key / 2f) < Line / 2f || fromAxis < key / 2f && Mathf.Abs(toEnd - depth) < Line / 2f
                || toEnd > depth && IsRing(toFreeThrow, key / 2f)
                || (toEnd > hoop ? IsRing(toHoop, arc) : Mathf.Abs(fromAxis - arc) < Line / 2f);
            if (!isAsphalt) {
                return isLine ? White : (isKey ? Red : Blue).Get(pixel);
            }

            // Под кольцом краску стёрли ноги, у боковых линий она почти цела. Край стёртого рассыпается зерном
            float grain = GetHash(pixel.x >> 1, pixel.y >> 1, 21), trodden = Mathf.Clamp01(1f - toHoop.magnitude / 5f) * 0.14f - (side < 1f ? 0.08f : 0f);
            float worn = GetNoise(local, 0.55f) * 0.6f + GetNoise(local, 2.3f) * 0.4f + trodden + (grain - 0.5f) * 0.24f;
            bool isBare = !isLine || worn > 0.78f || worn > 0.6f && GetHash(pixel.x >> 1, pixel.y >> 1, 22) < 0.4f;
            return isBare || IsCracked(local, 0.075f) || IsPatched(local) ? GetAsphalt(local, pixel) : worn > 0.52f ? WornWhite : White;
        }

        // Старый асфальт: одна заплатка и редкие трещины
        private static Color32 GetAsphalt(Vector2 local, Vector2Int pixel) {
            if (IsPatched(local)) {
                return GetPatchInside(local) < 2.5f / Pixels ? Crack : Patch.Get(pixel);
            }

            return IsCracked(local, 0.045f) ? Crack : Asphalt.Get(pixel);
        }

        // Старая разметка под заплаткой пропала, край залит битумом неровно
        private static bool IsPatched(Vector2 local) => GetPatchInside(local) > 0f;

        private static float GetPatchInside(Vector2 local) {
            const float left = 13f, right = 18f, bottom = 19f, top = 22.5f, step = 3.2f;
            float wide = (GetHash(Mathf.FloorToInt(local.y * step), local.x < 15f ? 1 : 2, 41) - 0.5f) * 0.1f, tall = (GetHash(Mathf.FloorToInt(local.x * step), local.y < 21f ? 1 : 2, 42) - 0.5f) * 0.1f;
            return Mathf.Min(Mathf.Min(local.x - left, right - local.x) + wide, Mathf.Min(local.y - bottom, top - local.y) + tall);
        }

        private static bool IsCracked(Vector2 local, float half) => IsCrack(local.x, local.y, 0f, 9f, 27.5f, 1, half) || IsCrack(local.y, local.x, 0f, 11f, 6.5f, 2, half) || IsCrack(24f - local.x, local.y, 0f, 9f, 11.5f, 3, half);

        // Ломаная трещина от края: along вдоль неё, across поперёк, к концу сходит на нет
        private static bool IsCrack(float along, float across, float from, float to, float middle, int seed, float half) {
            const float kink = 0.55f;
            if (along < from || along > to) {
                return false;
            }

            int knot = Mathf.FloorToInt(along / kink);
            float bend = Mathf.Lerp(GetHash(knot, seed, 11), GetHash(knot + 1, seed, 11), along / kink - knot) * 0.5f + GetHash(knot / 5, seed, 12) * 0.12f + (along - from) * 0.12f;
            return Mathf.Abs(across - middle - bend) < half * Mathf.Clamp01(0.35f + (to - along) * 0.6f);
        }

        private static bool IsWithin(Vector2 at, Vector2 size) => at.x >= 0f && at.y >= 0f && at.x < size.x && at.y < size.y;

        private static bool IsRing(Vector2 from, float radius) => Mathf.Abs(from.magnitude - radius) < Line / 2f;

        private static float GetHash(int x, int y, int salt) {
            uint hash = (uint)(x * 73856093 ^ y * 19349663 ^ salt * 83492791);
            hash = (hash ^ hash >> 13) * 1274126177;
            return ((hash ^ hash >> 16) & 0xffff) / 65536f;
        }

        // Плавный шум от нуля до единицы, крупными пикселями
        private static float GetNoise(Vector2 point, float scale) {
            const float step = 2f / Pixels;
            float x = (Mathf.Floor(point.x / step) + 0.5f) * step * scale, y = (Mathf.Floor(point.y / step) + 0.5f) * step * scale;
            int left = Mathf.FloorToInt(x), low = Mathf.FloorToInt(y);
            float right = Mathf.SmoothStep(0f, 1f, x - left), up = Mathf.SmoothStep(0f, 1f, y - low);
            float bottom = Mathf.Lerp(GetHash(left, low, 3), GetHash(left + 1, low, 3), right), top = Mathf.Lerp(GetHash(left, low + 1, 3), GetHash(left + 1, low + 1, 3), right);
            return Mathf.Lerp(bottom, top, up);
        }

        // Цвет крошки и редкие светлые и тёмные зёрна
        private readonly struct Rubber {
            private readonly Color32 _main, _light, _dark;

            public Rubber(Color32 main, Color32 light, Color32 dark) {
                _main = main;
                _light = light;
                _dark = dark;
            }

            public Color32 Get(Vector2Int pixel) {
                float hash = GetHash(pixel.x >> 1, pixel.y >> 1, 70);
                return hash > 0.94f ? _light : hash < 0.06f ? _dark : _main;
            }
        }
    }
}
