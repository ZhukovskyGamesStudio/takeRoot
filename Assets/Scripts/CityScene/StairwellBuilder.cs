using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace LevelGeneration {
    // Ставит лестницы в два марша: ступени на нижнем этаже и проём на верхнем. Краска одна на весь подъезд и зависит от его места
    public class StairwellBuilder {
        private const int PixelsPerCell = 32;
        private const int ShadeOrder = -1, SideLayer = 1, TurnLayer = 3;

        // Перила на площадке ближе к нам, чем тот, кто по ней идёт
        private const int TurnOrder = StairsClimber.OrderOnStairs + 1;

        // Проём лежит под ступенями, которые начинаются на том же месте
        private const float DownShift = 0.01f;

        private readonly LevelGenerationConfig _config;
        private readonly Transform _root;

        public StairwellBuilder(LevelGenerationConfig config, Transform root) {
            _config = config;
            _root = root;
        }

        public static StairwellKind GetKind(HousePlan house, HouseAge age) => house.IsPublic ? StairwellKind.School : age switch {
            HouseAge.Old => StairwellKind.Stalin,
            HouseAge.New => StairwellKind.Modern,
            _ => StairwellKind.Panel
        };

        // Под закрытыми крышами перил не видно: lowerRoof и upperRoof — крыши над этими этажами, у подвала её нет
        // house — место дома на земле, position — место нижнего этажа на карте. lower и upper — этажи, которые лестница соединяет
        public void Add(StairsPlan plan, Vector2Int house, Vector2Int position, HousePlan lower, HousePlan upper, StairwellKind kind, StairwellKind paintKind, Roof lowerRoof, Roof upperRoof) {
            Vector2Int up = Vector2Int.up * Storeys.MapOffset;
            StairwellPaint paint = PickPaint(paintKind, plan.Area.position + house);
            StairwellView view = Find(kind, plan, lower);
            GridObject flight = Spawn("Stairs", IsPastWall(lower, plan) && view.UpCorner[0] != null ? view.UpCorner : view.Up, plan, position, paint, 0f, lowerRoof);
            if (!HasFlight(lower.StairsBelow, plan)) {
                AddLayer(flight.transform.Find("View"), view.Shade, ShadeOrder, Color.white, plan);
            }

            RectInt behind = new(plan.Area.xMin + position.x, plan.Area.yMax + position.y, plan.Area.width, plan.RowsBehind);
            flight.gameObject.AddComponent<Stairs>().Init(plan.Foot + position, plan.Top + position + up, behind);
            WallDecor decor = flight.gameObject.AddComponent<WallDecor>();
            decor.Init(plan.Area.width, null);
            // Просвечивает, только пока за площадкой кто-то есть
            decor.CellsBehind = behind;

            StairwellView below = Find(kind, plan, upper);
            Spawn("StairsOpening", HasFlight(upper.Stairs, plan) ? below.Down : IsFree(upper, plan) && below.DownFree[0] != null ? below.DownFree : below.DownLast, plan, position + up, paint, DownShift, upperRoof);
        }

        private static bool HasFlight(List<StairsPlan> flights, StairsPlan plan) => flights.Any(f => f.Area.Equals(plan.Area));

        // Стена у первого марша кончается раньше площадки, поднятой на пол-этажа
        private static bool IsPastWall(HousePlan storey, StairsPlan plan) => !storey.Walls.Contains(new Vector2Int(GetOuterSide(plan), plan.Area.yMax + 1));

        private static int GetOuterSide(StairsPlan plan) => plan.IsRisingRight ? plan.Area.xMin - 1 : plan.Area.xMax;

        // За проёмом верхнего этажа проход, а не стена: с той стороны тоже нужно ограждение
        private static bool IsFree(HousePlan storey, StairsPlan plan) => !storey.Walls.Contains(new Vector2Int(plan.Area.xMin + plan.Area.width / 2, plan.Area.yMax));

        private StairwellView Find(StairwellKind kind, StairsPlan plan, HousePlan storey) {
            int width = plan.Area.width * PixelsPerCell;
            bool isOpen = !storey.Walls.Contains(new Vector2Int(GetOuterSide(plan), plan.Area.yMin + 1));
            List<StairwellView> views = _config.Stairwells.Where(v => v.Kind == kind && Mathf.RoundToInt(v.Up[0].rect.width) == width).ToList();
            return views.Find(v => v.IsOpen == isOpen) ?? views[0];
        }

        private StairwellPaint PickPaint(StairwellKind kind, Vector2Int place) {
            List<StairwellPaint> paints = _config.StairwellPaints.Where(p => p.Kind == kind).ToList();
            return paints[new System.Random(place.x * 397 ^ place.y).Next(paints.Count)];
        }

        private GridObject Spawn(string name, List<Sprite> layers, StairsPlan plan, Vector2Int offset, StairwellPaint paint, float shift, Roof roof) {
            GameObject spawned = new(name);
            // Клетки занимаются при включении, когда место уже известно
            spawned.SetActive(false);
            Vector2Int position = plan.Area.position + offset;
            spawned.transform.SetParent(_root, false);
            spawned.transform.position = new Vector3(position.x, position.y);
            Transform group = AddGroup(spawned.transform, "View", new Vector3((plan.Area.width - 1) / 2f, shift - 0.5f), 0);
            for (int i = 0; i < layers.Count; i++) {
                if (layers[i] == null) {
                    continue;
                }

                Transform parent = i == TurnLayer ? AddGroup(spawned.transform, "Turn", group.localPosition, TurnOrder) : group;
                Color color = i == 0 ? Color.white : i == SideLayer ? paint.Side : paint.Rail;
                AddLayer(parent, layers[i], i, color, plan).localPosition = Vector3.down * shift;
                if (i == TurnLayer && roof != null) {
                    roof.AddInside(parent.gameObject);
                }
            }

            GridObject grid = spawned.AddComponent<GridObject>();
            grid.Obstacle = true;
            grid.SetFootprint(new RectInt(Vector2Int.zero, plan.Area.size));
            spawned.SetActive(true);
            return grid;
        }

        private Transform AddLayer(Transform parent, Sprite sprite, int order, Color color, StairsPlan plan) {
            SpriteRenderer renderer = new GameObject("Layer").AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.sprite = sprite;
            renderer.sharedMaterial = _config.TileMaterial;
            renderer.sortingOrder = order;
            renderer.flipX = !plan.IsRisingRight;
            renderer.color = color;
            return renderer.transform;
        }

        private static Transform AddGroup(Transform parent, string name, Vector3 place, int order) {
            SortingGroup group = new GameObject(name).AddComponent<SortingGroup>();
            group.transform.SetParent(parent, false);
            group.transform.localPosition = place;
            group.sortingOrder = order;
            return group.transform;
        }
    }
}
