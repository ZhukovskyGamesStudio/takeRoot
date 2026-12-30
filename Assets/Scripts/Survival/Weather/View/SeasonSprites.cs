using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Раздаёт тому, что стоит под небом, материал со снегом и осенней листвой. Рисунки остаются прежними
    public class SeasonSprites {
        private static readonly int Cap = Shader.PropertyToID("_Cap"), Flat = Shader.PropertyToID("_Flat"), Leaves = Shader.PropertyToID("_Leaves"), Mottled = Shader.PropertyToID("_Mottled"), OneHue = Shader.PropertyToID("_OneHue");

        // Ниже этого лежит то, что плашмя: снег на него ложится вместе с землёй
        private const int GroundOrders = -90;

        // Листва узнаётся по имени рисунка: зелёный забор и зелёная машина осенью не желтеют. Живая изгородь желтеет одинаково, кусок к куску
        private const string Evergreen = "pine", Hedge = "bush";
        private static readonly string[] Leafy = { "birch", "tree", "shrub", "tuft", "flower", "tyre_bed", "vegetable" };

        // Не ноль: снег на хвою ложится как на листву
        private const float AlmostNone = 0.001f;

        private readonly Material _objects, _roofs, _grass, _trees, _evergreens, _hedges;

        public SeasonSprites(Material material) {
            _trees = material;
            _objects = new Material(material);
            _objects.SetFloat(Leaves, 0f);
            _hedges = new Material(material);
            _hedges.SetFloat(OneHue, 1f);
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
                foreach (SpriteRenderer part in roof.GetComponentsInChildren<SpriteRenderer>(true).Where(p => p.sharedMaterial == usual && (p.sortingOrder >= 0 || p.sortingOrder == Roof.RailingOrder))) {
                    part.sharedMaterial = _objects;
                }
            }

            foreach (SpriteRenderer renderer in district.Root.GetComponentsInChildren<SpriteRenderer>(true)) {
                if (renderer.sharedMaterial != usual || renderer.GetComponentInParent<Roof>(true) != null || renderer.GetComponentInParent<WallDecor>(true) != null) {
                    continue;
                }

                Vector3 position = GetOwner(renderer.transform, district.Root).position;
                if (Storeys.GetStorey(position.y) == 0 && !indoors.Contains(Vector2Int.RoundToInt(position))) {
                    renderer.sharedMaterial = renderer.sortingOrder < GroundOrders ? _grass : GetMaterial(renderer.sprite);
                }
            }

            foreach (Renderer grass in district.Grass) {
                grass.sharedMaterial = _grass;
            }
        }

        private Material GetMaterial(Sprite sprite) {
            string name = sprite == null ? string.Empty : sprite.name;
            return name.StartsWith(Evergreen) ? _evergreens : name.StartsWith(Hedge) ? _hedges : Leafy.Any(name.StartsWith) ? _trees : _objects;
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
