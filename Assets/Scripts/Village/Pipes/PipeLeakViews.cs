using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Лужи на месте течей: по ним можно нажать и увидеть, как идёт починка
    public class PipeLeakViews {
        private const string Path = "Prefabs/Survival/PipeLeak", MaterialPath = "Survival/PipeLeak";

        // На полу, под мебелью
        private const int Order = -90;
        private static readonly Vector2 Size = new(3f, 2.5f);

        private readonly Dictionary<PipeLeak, SwitchPanel> _views = new();
        private SwitchPanel _prefab;

        public void Add(PipeLeak leak) {
            _prefab = _prefab != null ? _prefab : Resources.Load<SwitchPanel>(Path);
            SwitchPanel view = Object.Instantiate(_prefab, new Vector3(leak.Place.x, leak.Place.y), Quaternion.identity);
            view.Init(leak.Place, new[] { leak });
            AddPuddle(view.gameObject);
            _views[leak] = view;
        }

        public void Remove(PipeLeak leak) {
            if (_views.Remove(leak, out SwitchPanel view) && view != null) {
                Object.Destroy(view.gameObject);
            }
        }

        private static void AddPuddle(GameObject view) {
            Vector2 half = Size;
            view.AddComponent<MeshFilter>().mesh = new Mesh {
                vertices = new Vector3[] { -half, new(-half.x, half.y), half, new(half.x, -half.y) }, uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }, triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            MeshRenderer renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Resources.Load<Material>(MaterialPath);
            renderer.sortingOrder = Order;
        }
    }
}
