using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Отопление подвала: от теплового узла к магистралям прохода. Стояки у наружной стены, до которой от прохода далеко,
    // стоят на своей паре труб вдоль неё, остальные подключены к магистралям прямо
    public class BasementHeat {
        private const float FarAway = 13f;
        private const float WidePairShift = 15f / 32f;
        private const int MinInRow = 3;

        // Труба вдоль ряда стояков: на столько точек от стены и на такой высоте. У дома торцом подача и обратка лежат рядом
        private const int ToWall = 22, ToWallAside = 40, FeedHeight = 156, ReturnHeight = 138;

        private readonly BasementAxes _axes;
        private readonly BasementRouter _router;
        private readonly BasementMain[] _mains;
        private readonly HashSet<Vector2Int> _shared;
        private readonly List<Row> _rows = new();
        private readonly List<Vector2Int> _single = new();

        // Трубы от теплового узла: к ним подключаются ближние ряды
        private readonly List<BasementPipe> _sources = new();

        private class Row {
            public List<Vector2Int> Risers;

            // Подача и обратка
            public BasementMain[] Mains;
        }

        // shared — в каких клетках рядом стоят и другие стояки
        public BasementHeat(BasementAxes axes, BasementRouter router, BasementMain feed, BasementMain back, List<Vector2Int> risers, IEnumerable<Vector2Int> shared, FurniturePlan substation) {
            _axes = axes;
            _router = router;
            _mains = new[] { feed, back };
            _shared = shared.ToHashSet();
            foreach (Vector2Int riser in risers) {
                router.ReserveRiser(NetworkKind.Heat, PipeThickness.Thin, GetTop(riser, 0));
                router.ReserveRiser(NetworkKind.Heat, PipeThickness.Thin, GetTop(riser, 1));
            }

            foreach (IGrouping<float, Vector2Int> line in risers.GroupBy(r => _axes.ToAxes(r, 0f).y)) {
                if (Mathf.Abs(line.Key - feed.Across) < FarAway || line.Count() < MinInRow) {
                    _single.AddRange(line);
                } else {
                    AddRow(line.ToList(), line.Key, substation);
                }
            }
        }

        private void AddRow(List<Vector2Int> risers, float across, FurniturePlan substation) {
            const float nearFlange = 0.75f;
            int inward = _axes.GetInward(across);
            // Не над самыми патрубками узла
            if (substation != null && Mathf.Abs(_axes.ToAxes(BasementDevice.GetInput(substation)).y - across - inward * ToWall / 32f) < nearFlange) {
                inward = -inward;
            }

            // Трубы от теплового узла подключатся к ряду напротив него
            List<Vector2Int> ends = substation == null ? risers : risers.Append(substation.Footprint.min).Append(substation.Footprint.max).ToList();
            Row row = new() { Risers = risers, Mains = new BasementMain[2] };
            for (int i = 0; i < 2; i++) {
                int aside = i == 1 && _axes.IsUpright ? ToWallAside : ToWall, height = i == 1 || _axes.IsUpright ? ReturnHeight : FeedHeight;
                row.Mains[i] = new BasementMain(NetworkKind.Heat, i == 1, PipeThickness.Middle, across + inward * aside / 32f, height / 32f);
                _router.Reserve(row.Mains[i], ends.Min(_axes.GetAlong) - 1f, ends.Max(_axes.GetAlong) + 1f);
            }

            _rows.Add(row);
        }

        // Город → узел → магистрали
        public void Connect(FurniturePlan substation, PipeStart feed, PipeStart back) {
            for (int i = 0; i < 2; i++) {
                _router.Connect(NetworkKind.Heat, i == 1, PipeThickness.Big, i == 0 ? feed : back, _axes.ToAxes(BasementDevice.GetInput(substation, i)));
            }

            for (int i = 0; i < 2; i++) {
                _sources.Add(_router.AddBranch(_mains[i], new PipeStart(_axes.ToAxes(BasementDevice.GetOutput(substation, i)), PipeEnd.Device), PipeThickness.Big));
            }
        }

        public void LayAll() {
            float source = _sources.Count > 0 ? _sources[0].Way[1].y : _mains[0].Across;
            foreach (Row row in _rows.OrderBy(r => Mathf.Abs(r.Mains[0].Across - source)).ToList()) {
                float across = row.Mains[0].Across;
                bool isBySource = _sources.Count > 0 && Mathf.Abs(source - across) < FarAway;
                // Ряд, который стоит по дороге к узлу
                Row nearer = _rows.Find(r => r != row && (r.Mains[0].Across - source) * (r.Mains[0].Across - across) < 0f);
                for (int i = 0; i < 2; i++) {
                    if (isBySource && nearer != null) {
                        _router.AddBridge(row.Mains[i], nearer.Mains[i], _sources[i].Way[1].x, PipeThickness.Middle);
                    } else if (isBySource) {
                        _router.AddBridge(row.Mains[i], _sources[i], PipeThickness.Middle);
                    } else {
                        _router.AddBridge(row.Mains[i], _mains[i], (float)row.Risers.Average(_axes.GetAlong) + i, PipeThickness.Middle);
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
            // Полотенцесушитель стоит на стояке рядом с водой или канализацией: пара труб отопления по сторонам от них
            float shift = _shared.Contains(riser) ? WidePairShift : BasementNetworksPlanner.PairShift;
            return _axes.ToAxes(riser, BasementNetworksPlanner.Ceiling) + Vector3.right * (index == 0 ? -shift : shift);
        }
    }
}
