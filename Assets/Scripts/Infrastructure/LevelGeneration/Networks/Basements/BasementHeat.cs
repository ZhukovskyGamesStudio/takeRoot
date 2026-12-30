using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Отопление подвала: от теплового узла к магистралям прохода. Стояки у наружной стены, до которой от прохода далеко,
    // стоят на своей паре труб вдоль неё, остальные подключены к магистралям прямо
    public class BasementHeat {
        private const float FarAway = 13f;
        private const int MinInRow = 3;

        // Труба вдоль ряда стояков: на столько точек от стены и на такой высоте, выше — над дверями. У дома торцом подача и обратка лежат рядом
        private const int ToWall = 22, ToWallAside = 40, FeedHeight = 156, ReturnHeight = 138, HighFeedHeight = 182, HighReturnHeight = 158;

        private readonly BasementAxes _axes;
        private readonly BasementRouter _router;
        private readonly BasementMain[] _mains;
        private readonly System.Func<Vector2Int, Vector3> _getShift;
        private readonly List<Row> _rows = new();
        private readonly List<Vector2Int> _single = new();

        // Трубы от теплового узла: к ним подключаются ближние ряды
        private readonly List<BasementPipe> _sources = new();

        private class Row {
            public List<Vector2Int> Risers;

            // Подача и обратка
            public BasementMain[] Mains;

            // Лежит и напротив теплового узла
            public bool IsBySource;
        }

        // getShift — куда от середины клетки сдвинута обратка, подача — в другую сторону
        public BasementHeat(BasementAxes axes, BasementRouter router, BasementMain feed, BasementMain back, List<Vector2Int> risers, System.Func<Vector2Int, Vector3> getShift, FurniturePlan substation) {
            _axes = axes;
            _router = router;
            _mains = new[] { feed, back };
            _getShift = getShift;
            foreach (Vector2Int riser in risers) {
                router.ReserveRiser(NetworkKind.Heat, false, PipeThickness.Thin, GetTop(riser, 0));
                router.ReserveRiser(NetworkKind.Heat, true, PipeThickness.Thin, GetTop(riser, 1));
            }

            router.MoveRisers();
            foreach (IGrouping<float, Vector2Int> line in risers.GroupBy(r => _axes.ToAxes(r, 0f).y)) {
                if (Mathf.Abs(line.Key - feed.Across) < FarAway || line.Count() < MinInRow) {
                    _single.AddRange(line);
                } else {
                    Split(line.OrderBy(GetDrop).ToList(), substation);
                }
            }
        }

        // Где вдоль дома стояк выходит из потолка
        private float GetDrop(Vector2Int riser) => _router.GetDrop(GetTop(riser, 0)).x;

        // Ряд ложится с той стороны от стены и на той высоте, где реже рвётся.
        // Перед маршем, шахтой и дверью труба не идёт: по сторонам от них свои ряды
        private void Split(List<Vector2Int> line, FurniturePlan substation) {
            float across = _axes.ToAxes(line[0], 0f).y;
            Vector2[] place = GetPlaces(across, substation).OrderBy(p => Enumerable.Range(1, line.Count - 1).Count(i => IsForbidden(p, GetDrop(line[i - 1]), GetDrop(line[i])))).ThenBy(p => CountHidden(p, GetDrop(line[0]), GetDrop(line[^1]))).First();
            bool isBySource = false;
            List<Vector2Int> part = new();
            for (int i = 0; i < line.Count; i++) {
                part.Add(line[i]);
                if (i < line.Count - 1 && !IsForbidden(place, GetDrop(line[i]), GetDrop(line[i + 1]))) {
                    continue;
                }

                if (part.Count > 1) {
                    AddRow(part, place, substation, ref isBySource);
                } else {
                    _single.AddRange(part);
                    _router.MoveRiser(GetTop(line[i], 0), true);
                    _router.MoveRiser(GetTop(line[i], 1), true);
                }

                part = new List<Vector2Int>();
            }
        }

        private bool IsForbidden(Vector2[] place, float start, float end) => place.Any(p => _router.IsForbidden(new Vector3(start, p.x, p.y), new Vector3(end, p.x, p.y)));

        private bool IsForbidden(Vector2[] place, (float Start, float End) reach) => IsForbidden(place, reach.Start, reach.End);

        // Ряд вместе с местом напротив узла
        private (float Start, float End) GetReach(List<Vector2Int> risers, FurniturePlan substation) {
            return (Mathf.Min(risers.Min(GetDrop), _axes.GetAlong(substation.Footprint.min)), Mathf.Max(risers.Max(GetDrop), _axes.GetAlong(substation.Footprint.max)));
        }

        private float CountHidden(Vector2[] place, float start, float end) => place.Sum(p => _router.CountHidden(new Vector3(start, p.x, p.y), new Vector3(end, p.x, p.y)));

        // Где поперёк дома и на какой высоте могут лежать подача и обратка ряда
        private IEnumerable<Vector2[]> GetPlaces(float across, FurniturePlan substation) {
            const float nearFlange = 0.75f;
            int inward = _axes.GetInward(across);
            // Не за наружной стеной и не над самыми патрубками узла
            IEnumerable<int> sides = new[] { inward, -inward }.Where(s => _router.IsInside(new Vector3(0f, across + s * ToWall / 32f, 0f)) && (substation == null || Mathf.Abs(_axes.ToAxes(BasementDevice.GetInput(substation)).y - across - s * ToWall / 32f) >= nearFlange));
            foreach (int side in sides.DefaultIfEmpty(inward)) {
                float near = across + side * ToWall / 32f;
                if (_axes.IsUpright) {
                    yield return new[] { new Vector2(near, ReturnHeight / 32f), new Vector2(across + side * ToWallAside / 32f, ReturnHeight / 32f) };
                } else {
                    yield return new[] { new Vector2(near, FeedHeight / 32f), new Vector2(near, ReturnHeight / 32f) };
                    yield return new[] { new Vector2(near, HighFeedHeight / 32f), new Vector2(near, HighReturnHeight / 32f) };
                }
            }
        }

        // Трубы от теплового узла подключатся к ряду напротив него. Дотянуться до узла может один ряд у стены, и не мимо марша
        private void AddRow(List<Vector2Int> risers, Vector2[] place, FurniturePlan substation, ref bool isBySource) {
            Row row = new() { Risers = risers, Mains = new BasementMain[2] };
            float first = risers.Min(GetDrop), last = risers.Max(GetDrop);
            if (substation != null && !isBySource && !IsForbidden(place, GetReach(risers, substation))) {
                row.IsBySource = isBySource = true;
                (first, last) = GetReach(risers, substation);
            }

            // Крайняя ветка подключится чуть дальше стояка, если там свободно
            // а трубы к узлу обойдут его сбоку
            const float step = 0.25f;
            float tail = row.IsBySource ? 4f : 1f;
            float left = 0f, right = 0f;
            while (left < tail && !IsForbidden(place, first - left - step, first)) {
                left += step;
            }

            while (right < tail && !IsForbidden(place, last, last + right + step)) {
                right += step;
            }

            for (int i = 0; i < 2; i++) {
                row.Mains[i] = new BasementMain(NetworkKind.Heat, i == 1, PipeThickness.Middle, place[i].x, place[i].y);
                _router.Reserve(row.Mains[i], first - left, last + right);
            }

            _rows.Add(row);
        }

        // Город → узел → магистрали
        public void Connect(FurniturePlan substation, PipeStart feed, PipeStart back) {
            // Сначала выходы: трубы с улицы придут сбоку поверх них, дальняя поверх ближней
            for (int i = 0; i < 2; i++) {
                _sources.Add(_router.AddBranch(_mains[i], new PipeStart(_axes.ToAxes(BasementDevice.GetOutput(substation, i)), PipeEnd.Device), PipeThickness.Big));
            }

            foreach (int i in new[] { 0, 1 }.OrderBy(i => Mathf.Abs(_axes.ToAxes(BasementDevice.GetInput(substation, i)).x - feed.Point.x))) {
                _router.Connect(NetworkKind.Heat, i == 1, PipeThickness.Big, i == 0 ? feed : back, _axes.ToAxes(BasementDevice.GetInput(substation, i)));
            }
        }

        public void LayAll() {
            float source = _sources.Count > 0 ? _sources[0].Way[1].y : _mains[0].Across;
            foreach (Row row in _rows.OrderBy(r => Mathf.Abs(r.Mains[0].Across - source)).ToList()) {
                float across = row.Mains[0].Across;
                bool isBySource = row.IsBySource && _sources.Count > 0 && Mathf.Abs(source - across) < FarAway;
                // Ряд, который стоит по дороге к узлу
                Row nearer = _rows.Find(r => r != row && r.IsBySource && (r.Mains[0].Across - source) * (r.Mains[0].Across - across) < 0f);
                for (int i = 0; i < 2; i++) {
                    if (isBySource && nearer != null) {
                        _router.AddBridge(row.Mains[i], nearer.Mains[i], _sources[i].Way[1].x, PipeThickness.Middle);
                    } else if (isBySource) {
                        _router.AddBridge(row.Mains[i], _sources[i], PipeThickness.Middle);
                    } else {
                        _router.AddBridge(row.Mains[i], _mains[i], row.Risers.Average(GetDrop) + i, PipeThickness.Middle);
                    }

                    row.Risers.ForEach(r => AddRiser(row.Mains[i], r, i));
                }
            }

            foreach (Vector2Int riser in _single.OrderByDescending(r => Mathf.Abs(_axes.ToAxes(r, 0f).y - _mains[0].Across)).ThenBy(_axes.GetAlong)) {
                for (int i = 0; i < 2; i++) {
                    AddRiser(_mains[i], riser, i);
                }
            }
        }

        public void Finish() => _rows.ForEach(r => r.Mains.ToList().ForEach(_router.Finish));

        private void AddRiser(BasementMain main, Vector2Int riser, int index) {
            _router.AddBranch(main, new PipeStart(GetTop(riser, index), PipeEnd.Ceiling), PipeThickness.Thin);
        }

        private Vector3 GetTop(Vector2Int riser, int index) {
            return _axes.ToAxes(riser, BasementNetworksPlanner.Ceiling) + _getShift(riser) * (index == 0 ? -1f : 1f);
        }
    }
}
