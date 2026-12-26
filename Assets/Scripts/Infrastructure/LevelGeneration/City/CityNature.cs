using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Река, ручьи с прудами и железная дорога. Всё это появилось раньше улиц, и улицы под них подстраиваются
    public class CityNature {
        private const float Step = 25f, FloodPlain = 26f, TrackMargin = 16f, YardStep = 5.5f;

        private readonly Random _random;
        private readonly CityPlan _plan;

        public List<Vector2> River { get; private set; }
        public List<Vector2> Railway { get; private set; }
        public Vector2 Station { get; private set; }

        // С какой стороны от путей стоит вокзал: со стороны центра
        public Vector2 StationSide { get; private set; }

        public CityNature(Random random, CityPlan plan) {
            _random = random;
            _plan = plan;
        }

        public void Create() {
            float riverAngle = _random.Range(0f, 360f);
            AddRiver(riverAngle);
            AddStreams(riverAngle);
            AddRailway(riverAngle);
        }

        // Чаще речка в 15–40 метров посреди города, изредка большая река, и тогда город стоит на одном берегу
        private void AddRiver(float angle) {
            bool isBig = _random.Chance(0.2f);
            float width = isBig ? _random.Range(130f, 220f) : _random.Range(14f, 38f);
            float distance = isBig ? _random.Range(550f, 850f) : _random.Range(220f, 750f);
            River = CreateWave(angle, distance, isBig ? 90f : 110f, isBig ? 2400f : 1300f, isBig ? 30f : 45f, 480f);
            Add(River, width);
        }

        // Ручей впадает в реку, на нём плотины с прудами
        private void AddStreams(float riverAngle) {
            int count = _random.Range(1, 2);
            for (int i = 0; i < count; i++) {
                (Vector2 mouth, Vector2 direction) = CityCurve.GetPoint(River, CityCurve.GetNearest(River, _plan.Center).along + _random.Range(500f, 1300f) * (i == 0 ? 1 : -1));
                Vector2 toCity = Vector2.Perpendicular(direction);
                if (Vector2.Dot(toCity, _plan.Center - mouth) < 0f == _random.Chance(0.75f)) {
                    toCity = -toCity;
                }

                float length = _random.Range(1500f, 2600f), phase = _random.Range(0f, 6f);
                List<Vector2> stream = new();
                for (float along = 0f; along < length; along += Step) {
                    stream.Add(mouth + toCity * along + direction * (Mathf.Sin(along / 260f + phase) - Mathf.Sin(phase)) * 55f);
                }

                Add(stream, 5f);
                AddPonds(stream);
            }
        }

        private void AddPonds(List<Vector2> stream) {
            float along = _random.Range(150f, 400f), total = CityCurve.GetLength(stream);
            for (int i = 0; along < total - 300f && i < 3; i++) {
                // Один пруд обычно большой, остальные — на пару лодок
                float length = i == 0 ? _random.Range(180f, 420f) : _random.Range(70f, 150f), halfWidth = length * _random.Range(0.13f, 0.2f);
                List<Vector2> left = new(), right = new();
                for (float t = 0f; t <= 1.001f; t += 0.05f) {
                    (Vector2 point, Vector2 direction) = CityCurve.GetPoint(stream, along + length * t);
                    // У плотины пруд широкий, вверх по ручью сходит на нет
                    float width = halfWidth * Mathf.Sqrt(Mathf.Clamp01(1f - t)) * (1f + 0.15f * Mathf.Sin(t * 14f + i)) * Mathf.Clamp01(0.7f + t * 4f) + 3f;
                    left.Add(point + Vector2.Perpendicular(direction) * width);
                    right.Insert(0, point - Vector2.Perpendicular(direction) * width);
                }

                List<Vector2> shore = left.Concat(right).ToList();
                _plan.Water.Add(new CityWater { Points = shore, IsPond = true });
                _plan.Ground.DrawPolygon(shore, GroundFlags.Water);
                _plan.Ground.DrawLine(shore, 20f, GroundFlags.Shore);
                along += length + _random.Range(250f, 600f);
            }
        }

        private void Add(List<Vector2> points, float width) {
            _plan.Water.Add(new CityWater { Points = points, Width = width });
            _plan.Ground.DrawLine(points, width, GroundFlags.Water);
            _plan.Ground.DrawLine(points, width + (width > 10f ? FloodPlain * 2f : 16f), GroundFlags.Shore);
        }

        private void AddRailway(float riverAngle) {
            // Пути идут почти вдоль сторон карты: наискосок их не нарисовать
            float angle = _random.Pick(new[] { 0f, 90f, 180f, 270f }) + _random.Range(-16f, 16f);
            Railway = CreateWave(angle, _random.Range(450f, 1300f), 160f, 5200f, 0f, 1000f);
            (_, float nearest) = CityCurve.GetNearest(Railway, _plan.Center);
            (Station, _) = CityCurve.GetPoint(Railway, nearest);
            Vector2 direction = CityCurve.GetPoint(Railway, nearest).direction;
            Vector2 side = Vector2.Perpendicular(direction);
            StationSide = Vector2.Dot(side, _plan.Center - Station) > 0f ? side : -side;
            AddTrack(Railway, false);
            AddTrack(CityCurve.Shift(Railway, YardStep), false);

            // Станция разрастается от города, чтобы к вокзалу не ходить через все пути
            int tracks = _random.Range(4, 8);
            float away = Vector2.Dot(StationSide, side) > 0f ? -1f : 1f;
            for (int i = 1; i <= tracks; i++) {
                float half = _random.Range(420f, 620f) - i * 28f, shift = away > 0f ? (i + 1) * YardStep : -i * YardStep;
                List<Vector2> track = CityCurve.Shift(CityCurve.Cut(Railway, nearest - half, nearest + half), shift);
                track.Insert(0, CityCurve.GetPoint(Railway, nearest - half - 70f).point);
                track.Add(CityCurve.GetPoint(Railway, nearest + half + 70f).point);
                AddTrack(track, true);
            }
        }

        // Ветка отходит от путей плавной дугой и кончается на заводском дворе
        public void AddFactoryTrack(Vector2 target) {
            const float back = 260f;
            (float distance, float along) = CityCurve.GetNearest(Railway, target);
            float sign = _random.Chance(0.5f) ? 1f : -1f;
            (Vector2 start, Vector2 direction) = CityCurve.GetPoint(Railway, along - sign * (back + distance * 0.3f));
            List<Vector2> branch = CityCurve.Bend(start, start + direction * sign * back, target);
            if (branch.Any(p => _plan.Ground.Has(p, GroundFlags.Reserved | GroundFlags.Water))) {
                return;
            }

            AddTrack(branch, true);
            AddTrack(CityCurve.Shift(branch.Skip(branch.Count / 2).ToList(), 7f), true);
        }

        private void AddTrack(List<Vector2> points, bool isSiding) {
            _plan.Tracks.Add(new CityTrack { Points = points, IsSiding = isSiding });
            _plan.Ground.DrawLine(points, isSiding ? 12f : TrackMargin * 2f, GroundFlags.Track);
        }

        // Плавная линия через всю карту, которая проходит на заданном расстоянии от центра
        private List<Vector2> CreateWave(float angle, float distance, float swing, float period, float smallSwing, float smallPeriod) {
            const float reach = 5200f;
            Vector2 direction = new(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad)), side = Vector2.Perpendicular(direction);
            float phase = _random.Range(0f, 6.28f), smallPhase = _random.Range(0f, 6.28f);
            float GetSwing(float along) => swing * Mathf.Sin(along / period * 6.28f + phase) + smallSwing * Mathf.Sin(along / smallPeriod * 6.28f + smallPhase);
            List<Vector2> points = new();
            for (float along = -reach; along <= reach; along += Step) {
                points.Add(_plan.Center + direction * along + side * (distance + GetSwing(along) - GetSwing(0f)));
            }

            return points;
        }
    }
}
