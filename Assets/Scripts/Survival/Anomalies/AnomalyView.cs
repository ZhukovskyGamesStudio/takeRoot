using UnityEngine;

namespace Survival {
    // Рисует шейдер: квадратные пиксели, у каждого вида своё движение
    public class AnomalyView : MonoBehaviour {
        // Снизу круг на земле, сверху ещё место под искры и марево
        private const float Margin = 1.6f, Tall = 2.2f;
        private const int OrderOnFloor = 1;

        private static readonly int Kind = Shader.PropertyToID("_Kind"), Tint = Shader.PropertyToID("_Tint"), Shape = Shader.PropertyToID("_Shape"), Charge = Shader.PropertyToID("_Charge");

        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;

        public static AnomalyView Create(Anomaly anomaly, AnomalyConfig config) {
            GameObject body = new("Anomaly" + anomaly.Type);
            Vector2 size = new((anomaly.Radius + Margin) * 2f, (anomaly.Radius + Margin) * Tall);
            body.transform.position = new Vector3(anomaly.Center.x, anomaly.Center.y);
            body.AddComponent<MeshFilter>().sharedMesh = CreateQuad(size, anomaly.Radius + Margin);
            AnomalyView view = body.AddComponent<AnomalyView>();
            view._renderer = body.AddComponent<MeshRenderer>();
            view._renderer.sharedMaterial = config.Material;
            view._renderer.sortingOrder = OrderOnFloor;
            view._block = new MaterialPropertyBlock();
            view._block.SetFloat(Kind, (int)anomaly.Type);
            view._block.SetColor(Tint, config.GetColor(anomaly.Type));
            view._block.SetVector(Shape, new Vector4(anomaly.Radius, anomaly.Center.x * 0.37f, 0f, 0f));
            view.SetCharge(0f);
            return view;
        }

        // Электра перед разрядом разгорается: по этому и угадывают миг, когда проскочить
        public void SetCharge(float charge) {
            _block.SetFloat(Charge, charge);
            _renderer.SetPropertyBlock(_block);
        }

        // uv — клетки от середины аномалии
        private static Mesh CreateQuad(Vector2 size, float below) {
            float left = -size.x / 2f, right = size.x / 2f, bottom = -below * 0.8f, top = bottom + size.y;
            Vector3[] corners = { new(left, bottom), new(right, bottom), new(left, top), new(right, top) };
            return new Mesh {
                vertices = corners,
                uv = new Vector2[] { corners[0], corners[1], corners[2], corners[3] },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
        }
    }
}
