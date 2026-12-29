using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Земля поверх подвала, куда ещё не заглядывали: крыши у него нет, а догадаться о нём игрок не должен
public class BasementCover : MonoBehaviour {
    private const float FadeTime = 0.35f;

    private const int WallHeight = WallsView.FULL_WALL_HEIGHT;

    private List<Vector2Int> _entrances;
    private MeshRenderer _renderer;
    private Mesh _mesh;
    private Color[] _colors;
    private float _alpha = 1f;

    // Комнаты, стены и дальняя стена, поднятая над последним рядом клеток
    public RectInt Cells { get; private set; }
    public Rect Area => new(Cells.position - Vector2.one / 2f, Cells.size);
    public bool IsOpened { get; private set; }

    // Комнаты со стенами вокруг: между ними, под пристройками без подвала, земля, и туман там не нужен
    public IReadOnlyList<RectInt> Rooms { get; private set; }

    // Земля вплотную к ним
    public IReadOnlyList<Vector2Int> SoilAround { get; private set; }

    // entrances — клетки у нижних ступеней: мимо них в подвал не попасть
    public void Init(RectInt cells, IEnumerable<RectInt> rooms, IEnumerable<Vector2Int> entrances) {
        Cells = cells;
        Rooms = rooms.Select(r => new RectInt(r.position - Vector2Int.one, r.size + new Vector2Int(2, 2 + WallHeight))).ToList();
        HashSet<Vector2Int> inside = new(Rooms.SelectMany(GetCells));
        SoilAround = Rooms.SelectMany(r => GetCells(new RectInt(r.position - Vector2Int.one, r.size + Vector2Int.one * 2))).Where(c => !inside.Contains(c)).Distinct().ToList();
        _entrances = entrances.ToList();
        _renderer = GetComponent<MeshRenderer>();
        _mesh = GetComponent<MeshFilter>().sharedMesh;
        _colors = _mesh.colors;
    }

    private static IEnumerable<Vector2Int> GetCells(RectInt area) {
        foreach (Vector2Int cell in area.allPositionsWithin) {
            yield return cell;
        }
    }

    // climberCells — где нарисованы те, кто сейчас на лестнице. Возвращает, поменялось ли что-нибудь
    public bool UpdateOpened(HashSet<Vector2Int> openedCells, HashSet<Vector2Int> climberCells) {
        bool wasOpened = IsOpened;
        IsOpened = _entrances.Any(openedCells.Contains) || climberCells.Any(Cells.Contains);
        return wasOpened != IsOpened;
    }

    public void Animate() {
        float target = IsOpened ? 0f : 1f;
        if (Mathf.Approximately(_alpha, target)) {
            return;
        }

        _alpha = Mathf.MoveTowards(_alpha, target, Time.unscaledDeltaTime / FadeTime);
        for (int i = 0; i < _colors.Length; i++) {
            _colors[i].a = _alpha;
        }

        _mesh.colors = _colors;
        _renderer.enabled = _alpha > 0f;
    }
}
