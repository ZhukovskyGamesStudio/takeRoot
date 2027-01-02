using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Переходы на перекрёстках. Зебра ложится только там, где с обеих сторон есть тротуар, а через газон до него ведёт мощёная дорожка
    public class ZebraPlanner {
        public const float Width = 5f;

        // Скруглённый конец мощёной дорожки не вылезает за дальний край тротуара
        public const float ToEdge = 0.2f;

        private const float Step = 0.5f, YardDistance = 36f, Apart = 50f;

        private readonly DistrictPlan _plan;

        public ZebraPlanner(DistrictPlan plan) => _plan = plan;

        public void PlanAll() {
            // Сначала большие улицы: у дворового перекрёстка рядом с ними своя зебра уже не нужна
            foreach (RoadLine road in _plan.Roads.Where(r => r.HasSidewalks).OrderByDescending(r => r.Width).ToList()) {
                List<float> places = new();
                foreach (RoadLine other in _plan.Roads.Where(r => r != road && r.HasSidewalks).OrderByDescending(r => r.HasMarking).ToList()) {
                    AddAtCrossing(road, other, places);
                }

                if (!places.Any(p => _plan.Area.Contains(Vector2Int.RoundToInt(CityCurve.GetPoint(road.Points, p).point)))) {
                    AddLonely(road, places);
                }

                if (places.Count > 0) {
                    _plan.Zebras[road] = places;
                }
            }
        }

        // На длинной улице без перекрёстков переход напротив магазина, у въезда во двор или посередине
        private void AddLonely(RoadLine road, List<float> places) {
            const float shortest = 100f, toShop = 60f, toJunction = 14f, maxShift = 24f;
            const int margin = 12;
            RectInt inner = new(_plan.Area.xMin + margin, _plan.Area.yMin + margin, _plan.Area.width - 2 * margin, _plan.Area.height - 2 * margin);
            List<float> inside = Enumerable.Range(0, Mathf.FloorToInt(CityCurve.GetLength(road.Points)) + 1).Select(i => (float)i).Where(a => inner.Contains(Vector2Int.RoundToInt(CityCurve.GetPoint(road.Points, a).point))).ToList();
            if (inside.Count < shortest || IsNarrow(road)) {
                return;
            }

            List<float> targets = _plan.Houses.Where(h => h.Plan.IsShop).Select(h => new Vector2(h.Area.center.x, h.Area.yMin)).Select(d => CityCurve.GetNearest(road.Points, d)).Where(n => n.distance < toShop).OrderBy(n => n.distance).Select(n => n.along).ToList();
            targets.AddRange(_plan.Roads.Where(r => r != road && !r.IsPocket && !r.IsYard).SelectMany(r => new[] { r.Points[0], r.Points[^1] }).Select(p => CityCurve.GetNearest(road.Points, p)).Where(n => n.distance < road.Width).Select(n => n.along + toJunction));
            targets.Add(inside[inside.Count / 2]);
            foreach (float target in targets) {
                for (float shift = 0f; shift <= maxShift; shift++) {
                    foreach (float along in new[] { target + shift, target - shift }) {
                        if (along >= inside[0] && along <= inside[^1] && TryAdd(road, along)) {
                            places.Add(along);
                            return;
                        }
                    }
                }
            }
        }

        // Между остановками по разные стороны улицы, если рядом ещё нет перехода
        public void AddBetween(RoadLine road, float from, float to) {
            const float maxShift = 16f;
            float middle = (from + to) / 2f, length = CityCurve.GetLength(road.Points);
            List<float> places = _plan.Zebras.GetValueOrDefault(road) ?? new List<float>();
            if (places.Any(p => Mathf.Abs(p - middle) < Apart)) {
                return;
            }

            for (float shift = 0f; shift <= maxShift; shift++) {
                foreach (float along in new[] { middle + shift, middle - shift }) {
                    if (along > 0f && along < length && TryAdd(road, along)) {
                        places.Add(along);
                        _plan.Zebras[road] = places;
                        return;
                    }
                }
            }
        }

        // Тротуар одной улицы переходит через другую
        private void AddAtCrossing(RoadLine road, RoadLine other, List<float> places) {
            const float meeting = 1.5f, maxShift = 8f;
            // Через большой перекрёсток переходят с обеих сторон, а у дворового хватает одного перехода
            float apart = road.HasMarking && other.HasMarking ? 2f * Width : Apart;
            // Две улицы вышли почти напротив друг друга: между ними хватает одного перехода
            const float betweenCrossings = 26f;
            List<float> others = new(places);
            float target = other.Width / 2f + other.Lawn + other.Sidewalk / 2f, length = CityCurve.GetLength(road.Points);
            CityWalk walk = new(road.Points);
            Vector2[] samples = Enumerable.Range(0, Mathf.FloorToInt(length / Step) + 1).Select(i => walk.GetPoint(i * Step).point).ToArray();
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(other.Points);
            float[] distances = samples.Select(p => p.x > min.x - target && p.x < max.x + target && p.y > min.y - target && p.y < max.y + target ? CityCurve.GetNearest(other.Points, p).distance : float.MaxValue).ToArray();
            if (!distances.Any(d => d < meeting)) {
                return;
            }

            int reach = Mathf.CeilToInt(target * 1.6f / Step);
            for (int i = 1; i < distances.Length; i++) {
                bool isLeaving = distances[i] >= target;
                if (distances[i - 1] < target != isLeaving || !distances.Skip(i - reach).Take(2 * reach).Any(d => d < meeting)) {
                    continue;
                }

                // Напротив выходит чужой проезд: переход чуть дальше от перекрёстка
                for (float shift = 0f; shift <= maxShift; shift++) {
                    float along = i * Step + (isLeaving ? shift : -shift);
                    if (along > 0f && along < length && places.All(p => Mathf.Abs(p - along) > apart) && others.All(p => Mathf.Abs(p - along) > betweenCrossings) && !(IsNarrow(road) && IsNearOther(road, along)) && TryAdd(road, along)) {
                        places.Add(along);
                        break;
                    }
                }
            }
        }

        private static bool IsNarrow(RoadLine road) => road.Width < 10f;

        // У перекрёстка дворовых улиц хватает одного перехода
        private bool IsNearOther(RoadLine road, float along) {
            Vector2 point = CityCurve.GetPoint(road.Points, along).point;
            return _plan.Zebras.Where(z => IsNarrow(z.Key)).Any(z => z.Value.Any(a => Vector2.Distance(CityCurve.GetPoint(z.Key.Points, a).point, point) < YardDistance));
        }

        private bool TryAdd(RoadLine road, float along) {
            (Vector2 point, Vector2 direction) = CityCurve.GetPoint(road.Points, along);
            if (!_plan.Area.Contains(Vector2Int.RoundToInt(point))) {
                return true;
            }

            Vector2 normal = Vector2.Perpendicular(direction);
            if (!IsStraight(road, along, direction)) {
                return false;
            }

            if (!IsReachable(road, point, normal, direction) || !IsReachable(road, point, -normal, direction)) {
                return false;
            }

            AddRamp(road, point, normal, direction);
            AddRamp(road, point, -normal, direction);
            return true;
        }

        // У поворота бордюр идёт дугой: она срезала бы полосы, а напротив оказался бы угол газона
        private bool IsStraight(RoadLine road, float along, Vector2 direction) {
            const float straight = 0.995f, sameSide = 0.5f;
            float reach = Width / 2f + road.Width / 2f + sameSide, length = CityCurve.GetLength(road.Points);
            for (float shift = -reach; shift <= reach; shift++) {
                float at = along + shift;
                bool isBeyond = at <= 0f || at >= length;
                if (isBeyond && IsCorner(road, at <= 0f ? road.Points[0] : road.Points[^1]) || !isBeyond && Vector2.Dot(CityCurve.GetPoint(road.Points, at).direction, direction) < straight) {
                    return false;
                }
            }

            return true;
        }

        // Две улицы сошлись концами: это тоже поворот, а не перекрёсток
        private bool IsCorner(RoadLine road, Vector2 end) {
            const float joint = 3f;
            List<RoadLine> met = _plan.Roads.Where(r => r != road && r.HasSidewalks && CityCurve.IsNear(r.Points, end, joint)).ToList();
            return met.Count == 1 && (Vector2.Distance(met[0].Points[0], end) < joint || Vector2.Distance(met[0].Points[^1], end) < joint);
        }

        // От бордюра до тротуара нет чужого асфальта, и сам тротуар здесь есть
        private bool IsReachable(RoadLine road, Vector2 point, Vector2 aside, Vector2 direction) {
            const float half = Width / 2f + 0.5f, gap = 0.5f;
            for (float across = road.Width / 2f; across <= road.Reach - road.Sidewalk / 2f; across += 1f) {
                foreach (float shift in new[] { -half, 0f, half }) {
                    Vector2 place = point + aside * across + direction * shift;
                    if (_plan.Roads.Any(r => r != road && (r.IsPaved || r.IsYard) && CityCurve.IsNear(r.Points, place, r.Width / 2f + gap)) || _plan.Lots.Any(l => l.Contains(Vector2Int.RoundToInt(place)))) {
                        return false;
                    }
                }
            }

            return true;
        }

        // Там, где через газон уже идёт тротуар поперечной улицы, мостить нечего
        private void AddRamp(RoadLine road, Vector2 point, Vector2 aside, Vector2 direction) {
            const float half = Width / 2f, narrow = 1f;
            float from = road.Width / 2f, to = road.Width / 2f + road.Lawn;
            if (road.Lawn < narrow || new[] { -half + narrow, 0f, half - narrow }.All(s => new[] { from + 0.5f, from + 0.35f * road.Lawn, from + 0.65f * road.Lawn, to }.All(a => IsOnSidewalk(road, point + aside * a + direction * s)))) {
                return;
            }

            // Середина дорожки у самого бордюра: скруглённый конец прячется под асфальт
            _plan.AddTrail(new List<Vector2> { point + aside * from, point + aside * (to + road.Sidewalk - half - ToEdge) }, half, true);
        }

        // За концом улицы её тротуаров нет
        private bool IsOnSidewalk(RoadLine road, Vector2 place) => _plan.Roads.Any(r => {
            if (r == road || !r.HasSidewalks || !CityCurve.IsNear(r.Points, place, r.Reach)) {
                return false;
            }

            (float distance, float along) = CityCurve.GetNearest(r.Points, place);
            return distance > r.Width / 2f + r.Lawn && along > Step && along < CityCurve.GetLength(r.Points) - Step;
        });
    }
}
