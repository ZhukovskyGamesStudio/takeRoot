using UnityEngine;

// Улица под верхним этажом: их снимает отдельная камера, а картинка лежит позади него, темнее
public class LowerStoreyView : MonoBehaviour {
    private static readonly Color Dimmed = new(0.5f, 0.52f, 0.58f);

    private Camera _main, _lower;
    private RenderTexture _texture;
    private MeshRenderer _picture;
    private Mesh _mesh;

    // Какой этаж сейчас над улицей
    public int Storey { get; set; }

    public static LowerStoreyView Create(Camera main, Material material) {
        LowerStoreyView view = new GameObject("LowerStorey").AddComponent<LowerStoreyView>();
        view.Init(main, material);
        return view;
    }

    private void Init(Camera main, Material material) {
        _main = main;
        _lower = new GameObject("LowerStoreyCamera").AddComponent<Camera>();
        _lower.transform.SetParent(transform, false);
        _lower.CopyFrom(main);
        _lower.depth = main.depth - 1f;

        GameObject picture = new("Picture");
        picture.transform.SetParent(transform, false);
        _mesh = new Mesh {
            vertices = new Vector3[] { new(-0.5f, -0.5f), new(-0.5f, 0.5f), new(0.5f, 0.5f), new(0.5f, -0.5f) },
            uv = new Vector2[] { new(0f, 0f), new(0f, 1f), new(1f, 1f), new(1f, 0f) },
            colors = new[] { Dimmed, Dimmed, Dimmed, Dimmed },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        picture.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _picture = picture.AddComponent<MeshRenderer>();
        _picture.material = material;
        _picture.sortingOrder = short.MinValue;
    }

    // Камера успела сдвинуться за этот кадр, поэтому догоняем её в самом конце
    private void LateUpdate() {
        if (_main == null) {
            return;
        }

        UpdateTexture();
        Vector3 position = _main.transform.position;
        _lower.orthographicSize = _main.orthographicSize;
        _lower.transform.position = position - (Vector3)Storeys.GetViewShift(Storey);
        float height = _main.orthographicSize * 2f;
        _picture.transform.position = new Vector3(position.x, position.y, 0f);
        _picture.transform.localScale = new Vector3(height * _main.aspect, height, 1f);
    }

    private void UpdateTexture() {
        if (_texture != null && _texture.width == _main.pixelWidth && _texture.height == _main.pixelHeight) {
            return;
        }

        ReleaseTexture();
        _texture = new RenderTexture(_main.pixelWidth, _main.pixelHeight, 24) { filterMode = FilterMode.Point };
        _lower.targetTexture = _texture;
        _picture.material.mainTexture = _texture;
    }

    private void ReleaseTexture() {
        if (_texture != null) {
            _lower.targetTexture = null;
            _texture.Release();
            Destroy(_texture);
        }
    }

    private void OnDestroy() {
        ReleaseTexture();
        Destroy(_picture.material);
        Destroy(_mesh);
    }
}
