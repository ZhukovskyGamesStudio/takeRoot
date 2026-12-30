using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Раздаёт тому, что стоит под небом, материал со снегом и осенней листвой. Рисунки остаются прежними
    public class SeasonSprites {
        private static readonly int Cap = Shader.PropertyToID("_Cap"), Flat = Shader.PropertyToID("_Flat"), Leaves = Shader.PropertyToID("_Leaves"), Mottled = Shader.PropertyToID("_Mottled");

        // Ниже этого лежит то, что плашмя: снег на него ложится вместе с землёй
        private const int GroundOrders = -90;

        // Хвоя зеленеет круглый год
        private const string Evergreen = "pine";

        // Не ноль: снег на хвою ложится как на листву
        private const float AlmostNone = 0.001f;

        private readonly Material _objects, _roofs, _grass, _evergreens;

        public SeasonSprites(Material material) {
            _objects = material;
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
            HashSet<Vector2Int> indoors = new(district.Plan.Houses.SelectMany(h => h.Plan.Rooms.SelectMany(r => r.Cells).Concat(h.Plan.Walls).Select(c => c + h.Position)));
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
                    renderer.sharedMaterial = renderer.sortingOrder < GroundOrders ? _grass : renderer.sprite != null && renderer.sprite.name.StartsWith(Evergreen) ? _evergreens : _objects;
                }
            }

            foreach (Renderer grass in district.Grass) {
                grass.sharedMaterial = _grass;
            }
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
