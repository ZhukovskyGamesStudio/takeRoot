using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Светофоры и стоп-линии на перекрёстках улиц с разметкой. Светофор висит только там, где сошлись большие улицы
    public class CrossroadPlanner {
        // Две ширины вместе: главная с любой улицей или две районные
        private const float RegulatedWidth = 28f;

        private const float ToZebra = 1.6f;
        private const int Front = 0, Back = 1, Aside = 2;

        private readonly DistrictPlan _plan;

        public CrossroadPlanner(DistrictPlan plan) => _plan = plan;

        public void PlanAll() {
            foreach ((RoadLine road, List<float> places) in _plan.Zebras.Where(z => z.Key.HasMarking).ToList()) {
                List<(float, int)> lines = new();
                foreach (float zebra in places) {
                    if (FindCrossed(road, zebra) is not { } crossing) {
                        continue;
                    }

                    bool isRegulated = road.Width + crossing.other.Width >= RegulatedWidth;
                    // Без светофора останавливаются только те, кто выезжает на улицу важнее
                    if (!isRegulated && road.Width >= crossing.other.Width) {
                        continue;
                    }

                    lines.Add((zebra - crossing.heading * (ZebraPlanner.Width / 2f + ToZebra), crossing.heading));
                    if (isRegulated) {
                        AddLight(road, zebra, crossing.heading);
                    }
                }

                if (lines.Count > 0) {
                    _plan.StopLines[road] = lines;
                }
            }
        }

        // Какую улицу пересекают за этой зеброй и в какой стороне перекрёсток
        private (RoadLine other, int heading)? FindCrossed(RoadLine road, float zebra) {
            const float meeting = 1.5f, slack = 10f;
            float length = CityCurve.GetLength(road.Points);
            foreach (RoadLine other in _plan.Roads.Where(r => r != road && r.HasMarking).OrderByDescending(r => r.Width)) {
                for (float shift = 1f; shift <= other.Reach + slack; shift++) {
                    foreach (int heading in new[] { 1, -1 }) {
                        float along = zebra + heading * shift;
                        if (along >= 0f && along <= length && CityCurve.IsNear(other.Points, CityCurve.GetPoint(road.Points, along).point, meeting)) {
                            return (other, heading);
                        }
                    }
                }
            }

            return null;
        }

        // Справа по ходу у самого бордюра, между стоп-линией и переходом. Кто едет вниз по экрану, видит его с той стороны.
        // На переходе через поперечную улицу второй светофор стоит на верхнем тротуаре лицом к нам: на него смотрит пешеход
        private void AddLight(RoadLine road, float zebra, int heading) {
            const float across = 0.5f, aside = 0.8f;
            Vector2 ahead = CityCurve.GetPoint(road.Points, zebra).direction * heading, right = new(ahead.y, -ahead.x);
            bool isAcross = Mathf.Abs(ahead.x) > across;
            float before = ZebraPlanner.Width / 2f + aside;
            Put(isAcross ? Aside : ahead.y < 0f ? Back : Front, isAcross && ahead.x < 0f, zebra - heading * before, right);
            if (isAcross) {
                // По ту же сторону от перехода, если там ещё никого нет
                Put(Front, false, zebra + (right.y > 0f ? heading : -heading) * before, right.y > 0f ? right : -right);
            }

            void Put(int view, bool isMirrored, float along, Vector2 side) {
                const float toKerb = 1.1f;
                Vector2 pole = CityCurve.GetPoint(road.Points, along).point + side * (road.Width / 2f + toKerb);
                foreach (int shift in new[] { 0, -1, 1, -2, 2 }) {
                    Vector2 place = pole - ahead * shift;
                    // Стойка посередине двух клеток
                    FurniturePlan light = new() { Type = FurnitureType.TrafficLight, View = view, IsMirrored = isMirrored, Position = new Vector2Int(Mathf.RoundToInt(place.x - 0.5f), Mathf.RoundToInt(place.y)) };
                    if (light.Footprint.GetCells().All(c => _plan.Area.Contains(c) && _plan.IsWalkable(c)) && light.Drawn.yMax <= _plan.Area.yMax && !_plan.Houses.Any(h => h.Drawn.Overlaps(light.Footprint)) && !_plan.IsTouchingPavilion(light.Drawn)) {
                        _plan.AddObject(light);
                        return;
                    }
                }
            }
        }
    }
}
