using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace LevelGeneration {
    [Flags]
    public enum GroundFlags : byte {
        None = 0,
        Water = 1,
        Shore = 2,
        Track = 4,
        Street = 8,
        Reserved = 16,
        Building = 32
    }

    // Карта города клетками по два метра: что занято, к какому кварталу относится
    public class CityGround {
        public const int CellSize = 2;
        public readonly int Width, Height;

        private readonly GroundFlags[] _flags;
        private readonly BlockKind[] _blocks;
        private readonly short[] _regions;

        public CityGround(RectInt area) {
            Width = area.width / CellSize;
            Height = area.height / CellSize;
            _flags = new GroundFlags[Width * Height];
            _blocks = new BlockKind[Width * Height];
            _regions = new short[Width * Height];
        }

        public bool Contains(Vector2 point) => point.x >= 0 && point.y >= 0 && point.x < Width * CellSize && point.y < Height * CellSize;
        public GroundFlags GetFlags(Vector2 point) => Contains(point) ? _flags[GetIndex(point)] : GroundFlags.Reserved;
        public BlockKind GetBlock(Vector2 point) => Contains(point) ? _blocks[GetIndex(point)] : BlockKind.Field;
        public int GetRegion(Vector2 point) => Contains(point) ? _regions[GetIndex(point)] : 0;
        public bool Has(Vector2 point, GroundFlags flags) => (GetFlags(point) & flags) != 0;

        // То же по номеру клетки: когда проверяют весь квартал, пересчёт из метров стоит дороже самой проверки
        public bool HasCell(int x, int y, GroundFlags flags) => ((x >= 0 && y >= 0 && x < Width && y < Height ? _flags[y * Width + x] : GroundFlags.Reserved) & flags) != 0;

        public int GetIndex(Vector2 point) => (int)point.y / CellSize * Width + (int)point.x / CellSize;

        public void DrawLine(List<Vector2> points, float width, GroundFlags flag) {
            for (int i = 1; i < points.Count; i++) {
                DrawSegment(points[i - 1], points[i], width / 2f, flag);
            }
        }

        private void DrawSegment(Vector2 from, Vector2 to, float radius, GroundFlags flag) {
            Vector2 along = to - from;
            float length = Mathf.Max(along.sqrMagnitude, 0.01f);
            int left = Mathf.Max(0, (int)(Mathf.Min(from.x, to.x) - radius) / CellSize), right = Mathf.Min(Width - 1, (int)(Mathf.Max(from.x, to.x) + radius) / CellSize);
            int bottom = Mathf.Max(0, (int)(Mathf.Min(from.y, to.y) - radius) / CellSize), top = Mathf.Min(Height - 1, (int)(Mathf.Max(from.y, to.y) + radius) / CellSize);
            for (int y = bottom; y <= top; y++) {
                for (int x = left; x <= right; x++) {
                    Vector2 center = new((x + 0.5f) * CellSize, (y + 0.5f) * CellSize);
                    float part = Mathf.Clamp01(Vector2.Dot(center - from, along) / length);
                    if ((from + along * part - center).sqrMagnitude <= radius * radius) {
                        _flags[y * Width + x] |= flag;
                    }
                }
            }
        }

        public void DrawPolygon(List<Vector2> points, GroundFlags flag) {
            (Vector2 min, Vector2 max) = CityCurve.GetBounds(points);
            ForEachCell(min.x, min.y, max.x, max.y, (index, center) => {
                if (CityCurve.IsInside(points, center)) {
                    _flags[index] |= flag;
                }
            });
        }

        public void DrawRect(RectInt area, GroundFlags flag, BlockKind? block = null) {
            ForEachCell(area.xMin, area.yMin, area.xMax - 1, area.yMax - 1, (index, _) => {
                _flags[index] |= flag;
                if (block.HasValue) {
                    _blocks[index] = block.Value;
                }
            });
        }

        public bool IsFree(RectInt area, GroundFlags blockers, int region = 0) {
            if (area.xMin < 0 || area.yMin < 0 || area.xMax >= Width * CellSize || area.yMax >= Height * CellSize) {
                return false;
            }

            for (int y = area.yMin / CellSize; y <= (area.yMax - 1) / CellSize; y++) {
                for (int x = area.xMin / CellSize; x <= (area.xMax - 1) / CellSize; x++) {
                    int index = y * Width + x;
                    if ((_flags[index] & blockers) != 0 || region > 0 && _regions[index] != region) {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool IsFreeLine(Vector2 from, Vector2 to, GroundFlags blockers) {
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) / CellSize);
            for (int i = 0; i <= steps; i++) {
                if (Has(Vector2.Lerp(from, to, i / (float)Mathf.Max(1, steps)), blockers)) {
                    return false;
                }
            }

            return true;
        }

        // Ни воды, ни путей, а из отведённых участков только школы, детские сады и супермаркеты
        public bool IsBuildable(RectInt area) {
            for (int y = area.yMin; y < area.yMax; y += CellSize) {
                for (int x = area.xMin; x < area.xMax; x += CellSize) {
                    Vector2 point = new(x, y);
                    if (Has(point, GroundFlags.Water | GroundFlags.Track) || Has(point, GroundFlags.Reserved) && GetBlock(point) is not (BlockKind.School or BlockKind.Kindergarten or BlockKind.Supermarket)) {
                        return false;
                    }
                }
            }

            return true;
        }

        // Куски суши между водой, путями и большими улицами
        public List<CityRegion> FindRegions(GroundFlags borders, Func<Vector2, bool> isInTown) {
            const int minCells = 2500;
            Array.Clear(_regions, 0, _regions.Length);
            List<CityRegion> regions = new();
            bool[] isOpen = new bool[_flags.Length];
            Parallel.For(0, Height, y => {
                for (int x = 0, i = y * Width; x < Width; x++, i++) {
                    isOpen[i] = (_flags[i] & borders) == 0 && isInTown(new Vector2((x + 0.5f) * CellSize, (y + 0.5f) * CellSize));
                }
            });

            Stack<int> stack = new();
            List<int> cells = new();
            for (int start = 0; start < _flags.Length; start++) {
                if (!isOpen[start]) {
                    continue;
                }

                cells.Clear();
                stack.Push(start);
                isOpen[start] = false;
                while (stack.Count > 0) {
                    int cell = stack.Pop();
                    cells.Add(cell);
                    int x = cell % Width;
                    TryPush(x > 0, cell - 1);
                    TryPush(x < Width - 1, cell + 1);
                    TryPush(cell >= Width, cell - Width);
                    TryPush(cell < _flags.Length - Width, cell + Width);
                }

                if (cells.Count < minCells) {
                    continue;
                }

                CityRegion region = new() { Id = regions.Count + 1, Hectares = cells.Count * CellSize * CellSize / 10000f, Min = GetCenter(cells[0]), Max = GetCenter(cells[0]) };
                foreach (int cell in cells) {
                    Vector2 center = GetCenter(cell);
                    _regions[cell] = (short)region.Id;
                    region.Center += center / cells.Count;
                    region.Min = Vector2.Min(region.Min, center);
                    region.Max = Vector2.Max(region.Max, center);
                }

                regions.Add(region);
            }

            return regions;

            void TryPush(bool isValid, int cell) {
                if (isValid && isOpen[cell]) {
                    isOpen[cell] = false;
                    stack.Push(cell);
                }
            }
        }

        // До чего можно доехать по улицам от этой точки
        public CityReach FindReach(Vector2 from) {
            CityReach reach = new(this);
            Stack<int> stack = new();
            stack.Push(GetIndex(from));
            while (stack.Count > 0) {
                int cell = stack.Pop();
                int x = cell % Width;
                Visit(x > 0 ? cell - 1 : cell);
                Visit(x < Width - 1 ? cell + 1 : cell);
                Visit(cell >= Width ? cell - Width : cell);
                Visit(cell < _flags.Length - Width ? cell + Width : cell);
            }

            return reach;

            void Visit(int next) {
                if ((_flags[next] & GroundFlags.Street) == 0) {
                    reach.Regions.Add(_regions[next]);
                } else if (reach.TryAdd(next)) {
                    stack.Push(next);
                }
            }
        }

        public void SetBlock(CityRegion region, BlockKind block) {
            region.Block = block;
            ForEachCell(region.Min.x, region.Min.y, region.Max.x, region.Max.y, (index, _) => {
                if (_regions[index] == region.Id && (_flags[index] & GroundFlags.Reserved) == 0) {
                    _blocks[index] = block;
                }
            });
        }

        public void Clear(GroundFlags flag) {
            for (int i = 0; i < _flags.Length; i++) {
                _flags[i] &= ~flag;
            }
        }

        public void Draw(BlockField land, BlockKind block, GroundFlags flag) {
            RectInt area = land.Bounds;
            ForEachCell(area.xMin, area.yMin, area.xMax, area.yMax, (index, center) => {
                if (land.Has((int)center.x, (int)center.y)) {
                    _flags[index] |= flag;
                    _blocks[index] = block;
                }
            });
        }

        private Vector2 GetCenter(int index) => new((index % Width + 0.5f) * CellSize, (index / Width + 0.5f) * CellSize);

        private void ForEachCell(float xMin, float yMin, float xMax, float yMax, Action<int, Vector2> action) {
            int left = Mathf.Max(0, (int)xMin / CellSize), right = Mathf.Min(Width - 1, (int)xMax / CellSize);
            int bottom = Mathf.Max(0, (int)yMin / CellSize), top = Mathf.Min(Height - 1, (int)yMax / CellSize);
            for (int y = bottom; y <= top; y++) {
                for (int x = left; x <= right; x++) {
                    int index = y * Width + x;
                    action(index, GetCenter(index));
                }
            }
        }
    }

    public class CityReach {
        public readonly HashSet<int> Regions = new();
        private readonly bool[] _cells;
        private readonly CityGround _ground;

        public CityReach(CityGround ground) {
            _ground = ground;
            _cells = new bool[ground.Width * ground.Height];
        }

        public bool Contains(Vector2 point) => _ground.Contains(point) && _cells[_ground.GetIndex(point)];

        public bool TryAdd(int cell) {
            if (_cells[cell]) {
                return false;
            }

            _cells[cell] = true;
            return true;
        }
    }

    public class CityRegion {
        public int Id;
        public float Hectares;
        public Vector2 Center, Min, Max;
        public BlockKind Block;
    }
}
