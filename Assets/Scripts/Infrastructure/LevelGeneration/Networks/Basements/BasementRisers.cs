using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Стояк дома иногда выходит в подвал прямо над дверью, и отвод уходит от зрителя: виден только фланец над пустым местом.
    // В комнату он выходит рядом, а от старого места к новому идёт в перекрытии. Меняются сами трубы: рисунок и линза берут одно и то же
    public class BasementRisers {
        private const float InSlab = 0.25f, Near = 0.02f;

        // От середины стояка до стены: фланец и просвет
        private const float ToWall = 15f / 32f;

        // Между трубами
        private const float Gap = 2f / 32f;

        // На столько стояк отходит от трубы вбок
        private static readonly float[] Steps = { 0.875f, 1.125f, 1.375f, 1.625f, 1.875f, 2.125f, 2.375f };

        private readonly HousePlan _basement;
        private readonly HashSet<Vector2Int> _walls;

        public static void LeaveDoors(HousePlan basement) {
            BasementRisers risers = new(basement);
            foreach (BasementPipe pipe in basement.Pipes.Where(p => !p.IsBuried && p.Kind == NetworkKind.Sewer).ToList()) {
                risers.Leave(pipe);
            }
        }

        private BasementRisers(HousePlan basement) {
            _basement = basement;
            _walls = basement.Walls.Concat(basement.Passages.Where(p => p.IsInHorizontalWall).SelectMany(p => p.Area.GetCells())).ToHashSet();
        }

        private void Leave(BasementPipe pipe) {
            if (pipe.Start != PipeEnd.Ceiling || pipe.Way.Length < 3 || pipe.Way[0].x != pipe.Way[1].x || pipe.Way[0].y != pipe.Way[1].y) {
                return;
            }

            Vector3 top = pipe.Way[0], low = pipe.Way[1], next = pipe.Way[2];
            if (low.x != next.x || next.y <= low.y || !_basement.Passages.Any(p => p.IsInHorizontalWall && p.Area.Contains(GetCell(low)))) {
                return;
            }

            // Ближе колено закрыла бы сама стена с дверью
            const float wallTop = BasementNetworksPlanner.Ceiling + 0.5f, elbow = 0.4f;
            Vector3 turn = new(low.x, Mathf.Max(GetCell(low).y + 1, Mathf.Ceil(GetCell(low).y + wallTop + elbow - low.z)), low.z);
            if (next.y <= turn.y) {
                return;
            }

            // На убранном куске держится чужой отвод
            if (_basement.Pipes.Any(p => p != pipe && !p.IsBuried && p.Kind == pipe.Kind && (IsOn(p.Way[0], top, low, turn) || IsOn(p.Way[^1], top, low, turn)))) {
                return;
            }

            foreach (float shift in Steps.SelectMany(s => new[] { s, -s })) {
                Vector3 place = turn + Vector3.right * shift, drop = new(place.x, place.y, top.z);
                if (IsFree(pipe, drop, place, turn)) {
                    pipe.Way = BasementRouter.Clean(new[] { drop, place, turn }.Concat(pipe.Way.Skip(2)));
                    Link(_basement, pipe, top, drop);
                    return;
                }
            }
        }

        // Стояк уже мог сдвинуться при прокладке: тогда дальше тянется тот же кусок
        public static void Link(HousePlan basement, BasementPipe pipe, Vector3 top, Vector3 drop) {
            BasementPipe hidden = basement.Pipes.Find(p => p.IsBuried && p.Kind == pipe.Kind && p.End == PipeEnd.Ceiling && (p.Way[^1] - top).magnitude < Near);
            if (hidden == null) {
                basement.Pipes.Add(hidden = new BasementPipe { Kind = pipe.Kind, IsReturn = pipe.IsReturn, Thickness = pipe.Thickness, Start = PipeEnd.Ceiling, End = PipeEnd.Ceiling, IsBuried = true });
            }

            Vector3 up = Vector3.forward * InSlab, from = hidden.Way?[0] ?? top;
            hidden.Way = BasementRouter.Clean(new[] { from, from + up, new Vector3(drop.x, from.y, from.z) + up, drop + up, drop });
        }

        private bool IsFree(BasementPipe pipe, Vector3 drop, Vector3 place, Vector3 turn) {
            Vector2Int cell = GetCell(place);
            if (_basement.GetRoom(cell) is not { } room || room.Type == RoomType.LiftShaft || _basement.Stairs.Any(s => s.Area.Contains(cell)) || new[] { ToWall, -ToWall }.Any(s => IsSideWall(GetCell(place + Vector3.right * s)) || IsOverSideWall(drop + Vector3.right * s))) {
                return false;
            }

            float radius = BasementSpace.GetRadius(pipe.Kind, pipe.Thickness);
            Rect riser = GetScreen(drop, place, radius + Gap);
            const float doorHeight = 4f;
            // Дверь и лампа позади стояка
            if (_basement.Passages.Any(p => p.HasDoor && p.IsInHorizontalWall && p.Area.yMin > place.y && riser.Overlaps(new Rect(p.Area.xMin - 0.5f, p.Area.yMin - 0.5f, p.Area.width, doorHeight)))) {
                return false;
            }

            if (_basement.WallItems.Any(i => i.Position.y > place.y && WallItemShapes.Get(i.Type) is var shape && riser.Overlaps(new Rect(i.Position.x - 0.5f, i.Position.y - 0.5f + shape.Bottom, shape.Width, shape.Height)))) {
                return false;
            }

            foreach (BasementPipe other in _basement.Pipes.Where(p => p != pipe && !p.IsBuried)) {
                float gap = radius + BasementSpace.GetRadius(other.Kind, other.Thickness) + Gap;
                for (int i = 1; i < other.Way.Length; i++) {
                    Vector3 from = other.Way[i - 1], to = other.Way[i];
                    // Сам стояк не сливается на экране ни с чем в своём столбце, а отвод только не задевает чужие трубы
                    bool isColumn = from.x == to.x && Mathf.Abs(from.x - place.x) < gap && riser.Overlaps(GetScreen(from, to, 0.1f));
                    if (isColumn || IsNear(drop, place, from, to, gap) || other.Kind != pipe.Kind && IsNear(place, turn, from, to, gap)) {
                        return false;
                    }
                }
            }

            return true;
        }

        public static Rect GetScreen(Vector3 from, Vector3 to, float radius) {
            Vector2 a = new(from.x, from.y + from.z), b = new(to.x, to.y + to.z), low = Vector2.Min(a, b) - Vector2.one * radius, high = Vector2.Max(a, b) + Vector2.one * radius;
            return new Rect(low, high - low);
        }

        public static bool IsNear(Vector3 from, Vector3 to, Vector3 otherFrom, Vector3 otherTo, float gap) {
            Vector3 low = Vector3.Min(from, to) - Vector3.one * gap, high = Vector3.Max(from, to) + Vector3.one * gap, otherLow = Vector3.Min(otherFrom, otherTo), otherHigh = Vector3.Max(otherFrom, otherTo);
            return low.x < otherHigh.x && high.x > otherLow.x && low.y < otherHigh.y && high.y > otherLow.y && low.z < otherHigh.z && high.z > otherLow.z;
        }

        // На убранном куске: он весь в одном столбце, от потолка до поворота
        private static bool IsOn(Vector3 point, Vector3 top, Vector3 low, Vector3 turn) => (point - turn).magnitude > Near && (IsNear(point, point, top, low, Near) || IsNear(point, point, low, turn, Near));

        private bool IsSideWall(Vector2Int cell) => _walls.Contains(cell) && !_walls.Contains(cell + Vector2Int.left) && !_walls.Contains(cell + Vector2Int.right);

        // Фланец под потолком лёг бы на срез боковой стены дальше от зрителя
        private bool IsOverSideWall(Vector3 top) => IsSideWall(GetCell(new Vector3(top.x, top.y + top.z, 0f)));

        private static Vector2Int GetCell(Vector3 point) => new(Mathf.FloorToInt(point.x + 0.5f), Mathf.FloorToInt(point.y + 0.5f));
    }
}
