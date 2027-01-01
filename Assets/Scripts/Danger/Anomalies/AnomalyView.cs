using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace Survival {
    // Три слоя: лежит на земле под предметами, висит над ней и дрожащий воздух поверх всего
    public class AnomalyView : MonoBehaviour {
        // Выше полов и снега, ниже луж, следов и мебели
        private const int GroundOrder = -92;
        private const float Margin = 1f, AirHeight = 3f;
        private const string WarpLayer = "WatchingSettler", GrassTufts = "GrassTufts";

        private static readonly int Kind = Shader.PropertyToID("_Kind"), IsAir = Shader.PropertyToID("_IsAir"), Shape = Shader.PropertyToID("_Shape"), Charge = Shader.PropertyToID("_Charge"),
            FloorTex = Shader.PropertyToID("_FloorTex"), FloorPlace = Shader.PropertyToID("_FloorPlace");

        private MaterialPropertyBlock _block;
        private MeshRenderer _ground, _air, _warp;
        private Mesh _mesh;
        private ElectraArcs _arcs;

        public static AnomalyView Create(Anomaly anomaly, AnomalyConfig config) {
            GameObject body = new("Anomaly" + anomaly.Type);
            body.transform.position = new Vector3(anomaly.Center.x, anomaly.Center.y);
            AnomalyView view = body.AddComponent<AnomalyView>();
            // Лунки и опалины зависят только от места, поэтому у обоих игроков они одни и те же
            Random.State state = Random.state;
            Random.InitState(anomaly.Center.x * 1000 + anomaly.Center.y);
            view.Init(anomaly, config);
            Random.state = state;
            return view;
        }

        private void Init(Anomaly anomaly, AnomalyConfig config) {
            _mesh = CreateQuad(anomaly.Radius + Margin);
            _block = new MaterialPropertyBlock();
            _block.SetFloat(Kind, (int)anomaly.Type);
            _block.SetVector(Shape, new Vector4(anomaly.Radius, Mathf.Repeat(anomaly.Center.x * 0.37f + anomaly.Center.y * 0.61f, 50f)));
            _ground = AddLayer("Ground", config.Material);
            _ground.sortingOrder = GroundOrder;
            if (anomaly.Type != AnomalyType.Jelly) {
                _air = AddLayer("Air", config.Material);
                // Группа стоит на месте аномалии, поэтому крыша, стены и те, кто ближе, рисуются поверх
                _air.gameObject.AddComponent<SortingGroup>();
            }

            if (anomaly.Type is AnomalyType.Scorcher or AnomalyType.Ripple) {
                _warp = AddLayer("Warp", config.WarpMaterial);
                _warp.sortingLayerName = WarpLayer;
                _warp.enabled = false;
            }

            if (anomaly.Type == AnomalyType.Electra) {
                _arcs = new ElectraArcs(transform, anomaly.Radius);
            }

            if (anomaly.Type == AnomalyType.Ripple) {
                RippleThings things = new(anomaly.Radius);
                things.Show(_block);
                ClearGrass(things.GetBareCells(anomaly.Center));
            }

            AddLight(config.GetLight(anomaly.Type));
            SetCharge(0f);
        }

        // Высокая трава прошла бы сквозь ком и закрыла лунку
        private static void ClearGrass(IEnumerable<Vector2Int> cells) {
            Tilemap grass = FindObjectsByType<Tilemap>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == GrassTufts);
            if (grass == null) {
                return;
            }

            foreach (Vector2Int cell in cells) {
                grass.SetTile((Vector3Int)cell, null);
            }
        }

        private MeshRenderer AddLayer(string layerName, Material material) {
            GameObject layer = new(layerName);
            layer.transform.SetParent(transform, false);
            layer.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer view = layer.AddComponent<MeshRenderer>();
            view.sharedMaterial = material;
            return view;
        }

        private void AddLight(AnomalyLight glow) {
            if (glow.Radius < 1f) {
                return;
            }

            GameObject lamp = new("Light");
            lamp.SetActive(false);
            lamp.transform.SetParent(transform, false);
            lamp.AddComponent<LightSource>().Init(glow.Color, glow.Radius);
            lamp.SetActive(true);
        }

        // Электра перед разрядом разгорается: по этому и угадывают миг, когда проскочить
        public void SetCharge(float charge) {
            _arcs?.Update(charge, _block);
            _block.SetFloat(Charge, charge);
            _block.SetFloat(IsAir, 0f);
            _ground.SetPropertyBlock(_block);
            _block.SetFloat(IsAir, 1f);
            if (_air != null) {
                _air.SetPropertyBlock(_block);
            }

            if (_warp != null) {
                _warp.SetPropertyBlock(_block);
            }
        }

        // Под закрытой крышей остаётся только свет в окнах. Воздух дрожит поверх всей картинки, поэтому его нет и в тумане
        public void SetVisible(bool isUnderRoof, bool isKnown) {
            _ground.enabled = !isUnderRoof;
            if (_air != null) {
                _air.enabled = !isUnderRoof;
            }

            if (_warp != null) {
                _warp.enabled = isKnown && !isUnderRoof;
            }
        }

        // Раскалённое место показывает стыки того пола, на котором лежит.
        // Рисунок пола повторяется каждые cells клеток, start — где на нём середина аномалии
        public void SetFloor(Texture floor, Vector2 start, float cells) {
            _block.SetTexture(FloorTex, floor);
            _block.SetVector(FloorPlace, new Vector4(Mathf.Repeat(start.x, cells), Mathf.Repeat(start.y, cells), cells));
            SetCharge(0f);
        }

        private static Mesh CreateQuad(float reach) {
            return new Mesh {
                vertices = new Vector3[] { new(-reach, -reach), new(reach, -reach), new(-reach, reach + AirHeight), new(reach, reach + AirHeight) },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 2, 3, 1 }
            };
        }

        private void OnDestroy() {
            Destroy(_mesh);
        }
    }
}
