using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Survival {
    // Раздаёт тому, что стоит под небом, материал со снегом и осенней листвой. Рисунки остаются прежними
    public class SeasonSprites {
        private static readonly int Cap = Shader.PropertyToID("_Cap"), Flat = Shader.PropertyToID("_Flat"), Leaves = Shader.PropertyToID("_Leaves"), Mottled = Shader.PropertyToID("_Mottled"), OneHue = Shader.PropertyToID("_OneHue"), EdgeSolid = Shader.PropertyToID("_EdgeSolid"), Base = Shader.PropertyToID("_Base"), Sink = Shader.PropertyToID("_Sink"), Rime = Shader.PropertyToID("_Rime"), Taper = Shader.PropertyToID("_Taper"), Joined = Shader.PropertyToID("_Joined"), OnWall = Shader.PropertyToID("_OnWall"), Lying = Shader.PropertyToID("_Lying"), Marked = Shader.PropertyToID("_Marked");

        // Трава у стены короткая и тонет в намёте на столько пикселей
        private const float TuftSink = 13f;

        // Небо рисуется в очереди 3500
        private const int UnderSky = 3400;
        private const string Wire = "PowerLine", Laundry = "clothesline";

        // Ниже этого лежит то, что плашмя: снег на него ложится вместе с землёй
        private const int GroundOrders = -90;

        // Листва узнаётся по имени рисунка: зелёный забор и зелёная машина осенью не желтеют. Живая изгородь желтеет одинаково, кусок к куску
        private const string Evergreen = "pine", Hedge = "bush", Tuft = "tuft", FrontShadow = "house_shadow_front", SideShadow = "house_shadow_side";
        private static readonly string[] Leafy = { "birch", "tree", "shrub", "flower", "tyre_bed", "vegetable" };

        // Не ноль: снег на хвою ложится как на листву
        private const float AlmostNone = 0.001f;
        private const string Dormer = "dormer";
        private const float BoardCap = 4f;

        private readonly Material _objects, _roofs, _grass, _lawn, _frontShadow, _cornerShadow, _wire, _shadow, _roofParts, _onRoofs, _boards, _dormers, _trees, _evergreens, _ground, _tufts, _laundry;

        private readonly Dictionary<string, Material> _tops = new();

        // Продолжается ли изгородь за этим куском: на стыке нет ни шапки, ни намёта, ни края
        private readonly Dictionary<(bool isUp, bool isDown, bool isLeft, bool isRight), Material> _hedges = new();

        // Всё, что стоит на земле и отбрасывает тень
        public List<SpriteRenderer> Standing { get; } = new();

        public SeasonSprites(Material material, Material wire) {
            _wire = wire;
            _trees = material;
            _objects = new Material(material);
            _objects.SetFloat(Leaves, 0f);
            bool[] both = { false, true };
            foreach ((bool isUp, bool isDown, bool isLeft, bool isRight) in both.SelectMany(u => both.SelectMany(d => both.SelectMany(l => both.Select(r => (u, d, l, r)))))) {
                Material hedge = new(material);
                hedge.SetFloat(OneHue, 1f);
                hedge.SetFloat(EdgeSolid, isUp ? 1f : 0f);
                hedge.SetVector(Joined, new Vector4(isLeft ? 1f : 0f, isRight ? 1f : 0f));
                if (isDown) {
                    hedge.SetFloat(Base, 0f);
                }

                _hedges[(isUp, isDown, isLeft, isRight)] = hedge;
            }

            _tufts = new Material(material);
            _tufts.SetFloat(Mottled, 1f);
            _tufts.SetFloat(Base, 0f);
            _tufts.SetFloat(Sink, TuftSink);
            // На висящей ткани снег держится только по верёвке
            _laundry = new Material(_objects);
            _laundry.SetFloat(Cap, 2f);
            _ground = new Material(material);
            _ground.SetFloat(Leaves, 0f);
            _ground.SetFloat(Cap, 0f);
            _roofs = new Material(material);
            _roofs.SetFloat(Flat, 1f);
            _roofs.SetFloat(Leaves, 0f);
            _roofs.SetFloat(Marked, 1f);
            _evergreens = new Material(material);
            _evergreens.SetFloat(Leaves, AlmostNone);
            _grass = new Material(material);
            _grass.SetFloat(Cap, 0f);
            _grass.SetFloat(Mottled, 1f);
            _frontShadow = new Material(_ground);
            _frontShadow.SetFloat(Taper, 1f);
            _cornerShadow = new Material(_ground);
            _cornerShadow.SetFloat(Taper, 2f);
            _shadow = new Material(_ground);
            _ground.SetFloat(OnWall, 1f);
            // Тени навеса и карниза лежат на стене, а не на снегу
            _roofParts = new Material(_objects);
            _roofParts.SetFloat(OnWall, 1f);
            // Заплата на крыше пропадает под тем же снегом, что и рубероид вокруг
            _onRoofs = new Material(_ground);
            _onRoofs.SetFloat(Lying, 1f);
            _dormers = new Material(_roofParts);
            _dormers.SetFloat(Marked, 1f);
            _boards = new Material(_roofParts);
            _boards.SetFloat(Cap, BoardCap);
            // Висит на стене: намёта под ней нет
            _boards.SetFloat(Base, 0f);
            _lawn = new Material(_grass);
            _lawn.SetFloat(Rime, 1f);
        }

        public void Dress(IBuiltDistrict district) {
            Material usual = district.TileMaterial;
            HashSet<Vector2Int> indoors = new(district.Plan.Houses.SelectMany(h => h.Plan.Rooms.SelectMany(r => r.Cells).Concat(h.Plan.Walls).Concat(h.Plan.Passages.SelectMany(p => p.Area.GetCells())).Select(c => c + h.Position)));
            foreach (Roof roof in district.Root.GetComponentsInChildren<Roof>(true)) {
                roof.Tilemap.GetComponent<Renderer>().sharedMaterial = _roofs;
                foreach (SpriteRenderer part in roof.GetComponentsInChildren<SpriteRenderer>(true).Where(p => p.sharedMaterial == usual)) {
                    // Стены верхних этажей нарисованы вместе с крышей, снег на них не лежит
                    if (part.sortingOrder < 0 && part.sortingOrder != Roof.RailingOrder) {
                        part.sharedMaterial = _ground;
                        continue;
                    }

                    string name = part.sprite == null ? string.Empty : part.sprite.name;
                    part.sharedMaterial = SnowyTops.IsLying(name) ? _onRoofs : SnowyTops.IsEdge(name) ? _roofs : SnowyTops.IsBoard(name) ? _boards : name.StartsWith(Dormer) ? _dormers : SnowyTops.Find(name, _objects, _tops) ?? _roofParts;
                }
            }

            HashSet<Vector2Int> hedges = new(district.Plan.Objects.Where(o => o.Type == FurnitureType.Bush).Select(o => o.Position));
            SpriteRenderer[] sprites = district.Root.GetComponentsInChildren<SpriteRenderer>(true);
            Dictionary<Vector2, float> sideShadows = sprites.Where(s => s.sprite != null && s.sprite.name.StartsWith(SideShadow)).GroupBy(s => (Vector2)s.transform.position).ToDictionary(g => g.Key, g => g.First().size.x);
            foreach (SpriteRenderer renderer in sprites) {
                if (renderer.sharedMaterial != usual || renderer.GetComponentInParent<Roof>(true) != null) {
                    continue;
                }

                if (renderer.sprite != null && renderer.sprite.name.StartsWith(FrontShadow)) {
                    // Угол тени скошен, только если слева не стоит другая часть дома
                    bool isJoined = indoors.Contains(Vector2Int.RoundToInt(renderer.transform.position + new Vector3(-0.5f, 0.5f)));
                    renderer.sharedMaterial = isJoined ? _shadow : _frontShadow;
                    AddCornerShadow(renderer, sideShadows);
                    continue;
                }

                if (renderer.sprite != null && renderer.sprite.name.StartsWith(SideShadow)) {
                    renderer.sharedMaterial = _shadow;
                    continue;
                }

                if (renderer.GetComponentInParent<WallDecor>(true) != null) {
                    // Козырёк под снегом, остальное на стене в тихий час сереет вместе с ней
                    renderer.sharedMaterial = SnowyTops.Find(renderer.sprite == null ? string.Empty : renderer.sprite.name, _objects, _tops) ?? _ground;
                    continue;
                }

                Vector3 position = GetOwner(renderer.transform, district.Root).position;
                if (Storeys.GetStorey(position.y) == 0 && indoors.Contains(Vector2Int.RoundToInt(position))) {
                    // Крыльцо и дверь стоят в проёме стены. В комнатах погоды нет по маске
                    renderer.sharedMaterial = SnowyTops.Find(renderer.sprite == null ? string.Empty : renderer.sprite.name, _objects, _tops) ?? _ground;
                }
                else if (Storeys.GetStorey(position.y) == 0) {
                    bool isLying = renderer.sortingOrder < GroundOrders;
                    renderer.sharedMaterial = isLying ? SnowyTops.Find(renderer.sprite == null ? string.Empty : renderer.sprite.name, _objects, _tops) ?? _grass : GetMaterial(renderer.sprite, Vector2Int.RoundToInt(position), hedges);
                    if (!isLying && renderer.sprite != null && renderer.drawMode == SpriteDrawMode.Simple) {
                        Standing.Add(renderer);
                    }
                }
            }

            // Дороги и стены под снегом не меняются, но в тихий час сереют вместе со всеми. Висят они не на районе, а на сетке сцены
            foreach (TilemapRenderer tilemap in Object.FindObjectsByType<TilemapRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) {
                if (tilemap.sharedMaterial != null && tilemap.sharedMaterial.shader == usual.shader) {
                    tilemap.sharedMaterial = _ground;
                }
            }

            LowerWires(district);
            foreach (Renderer grass in district.Grass) {
                grass.sharedMaterial = _lawn;
            }
        }

        // Тень перед домом и тень сбоку встречались ступенькой: на снегу это видно, поэтому угол между ними закрыт
        private void AddCornerShadow(SpriteRenderer front, Dictionary<Vector2, float> sideShadows) {
            Vector2 corner = (Vector2)front.transform.position + Vector2.right * front.size.x;
            if (!sideShadows.TryGetValue(corner, out float width)) {
                return;
            }

            SpriteRenderer shadow = Object.Instantiate(front, corner, Quaternion.identity, front.transform.parent);
            shadow.name = "CornerShadow";
            shadow.size = new Vector2(width, front.size.y);
            shadow.sharedMaterial = _cornerShadow;
        }

        // Провод выше всех предметов, но ниже тумана и метели. Над открытыми комнатами его нет
        private void LowerWires(IBuiltDistrict district) {
            Material material = new(_wire) { renderQueue = UnderSky };
            foreach (MeshRenderer wire in district.Root.GetComponentsInChildren<MeshRenderer>(true).Where(m => m.name.StartsWith(Wire))) {
                wire.sharedMaterial = material;
                wire.sortingOrder = 0;
            }
        }

        private Material GetMaterial(Sprite sprite, Vector2Int cell, HashSet<Vector2Int> hedges) {
            string name = sprite == null ? string.Empty : sprite.name;
            return name.StartsWith(Evergreen) ? _evergreens : name.StartsWith(Tuft) || name.StartsWith("grass") ? _tufts : name.StartsWith(Laundry) ? _laundry : name.StartsWith(Hedge) ? _hedges[(IsHedge(Vector2Int.up, 2), IsHedge(Vector2Int.down, 2), IsHedge(Vector2Int.left, 3), IsHedge(Vector2Int.right, 3))] : Leafy.Any(name.StartsWith) ? _trees : SnowyTops.Find(name, _objects, _tops) ?? _objects;

            bool IsHedge(Vector2Int side, int reach) => Enumerable.Range(1, reach).Any(i => hedges.Contains(cell + side * i));
        }

        // Предмет целиком: его рисунок может быть сдвинут за стену, а стоит он на улице
        private static Transform GetOwner(Transform part, Transform root) {
            while (part.parent != null && part.parent != root) {
                part = part.parent;
            }

            return part;
        }
    }
}
