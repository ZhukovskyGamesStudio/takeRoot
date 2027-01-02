using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Какому кварталу принадлежит каждое место города. Клетки те же, что у CityGround; на улицах ноль
    public class CityBlockMap {
        private const int Size = CityGround.CellSize, Edge = 4;

        private readonly CityPlan _plan;
        public int Width => _plan.Ground.Width;
        public int Height => _plan.Ground.Height;
        public readonly short[] Ids;

        public CityBlockMap(CityPlan plan) {
            _plan = plan;
            Ids = new short[Width * Height];
        }

        public static Vector2 GetCenter(int cell, int width) => new((cell % width + 0.5f) * Size, (cell / width + 0.5f) * Size);

        public int Get(Vector2 point) => _plan.Ground.Contains(point) ? Ids[_plan.Ground.GetIndex(point)] : 0;

        public CityBlock Add(BlockField land, BlockKind kind) {
            CityBlock block = new() { Id = _plan.Blocks.Count + 1, Kind = kind, Center = land.GetCenter(), Hectares = land.Count() / 10000f, Outline = land.Trace(2.2f) };
            for (int y = Size / 2; y < land.Height; y += Size) {
                for (int x = Size / 2; x < land.Width; x += Size) {
                    if (land.Cells[y * land.Width + x]) {
                        Ids[_plan.Ground.GetIndex(land.Min + new Vector2(x, y))] = (short)block.Id;
                    }
                }
            }

            _plan.Blocks.Add(block);
            return block;
        }

        // Какие улицы идут по краю квартала
        public void FindStreets(CityBlock block, BlockField land) {
            const int reach = 18, atLeast = 3;
            const float step = 6f;
            BlockField near = land.Dilate(reach);
            foreach (CityStreet street in _plan.Streets.Where(s => s.Points.Count > 1)) {
                CityWalk walk = new(street.Points);
                int count = 0;
                for (float along = 0f; along < walk.Length && count < atLeast; along += step) {
                    Vector2Int point = Vector2Int.FloorToInt(walk.GetPoint(along).point);
                    count += near.Has(point.x, point.y) ? 1 : 0;
                }

                if (count >= atLeast) {
                    block.Streets.Add(street);
                }
            }
        }

        // Остальная освоенная земля: частный сектор, заводы, парк, гаражи. Граница идёт и там, где меняется назначение
        public void AddOthers() {
            const int minCells = 600;
            bool[] isSeen = new bool[Ids.Length];
            Stack<int> stack = new();
            List<int> cells = new();
            for (int start = 0; start < Ids.Length; start++) {
                BlockKind kind = _plan.Ground.GetBlock(GetCenter(start, Width));
                if (!IsOpen(start, kind)) {
                    continue;
                }

                cells.Clear();
                stack.Push(start);
                isSeen[start] = true;
                while (stack.Count > 0) {
                    int cell = stack.Pop();
                    cells.Add(cell);
                    foreach (int next in new[] { cell - 1, cell + 1, cell - Width, cell + Width }) {
                        if (next >= 0 && next < Ids.Length && IsOpen(next, kind)) {
                            isSeen[next] = true;
                            stack.Push(next);
                        }
                    }
                }

                if (cells.Count < minCells) {
                    continue;
                }

                BlockField land = CreateField(cells);
                CityBlock block = Add(land, kind);
                FindStreets(block, land);
            }

            bool IsOpen(int cell, BlockKind kind) {
                if (isSeen[cell] || Ids[cell] != 0 || kind == BlockKind.Field) {
                    return false;
                }

                Vector2 center = GetCenter(cell, Width);
                return _plan.Ground.GetBlock(center) == kind && !_plan.Ground.Has(center, GroundFlags.Street | GroundFlags.Water | GroundFlags.Track);
            }
        }

        public void AddBuildings() {
            foreach (CityBuilding building in _plan.Buildings) {
                int id = Get(building.Area.center);
                if (id > 0 && !_plan.Blocks[id - 1].Buildings.Contains(building)) {
                    _plan.Blocks[id - 1].Buildings.Add(building);
                }
            }
        }

        private BlockField CreateField(List<int> cells) {
            int left = cells.Min(c => c % Width), right = cells.Max(c => c % Width), bottom = cells.Min(c => c / Width), top = cells.Max(c => c / Width);
            BlockField land = new(new Vector2Int(left * Size - Edge, bottom * Size - Edge), (right - left + 1) * Size + 2 * Edge, (top - bottom + 1) * Size + 2 * Edge);
            cells.ForEach(c => land.Fill(new RectInt(c % Width * Size, c / Width * Size, Size, Size)));
            return land;
        }
    }
}
