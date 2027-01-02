using UnityEngine;

// Прежний этаж тает поверх нового, чтобы картинка не прыгала. Снимок лежит в мире, поэтому интерфейс не тает
public class StoreyFade : MonoBehaviour {
    private const float Seconds = 0.3f, GrowOnRise = 0.07f, ShrinkOnDescent = 0.05f;
    private const int Side = 4;
    private static readonly float[] Steps = { -0.5f, -0.44f, 0.44f, 0.5f };

    private readonly Color[] _colors = new Color[Side * Side];
    private Camera _main;
    private MeshRenderer _picture;
    private Mesh _mesh;
    private RenderTexture _shown, _spare;
    private Vector2 _size;
    private float _growth, _progress;

    public static StoreyFade Create(Camera main, Material material) {
        StoreyFade fade = new GameObject("StoreyFade").AddComponent<StoreyFade>();
        fade.Init(main, material);
        return fade;
    }

    private void Init(Camera main, Material material) {
        _main = main;
        _mesh = CreateMesh();
        gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
        _picture = gameObject.AddComponent<MeshRenderer>();
        _picture.material = material;
        _picture.sortingLayerID = SortingLayer.layers[^1].id;
        _picture.sortingOrder = short.MaxValue;
        _picture.enabled = false;
    }

    // Звать до того, как камера уедет. shift — куда сдвигается дом на карте
    public void Play(Vector2 shift, bool isRising) {
        // Повторное нажатие снимает и недотаявшую картинку, поэтому пишем в другую текстуру
        (_shown, _spare) = (_spare, _shown);
        Capture();
        _picture.material.mainTexture = _shown;
        float height = _main.orthographicSize * 2f;
        _size = new Vector2(height * _main.aspect, height);
        transform.position = (Vector2)_main.transform.position + shift;
        _growth = isRising ? GrowOnRise : -ShrinkOnDescent;
        _progress = 0f;
        Draw();
        _picture.enabled = true;
    }

    private void Capture() {
        if (_shown == null || _shown.width != _main.pixelWidth || _shown.height != _main.pixelHeight) {
            Release(_shown);
            _shown = new RenderTexture(_main.pixelWidth, _main.pixelHeight, 24) { filterMode = FilterMode.Bilinear };
        }

        RenderTexture target = _main.targetTexture;
        _main.targetTexture = _shown;
        _main.Render();
        _main.targetTexture = target;
    }

    private void LateUpdate() {
        if (!_picture.enabled) {
            return;
        }

        // Кадр со сменой этажа долгий: без предела он съел бы пол-эффекта
        _progress += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / Seconds;
        if (_progress >= 1f) {
            _picture.enabled = false;
            return;
        }

        Draw();
    }

    private void Draw() {
        float eased = Mathf.SmoothStep(0f, 1f, _progress);
        transform.localScale = _size * (1f + _growth * eased);
        float middle = 1f - eased;
        // Уменьшаясь, снимок отходит от края экрана: край тает раньше, иначе видна рамка
        float edge = _growth < 0f ? middle * Mathf.Clamp01(1f - _progress * 4f) : middle;
        for (int i = 0; i < _colors.Length; i++) {
            bool isEdge = i % Side is 0 or Side - 1 || i / Side is 0 or Side - 1;
            _colors[i] = new Color(1f, 1f, 1f, isEdge ? edge : middle);
        }

        _mesh.colors = _colors;
    }

    private static Mesh CreateMesh() {
        Vector3[] vertices = new Vector3[Side * Side];
        Vector2[] uv = new Vector2[Side * Side];
        int[] triangles = new int[(Side - 1) * (Side - 1) * 6];
        int next = 0;
        for (int i = 0; i < vertices.Length; i++) {
            vertices[i] = new Vector3(Steps[i % Side], Steps[i / Side]);
            uv[i] = (Vector2)vertices[i] + Vector2.one * 0.5f;
            if (i % Side == Side - 1 || i / Side == Side - 1) {
                continue;
            }

            foreach (int corner in new[] { i, i + Side, i + Side + 1, i, i + Side + 1, i + 1 }) {
                triangles[next++] = corner;
            }
        }

        return new Mesh { vertices = vertices, uv = uv, triangles = triangles };
    }

    private static void Release(RenderTexture texture) {
        if (texture != null) {
            texture.Release();
            Destroy(texture);
        }
    }

    private void OnDestroy() {
        Release(_shown);
        Release(_spare);
        Destroy(_picture.material);
        Destroy(_mesh);
    }
}
