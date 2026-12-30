using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Survival {
    // Раздаёт тому, что стоит под небом, материал со снегом и осенней листвой. Рисунки остаются прежними
    public class SeasonSprites {
        private static readonly int Cap = Shader.PropertyToID("_Cap"), Flat = Shader.PropertyToID("_Flat"), Leaves = Shader.PropertyToID("_Leaves"), Mottled = Shader.PropertyToID("_Mottled"), OneHue = Shader.PropertyToID("_OneHue"), EdgeSolid = Shader.PropertyToID("_EdgeSolid"), Base = Shader.PropertyToID("_Base"), Sink = Shader.PropertyToID("_Sink");

        // Трава у стены короткая и тонет в намёте на столько пикселей
        private const float TuftSink = 13f;

        // Небо рисуется в очереди 3500
        private const int UnderSky = 3400;
        private const string Wire = "PowerLine", Laundry = "clothesline";

        // Ниже этого лежит то, что плашмя: снег на него ложится вместе с землёй
        private const int GroundOrders = -90;

        // Листва узнаётся по имени рисунка: зелёный забор и зелёная машина осенью не желтеют. Живая изгородь желтеет одинаково, кусок к куску
        private const string Evergreen = "pine", Hedge = "bush", Tuft = "tuft";
        private static readonly string[] Leafy = { "birch", "tree", "shrub", "flower", "tyre_bed", "vegetable" };

        // Не ноль: снег на хвою ложится как на листву
        private const float AlmostNone = 0.001f;

        private readonly Material _objects, _roofs, _grass, _trees, _evergreens, _ground, _tufts, _laundry;

        private readonly Dictionary<string, Material> _tops = new();

        // Продолжается ли изгородь за этим куском вверх и вниз: на стыке нет ни шапки, ни намёта
        private readonly Dictionary<(bool isUp, bool isDown), Material> _hedges = new();

        // Всё, что стоит на земле и отбрасывает тень
        public List<SpriteRenderer> Standing { get; } = new();

        public SeasonSprites(Material material) {
            _trees = material;
            _objects = new Material(material);
            _objects.SetFloat(Leaves, 0f);
            foreach (bool isUp in new[] { false, true }) {
                foreach (bool isDown in new[] { false, true }) {
                    Material hedge = new(material);
                    hedge.SetFloat(OneHue, 1f);
                    hedge.SetFloat(EdgeSolid, isUp ? 1f : 0f);
                    if (isDown) {
                        hedge.SetFloat(Base, 0f);
                    }

                    _hedges[(isUp, isDown)] = hedge;
                }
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
            _evergreens = new Material(material);
            _evergreens.SetFloat(Leaves, AlmostNone);
            _grass = new Material(material);
            _grass.SetFloat(Cap, 0f);
            _grass.SetFloat(Mottled, 1f);
        }

        public void Dress(DistrictBuilder district) {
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

                    part.sharedMaterial = SnowyTops.Find(part.sprite == null ? string.Empty : part.sprite.name, _objects, _tops) ?? _objects;
                }
            }

            HashSet<Vector2Int> hedges = new(district.Plan.Objects.Where(o => o.Type == FurnitureType.Bush).Select(o => o.Position));
            foreach (SpriteRenderer renderer in district.Root.GetComponentsInChildren<SpriteRenderer>(true)) {
                if (renderer.sharedMaterial != usual || renderer.GetComponentInParent<Roof>(true) != null) {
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

            DressMeshes(district, usual);
            foreach (Renderer grass in district.Grass) {
                grass.sharedMaterial = _grass;
            }
        }

        // Газовые трубы и провода собраны в коде, у труб свой лист рисунков
        private void DressMeshes(DistrictBuilder district, Material usual) {
            Dictionary<Material, Material> dressed = new();
            Material wires = new(_ground) { renderQueue = UnderSky };
            foreach (MeshRenderer mesh in district.Root.GetComponentsInChildren<MeshRenderer>(true).Where(m => m.sharedMaterial != null && m.sharedMaterial.shader == usual.shader)) {
                if (mesh.name.StartsWith(Wire)) {
                    // Провод выше всех предметов, но ниже тумана и метели
                    mesh.sharedMaterial = wires;
                    mesh.sortingOrder = 0;
                    continue;
                }

                if (!dressed.TryGetValue(mesh.sharedMaterial, out Material material)) {
                    dressed[mesh.sharedMaterial] = material = new Material(_ground) { mainTexture = mesh.sharedMaterial.mainTexture };
                }

                mesh.sharedMaterial = material;
            }
        }

        private Material GetMaterial(Sprite sprite, Vector2Int cell, HashSet<Vector2Int> hedges) {
            string name = sprite == null ? string.Empty : sprite.name;
            return name.StartsWith(Evergreen) ? _evergreens : name.StartsWith(Tuft) || name.StartsWith("grass") ? _tufts : name.StartsWith(Laundry) ? _laundry : name.StartsWith(Hedge) ? _hedges[(IsHedge(1) || IsHedge(2), IsHedge(-1) || IsHedge(-2))] : Leafy.Any(name.StartsWith) ? _trees : SnowyTops.Find(name, _objects, _tops) ?? _objects;

            bool IsHedge(int up) => hedges.Contains(cell + Vector2Int.up * up);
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
