using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Отопление подвала: от теплового узла к магистралям прохода. Стояки у наружной стены, до которой от прохода далеко,
    // стоят на своей паре труб вдоль неё, остальные подключены к магистралям прямо
    public class BasementHeat {
        private const float FarAway = 13f;
        private const float WidePairShift = 15f / 32f;
        private const int MinInRow = 3, MaxGap = 24;

        // Труба вдоль ряда стояков: на столько точек от стены и на такой высоте. У дома торцом подача и обратка лежат рядом
        private const int ToWall = 22, ToWallAside = 40, FeedHeight = 156, ReturnHeight = 138;

        private readonly BasementAxes _axes;
        private readonly BasementRouter _router;
        private readonly BasementMain[] _mains;
        private readonly HashSet<Vector2Int> _shared;
        private readonly List<Row> _rows = new();
        private readonly List<Vector2Int> _single = new();

        // Куда подключить дальние ряды: трубы от теплового узла и точка на них
        private readonly List<(BasementPipe Pipe, Vector3 Point)> _sources = new();

        private class Row {
            public List<Vector2Int> Risers;

            // Подача и обратка
            public BasementMain[] Mains;
        }

        // shared — в каких клетках рядом стоят и стояки воды
        public BasementHeat(BasementAxes axes, BasementRouter router, BasementMain feed, BasementMain back, List<Vector2Int> risers, IEnumerable<Vector2Int> shared) {
            _axes = axes;
            _router = router;
            _mains = new[] { feed, back };
            _shared = shared.ToHashSet();
            foreach (IGrouping<float, Vector2Int> line in risers.GroupBy(r => _axes.ToAxes(r, 0f).y)) {
                if (Mathf.Abs(line.Key - feed.Across) < FarAway) {
                    _single.AddRange(line);
                    continue;
                }

                foreach (List<Vector2Int> group in Split(line)) {
                    if (group.Count < MinInRow) {
                        _single.AddRange(group);
                    } else {
                        AddRow(group, line.Key);
                    }
                }
            }
        }

        private IEnumerable<List<Vector2Int>> Split(IEnumerable<Vector2Int> line) {
            List<Vector2Int> group = new();
            foreach (Vector2Int riser in line.OrderBy(_axes.GetAlong)) {
                if (group.Count > 0 && _axes.GetAlong(riser) - _axes.GetAlong(group[^1]) > MaxGap) {
                    yield return group;
                    group = new List<Vector2Int>();
                }

                group.Add(riser);
            }

            yield return group;
        }

        private void AddRow(List<Vector2Int> risers, float across) {
            int inward = _axes.GetInward(across);
            Row row = new() { Risers = risers, Mains = new BasementMain[2] };
            for (int i = 0; i < 2; i++) {
                int aside = i == 1 && _axes.IsUpright ? ToWallAside : ToWall, height = i == 1 || _axes.IsUpright ? ReturnHeight : FeedHeight;
                row.Mains[i] = new BasementMain(NetworkKind.Heat, i == 1, PipeThickness.Middle, across + inward * aside / 32f, height / 32f);
                _router.Reserve(row.Mains[i], _axes.GetAlong(risers[0]) - 1f, _axes.GetAlong(risers[^1]) + 1f);
            }

            _rows.Add(row);
        }

        // Город → узел → магистрали
        public void Connect(FurniturePlan substation, PipeStart feed, PipeStart back) {
            for (int i = 0; i < 2; i++) {
                _router.Connect(NetworkKind.Heat, i == 1, PipeThickness.Big, i == 0 ? feed : back, _axes.ToAxes(BasementDevice.GetInput(substation, i)));
            }

            for (int i = 0; i < 2; i++) {
                BasementPipe pipe = _router.AddBranch(_mains[i], new PipeStart(_axes.ToAxes(BasementDevice.GetOutput(substation, i)), PipeEnd.Device), PipeThickness.Big);
                _sources.Add((pipe, pipe.Way[1]));
            }
        }

        public void LayAll() {
            foreach (Row row in _rows) {
                bool isBySource = _sources.Count > 0 && Mathf.Abs(_sources[0].Point.y - row.Mains[0].Across) < FarAway;
                for (int i = 0; i < 2; i++) {
                    if (isBySource) {
                        _router.AddBridge(row.Mains[i], _sources[i].Pipe, _sources[i].Point, PipeThickness.Middle);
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

            _rows.ForEach(r => r.Mains.ToList().ForEach(_router.Finish));
        }

        private void AddRiser(BasementMain main, Vector2Int riser, int index) {
            // Полотенцесушитель стоит на стояке рядом с водой: пара труб отопления по сторонам от пары труб воды
            float shift = _shared.Contains(riser) ? WidePairShift : BasementNetworksPlanner.PairShift;
            Vector3 top = _axes.ToAxes(riser, BasementNetworksPlanner.Ceiling) + Vector3.right * (index == 0 ? -shift : shift);
            _router.AddBranch(main, new PipeStart(top, PipeEnd.Ceiling), PipeThickness.Thin);
        }
    }
}
