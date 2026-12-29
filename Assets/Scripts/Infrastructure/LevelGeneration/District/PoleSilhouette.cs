using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Рисунок высокой опоры по точкам: провод, который проходит за ней, под этими точками не виден
    public class PoleSilhouette {
        private const float Pixels = 32f;
        private const byte Opaque = 128;

        private readonly FurniturePlan _pole;
        private readonly RectInt _area;
        private readonly bool[] _isOpaque;

        public PoleSilhouette(FurniturePlan pole, SpriteRenderer view) {
            _pole = pole;
            Sprite sprite = view.sprite;
            RectInt rect = new(Vector2Int.RoundToInt(sprite.rect.position), Vector2Int.RoundToInt(sprite.rect.size));
            _area = new RectInt(Vector2Int.RoundToInt((Vector2)view.bounds.min * Pixels), rect.size);
            Color32[] pixels = sprite.texture.GetPixels32();
            int width = sprite.texture.width;
            _isOpaque = Enumerable.Range(0, rect.width * rect.height).Select(i => pixels[rect.x + i % rect.width + (rect.y + i / rect.width) * width].a > Opaque).ToArray();
        }

        // Где этот провод закрыт опорами. null — нигде
        public static System.Func<Vector2Int, bool> GetHidden(List<PoleSilhouette> poles, StreetLine line) {
            List<PoleSilhouette> near = poles.Where(p => p.IsOver(line)).ToList();
            return near.Count == 0 ? null : pixel => near.Any(p => p.Contains(pixel) && p.IsBefore(line, pixel));
        }

        // Рисунок опоры и провод хотя бы где-то рядом
        private bool IsOver(StreetLine line) {
            Vector2 low = Vector2.Min(line.From, line.To) + Vector2.down * line.Sag, high = Vector2.Max(line.From, line.To);
            return low.x * Pixels <= _area.xMax && high.x * Pixels >= _area.xMin && low.y * Pixels <= _area.yMax && high.y * Pixels >= _area.yMin;
        }

        private bool Contains(Vector2Int pixel) => _area.Contains(pixel) && _isOpaque[pixel.x - _area.x + (pixel.y - _area.y) * _area.width];

        // Провод от самой опоры уходит за неё, если другой его конец дальше от нас
        private bool IsBefore(StreetLine line, Vector2Int pixel) {
            Vector2 from = line.GetGround(0f), to = line.GetGround(1f);
            if (line.FromPole == _pole || line.ToPole == _pole) {
                // Изолятор ближе к нам или дальше самой стойки: провод от него проходит с той же стороны
                const float aside = 0.5f;
                Vector2 own = line.FromPole == _pole ? from : to;
                float depth = own.y - (_pole.Footprint.center.y - 0.5f);
                return Mathf.Abs(depth) > aside ? depth > 0f : line.FromPole == _pole ? to.y > from.y : from.y > to.y;
            }

            // Над какой точкой земли висит этот кусочек провода: дальше она от нас, чем опора, или ближе
            Vector2 way = line.To - line.From;
            float part = way == Vector2.zero ? 0f : Mathf.Clamp01(Vector2.Dot((Vector2)pixel / Pixels - line.From, way) / way.sqrMagnitude);
            return Vector2.Lerp(from, to, part).y > _pole.Footprint.center.y - 0.5f;
        }
    }
}
