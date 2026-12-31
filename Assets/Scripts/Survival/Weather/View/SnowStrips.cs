using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Rendering;

namespace Survival {
    // По снегу видно, где дорога, где площадка и где стена: колеи, бортики, края и намёты
    public class SnowStrips {
        // Виды лент, те же числа в шейдере
        private const float Road = 0f, Edge = 1f, Drift = 2f, Side = 3f;

        // Ниже этого стена дома, выше неё намёт не поднимается
        private const float DriftHeight = 10f / 32f;

        // Сколько снега у боковой стены видно снаружи и на её срезе
        private const float SideWidth = 10f / 32f;

        // Половина ширины полосы, на которой виден край площадки
        private const float EdgeWidth = 0.125f;

        // Дальше края дороги без тротуара бортика нет
        private const float NoKerb = 1f;
        private const int AboveSnow = 3100;

        // Поверх среза стен, а они в нулевом слое вместе с мебелью
        private const int OnWalls = 1;

        private readonly Material _material;
        private readonly Transform _root;
        private readonly int _groundOrder;
        private readonly List<Vector3> _vertices = new();
        private readonly List<Vector4> _strips = new();
        private readonly List<Vector4> _outwards = new();
        private readonly List<Vector2> _uvs = new();
        private float _start, _end;
        private readonly List<int> _triangles = new();

        public SnowStrips(Material material, Transform root, int groundOrder) {
            _material = new Material(material) { renderQueue = AboveSnow };
            _root = root;
            _groundOrder = groundOrder;
        }

        public void Create(DistrictPlan plan) {
            foreach (RoadLine road in plan.Roads.Where(r => !r.IsTrack && !r.IsPocket)) {
                float along = 0f, half = road.Width / 2f;
                _start = 0f;
                _end = Enumerable.Range(1, road.Points.Count - 1).Sum(i => Vector2.Distance(road.Points[i - 1], road.Points[i]));
                for (int i = 1; i < road.Points.Count; i++) {
                    AddLine(road.Points[i - 1], road.Points[i], along, half, half + (road.HasSidewalks ? 0f : NoKerb), Road);
                    along += Vector2.Distance(road.Points[i - 1], road.Points[i]);
                }
            }

            foreach (RectInt ground in plan.Surfaces.Concat(plan.Playgrounds.Where(p => !plan.Surfaces.Any(s => s.Overlaps(p))))) {
                Vector2 min = ground.min - Vector2.one / 2f, max = ground.max - Vector2.one / 2f;
                AddLine(min, new Vector2(max.x, min.y), 0f, EdgeWidth, EdgeWidth, Edge);
                AddLine(new Vector2(min.x, max.y), max, 0f, EdgeWidth, EdgeWidth, Edge);
                AddLine(min, new Vector2(min.x, max.y), 0f, EdgeWidth, EdgeWidth, Edge);
                AddLine(new Vector2(max.x, min.y), max, 0f, EdgeWidth, EdgeWidth, Edge);
            }

            foreach (PlacedHouse house in plan.Houses) {
                AddSides(house, 1f);
            }

            Flush("SnowTracks", Vector3.zero, _groundOrder);
            foreach (PlacedHouse house in plan.Houses) {
                AddDrifts(house);
                AddSides(house, -1f);
                Flush("SnowSides", Vector3.zero, OnWalls);
            }
        }

        // Вдоль боковых стен край снега неровный. way — снаружи стены или на ней
        private void AddSides(PlacedHouse house, float way) {
            List<RectInt> blocks = house.Plan.GetBlocks().Select(b => new RectInt(b.position + house.Position, b.size)).ToList();
            foreach (RectInt block in blocks) {
                foreach (int side in new[] { -1, 1 }) {
                    int beside = side < 0 ? block.xMin - 1 : block.xMax;
                    float x = side < 0 ? block.xMin - 0.5f : block.xMax - 0.5f;
                    int from = block.yMin;
                    for (int y = block.yMin; y <= block.yMax; y++) {
                        if (y < block.yMax && !blocks.Any(b => b.Contains(new Vector2Int(beside, y)))) {
                            continue;
                        }

                        if (y > from) {
                            AddSide(new Vector2(x, from - 0.5f), y - from, side, way);
                        }

                        from = y + 1;
                    }
                }
            }
        }

        private void AddSide(Vector2 start, float length, int side, float way) {
            Vector2 outward = Vector2.right * side, end = start + Vector2.up * length;
            float near = way > 0f ? 0f : -SideWidth, far = way > 0f ? SideWidth : 0f;
            AddQuad(start + outward * near, end + outward * near, outward * SideWidth, new Vector4(start.y, near, side, Side), new Vector4(end.y, far, side, Side));
        }

        // У входа расчищено
        private void AddDrifts(PlacedHouse house) {
            foreach (RectInt block in house.Plan.GetBlocks()) {
                Vector2Int start = block.position + house.Position;
                Vector3 origin = new(start.x, start.y - 0.5f);
                int from = 0;
                for (int x = 0; x <= block.width; x++) {
                    if (x < block.width && !IsClear(house, block.position + new Vector2Int(x, 0))) {
                        continue;
                    }

                    if (x > from) {
                        AddQuad(new Vector2(from - 0.5f, 0f), new Vector2(x - 0.5f, 0f), Vector2.up * DriftHeight, new Vector4(start.x + from, 0f, 0f, Drift), new Vector4(start.x + x, DriftHeight, 0f, Drift));
                    }

                    from = x + 1;
                }

                Flush("SnowDrift", origin, 0);
            }
        }

        private static bool IsClear(PlacedHouse house, Vector2Int cell) {
            bool isDoor = house.Plan.Passages.Any(p => p.IsEntrance && p.Area.yMin <= cell.y && cell.y < p.Area.yMax && cell.x >= p.Area.xMin - 1 && cell.x <= p.Area.xMax);
            return isDoor || house.Plan.GetBlocks().Any(b => b.Contains(cell + Vector2Int.down));
        }

        private void AddLine(Vector2 from, Vector2 to, float along, float half, float edge, float kind) {
            Vector2 direction = (to - from).normalized, outward = new(-direction.y, direction.x);
            if (direction == Vector2.zero) {
                return;
            }

            AddQuad(from - outward * half, to - outward * half, outward * (2f * half), new Vector4(along, -half, edge, kind), new Vector4(along + Vector2.Distance(from, to), half, edge, kind));
        }

        private void AddQuad(Vector2 from, Vector2 to, Vector2 across, Vector4 stripFrom, Vector4 stripTo) {
            int start = _vertices.Count;
            Vector2 outward = across.normalized;
            _vertices.AddRange(new Vector3[] { from, from + across, to + across, to });
            _strips.AddRange(new[] { stripFrom, new Vector4(stripFrom.x, stripTo.y, stripFrom.z, stripFrom.w), stripTo, new Vector4(stripTo.x, stripFrom.y, stripFrom.z, stripFrom.w) });
            _outwards.AddRange(Enumerable.Repeat(new Vector4(outward.x, outward.y, _start, _end), 4));
            _uvs.AddRange(new Vector2[4]);
            _triangles.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }

        private void Flush(string name, Vector3 position, int order) {
            if (_vertices.Count == 0) {
                return;
            }

            Mesh mesh = new() { name = name, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(_vertices);
            mesh.SetUVs(0, _uvs);
            mesh.SetUVs(1, _strips);
            mesh.SetUVs(2, _outwards);
            mesh.SetTriangles(_triangles, 0);
            GameObject view = new(name);
            view.transform.SetParent(_root, false);
            view.transform.position = position;
            view.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.sortingOrder = order;
            _vertices.Clear();
            _strips.Clear();
            _outwards.Clear();
            _uvs.Clear();
            _triangles.Clear();
        }
    }
}
