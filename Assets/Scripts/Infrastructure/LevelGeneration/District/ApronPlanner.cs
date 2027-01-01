using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Кому какая отмостка. Всё зависит от места дома, общую случайность района не сдвигает
    public class ApronPlanner {
        private const float Meter = CityCells.TilesPerMeter;

        // Соседние дома дальше этого можно мостить одинаково
        private const int Near = 70;

        // Чем чаще вид в списке, тем чаще он у таких домов
        private static readonly SurfaceKind[] Tall = { SurfaceKind.ApronConcrete, SurfaceKind.ApronTiles, SurfaceKind.ApronAsphalt, SurfaceKind.ApronConcrete, SurfaceKind.ApronOldConcrete };
        private static readonly SurfaceKind[] Old = { SurfaceKind.ApronOldConcrete, SurfaceKind.ApronAsphalt, SurfaceKind.ApronOldConcrete, SurfaceKind.ApronAsphalt, SurfaceKind.ApronConcrete, SurfaceKind.ApronTiles };
        private static readonly SurfaceKind[] Public = { SurfaceKind.ApronAsphalt, SurfaceKind.ApronConcrete, SurfaceKind.ApronOldConcrete };
        private static readonly SurfaceKind[] Shops = { SurfaceKind.ApronTiles, SurfaceKind.ApronConcrete };
        private static readonly SurfaceKind[] Utility = { SurfaceKind.ApronOldConcrete, SurfaceKind.ApronAsphalt };
        private static readonly SurfaceKind[] Private = { SurfaceKind.ApronConcrete, SurfaceKind.ApronOldConcrete, SurfaceKind.ApronTiles };

        private readonly DistrictPlan _plan;

        public ApronPlanner(DistrictPlan plan) => _plan = plan;

        // У сараев во дворе её не заливают
        public void PlanAll() {
            foreach (PlacedHouse house in _plan.Houses.Where(h => !h.Plan.IsPrivate && !h.Plan.IsSheds)) {
                Add(house, GetKinds(house), GetWidth(house), _plan.Area);
            }
        }

        // Участки уже поделены, заборы и изгороди ещё не стоят
        public void PlanPrivate() {
            const float chance = 0.75f;
            foreach (PlacedHouse house in _plan.Houses.Where(h => h.Plan.IsPrivate && GetHash(h, 0) < chance)) {
                float width = Mathf.Lerp(0.6f, 0.8f, GetHash(house, 1)) * Meter;
                Add(house, Private, width, GetYard(house));
            }
        }

        private static SurfaceKind[] GetKinds(PlacedHouse house) {
            HousePlan plan = house.Plan;
            return plan.IsShop || plan.IsSupermarket ? Shops : plan.IsUtility ? Utility : plan.IsPublic ? Public : plan.IsTall ? Tall : Old;
        }

        private static float GetWidth(PlacedHouse house) {
            float metres = house.Plan.IsUtility && !house.Plan.IsSupermarket && !house.Plan.IsShop ? 0.8f : Mathf.Lerp(0.9f, 1f, GetHash(house, 1));
            return metres * Meter;
        }

        // Под изгородь и забор у межи оставлено место. Стоит дом к меже вплотную, изгороди рядом с ним нет, и вдоль стены хватает полуметра
        private static RectInt GetYard(PlacedHouse house) {
            const int hedge = 2, fence = 2;
            RectInt plot = house.Plot, area = house.Area;
            return new RectInt {
                min = new Vector2Int(area.xMin - GetRoom(area.xMin - plot.xMin, hedge, 1), area.yMin - GetRoom(area.yMin - plot.yMin, fence, 0)),
                max = new Vector2Int(area.xMax + GetRoom(plot.xMax - area.xMax, hedge, 1), area.yMax + GetRoom(plot.yMax - area.yMax, fence, 0))
            };

            static int GetRoom(int toPlotEdge, int reserved, int narrow) => toPlotEdge > reserved ? Mathf.Min(toPlotEdge - reserved, ApronPlan.Depth) : Mathf.Clamp(toPlotEdge, 0, narrow);
        }

        private void Add(PlacedHouse house, SurfaceKind[] kinds, float width, RectInt limit) {
            const float shortest = 2f, longest = 3f, brick = 0.25f;
            List<ApronPlan> around = _plan.Aprons.Where(a => Vector2.Distance(a.Blocks[0].center, house.Area.center) < Near).OrderBy(a => (a.Blocks[0].center - house.Area.center).sqrMagnitude).ToList();
            int first = Mathf.FloorToInt(GetHash(house, 2) * kinds.Length);
            SurfaceKind kind = Enumerable.Range(0, kinds.Length).Select(i => kinds[(first + i) % kinds.Length]).OrderBy(k => around.Count > 0 && k == around[0].Kind).First();
            List<RectInt> blocks = house.Plan.GetBlocks().Select(b => new RectInt(b.position + house.Position, b.size)).ToList();
            _plan.AddApron(new ApronPlan {
                Blocks = blocks, Limit = limit, Kind = kind,
                // Плитку кладут целыми рядами
                Width = kind == SurfaceKind.ApronTiles ? Mathf.Round(width / brick) * brick : width,
                Seed = Mathf.FloorToInt(GetHash(house, 3) * 1000f), Slab = Mathf.Lerp(shortest, longest, GetHash(house, 4)) * Meter
            });
        }

        // Когда все дорожки уже проложены
        public void FindJoined() {
            // У частных домов тротуара вдоль стены нет, там только дорожка к крыльцу
            foreach (ApronPlan apron in _plan.Aprons.Where(a => a.Limit.Equals(_plan.Area))) {
                apron.Joined = apron.Blocks.SelectMany(GetJoined).ToArray();
            }
        }

        private bool[][] GetJoined(RectInt block) {
            // Точки у дальнего края третьей клетки от стены. Целая координата — середина клетки
            const float beyond = ApronPlan.Depth + 1.45f;
            return new[] {
                GetWall(block.height, i => new Vector2(block.xMin - beyond, block.yMin + i)), GetWall(block.height, i => new Vector2(block.xMax - 1 + beyond, block.yMin + i)),
                GetWall(block.width, i => new Vector2(block.xMin + i, block.yMin - beyond)), GetWall(block.width, i => new Vector2(block.xMin + i, block.yMax - 1 + beyond))
            };
        }

        // Тротуар идёт вдоль стены. Дорожка поперёк в счёт не идёт, у неё мало клеток подряд
        private bool[] GetWall(int length, System.Func<int, Vector2> getPoint) {
            const int shortest = 6;
            bool[] wall = Enumerable.Range(0, length).Select(i => IsPaved(getPoint(i))).ToArray();
            for (int start = 0, end; start < length; start = end + 1) {
                end = start;
                while (end < length && wall[end]) {
                    end++;
                }

                if (end - start < shortest) {
                    System.Array.Clear(wall, start, end - start);
                }
            }

            return wall.Any(w => w) ? wall : null;
        }

        private bool IsPaved(Vector2 point) => _plan.RoadCells.Contains(Vector2Int.RoundToInt(point)) || _plan.Trails.Any(t => t.IsPaved && CityCurve.GetNearest(t.Points, point).distance < t.HalfWidth);

        private static float GetHash(PlacedHouse house, int salt) => RoadPainter.GetHash(house.Position.x, house.Position.y, 200 + salt);
    }
}
