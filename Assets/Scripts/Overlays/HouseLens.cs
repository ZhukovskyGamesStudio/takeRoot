using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;
using LensTile = UnityEngine.Tilemaps.Tile;

// Линза того, что спрятано в стенах и под землёй: всё вокруг темнеет, от срезанных стен остаются силуэты, а провода или трубы
// видно поверх. Только там, где свои уже побывали
public abstract class HouseLens {
    // Туман рисуется на тысячном слое, линза над ним
    protected const int DimmingOrder = 1010, WallOrder = 1011, StreetOrder = 1012, LineOrder = 1013, CordOrder = 1014, PointOrder = 1015;

    // Линии стольких соседних рядов клеток на экране не смешиваются
    protected const int Layers = 8;

    // То, что идёт не в стене, а по потолку или под полом, бледнее
    protected const float HiddenAlpha = 0.45f;
    protected const int StreetThickness = 3;

    protected static readonly WireSides[] AllSides = { WireSides.Up, WireSides.Right, WireSides.Down, WireSides.Left };

    // Высота дверного проёма
    private const int DoorHeight = 4;

    // Уличная линия открывается кусками такой длины, под землёй она штрихами
    private const float StreetPiece = 2f;
    private const int Dash = 14;

    protected class Part {
        public Vector2Int Cell;
        public RectInt Area;
        public Renderer Renderer;

        // Над крышами и под землёй, крыши его не закрывают
        public bool IsStreet;

        // Кусок ввода, который видно, только пока у дома есть крыша, или только без неё
        public bool? IsUnderRoof;

        // Прибор стоит за стеной с розеткой: пока она целая, шнура не видно
        public bool IsBehindWall;

        public virtual void Repaint() { }
    }

    // Клетка силуэта: какая стена её закрывает, если смотреть спереди
    private class WallCell {
        public Vector2Int Source;
        public RectInt Area;
        public bool IsTop, IsShown;
    }

    private readonly LensConfig _config;
    private readonly IFogOfWarService _fog;
    private readonly RectInt _map;
    private readonly GameObject _root;
    private readonly Tilemap _walls;
    private readonly LensTile _wall, _wallTop;
    private readonly Dictionary<Vector2Int, WallCell> _wallCells = new();
    private readonly List<Part> _parts = new();
    private readonly Dictionary<RectInt, bool> _covered = new();

    protected HouseLens(string name, LensConfig config, IFogOfWarService fog, RectInt map) {
        _config = config;
        _fog = fog;
        _map = map;
        _root = new GameObject(name);
        AddDimming(map);
        Sprite pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one / 2f, 1f, 0, SpriteMeshType.FullRect);
        _wall = CreateTile(pixel, config.Wall);
        _wallTop = CreateTile(pixel, config.WallTop);
        _walls = CreateTilemap("Walls", WallOrder);
    }

    public bool IsActive => _root.activeSelf;

    public void SetActive(bool isActive) {
        _root.SetActive(isActive);
        if (isActive) {
            Refresh();
        }
    }

    // Под целой крышей и в неразведанных комнатах ничего не показывается
    public void Refresh() {
        _covered.Clear();
        RefreshLines();

        // Срезанная стена стоит силуэтом, иначе линия на ней висит посреди комнаты
        foreach ((Vector2Int cell, WallCell wall) in _wallCells) {
            bool isShown = IsShown(wall.Source, wall.Area) && !_fog.IsWallFull(wall.Source);
            if (isShown != wall.IsShown) {
                wall.IsShown = isShown;
                _walls.SetTile((Vector3Int)cell, !isShown ? null : wall.IsTop ? _wallTop : _wall);
            }
        }

        foreach (Part part in _parts) {
            bool isRightRoof = part.IsUnderRoof == null || IsCovered(part.Area) == part.IsUnderRoof;
            bool isHidden = part.IsBehindWall && _fog.IsWallFull(part.Cell);
            part.Repaint();
            part.Renderer.enabled = isRightRoof && !isHidden && (part.IsStreet ? _fog.IsOpened(part.Cell) : IsShown(part.Cell, part.Area));
        }
    }

    protected abstract void RefreshLines();

    protected bool IsShown(Vector2Int cell, RectInt area) => !IsCovered(area) && _fog.IsOpened(cell);

    private bool IsCovered(RectInt area) {
        if (!_covered.TryGetValue(area, out bool isCovered)) {
            _covered[area] = isCovered = _fog.OpaqueRoofs.Any(r => r.xMin <= area.center.x && r.xMax >= area.center.x && r.yMin <= area.yMax && r.yMax >= area.yMax);
        }

        return isCovered;
    }

    protected void AddWalls(HouseStorey house) {
        HashSet<Vector2Int> walls = house.House.Walls;
        List<Vector2Int> cells = walls.Concat(house.House.Passages.SelectMany(p => p.Area.GetCells())).ToList();
        foreach (Vector2Int cell in cells.SelectMany(c => Enumerable.Range(0, WallsView.FULL_WALL_HEIGHT + 1).Select(i => c + Vector2Int.up * i)).Distinct()) {
            // Ближняя к зрителю стена закрывает дальние, а сквозь проём их видно
            for (int height = WallsView.FULL_WALL_HEIGHT; height >= 0; height--) {
                Vector2Int source = cell + Vector2Int.down * height;
                if (walls.Contains(source) || (height >= DoorHeight && house.House.IsPassage(source))) {
                    _wallCells[cell + house.Position] = new WallCell { Source = GetWall(source) + house.Position, Area = house.Area, IsTop = height == WallsView.FULL_WALL_HEIGHT };
                    break;
                }
            }
        }

        // Стена над проёмом срезается вместе с той, что рядом
        Vector2Int GetWall(Vector2Int cell) {
            Vector2Int step = house.House.IsPassage(cell + Vector2Int.up) || walls.Contains(cell + Vector2Int.up) ? Vector2Int.down : Vector2Int.left;
            while (house.House.IsPassage(cell)) {
                cell += step;
            }

            return cell;
        }
    }

    protected void AddPart(Part part) => _parts.Add(part);

    protected void AddPieces(StreetLine line, Color color, bool? isUnderRoof = null, bool isInHouse = false) {
        int pieces = Mathf.CeilToInt(Vector2.Distance(line.From, line.To) * line.Part / StreetPiece);
        for (int i = 0; i < pieces; i++) {
            float start = line.Part * i / pieces, end = line.Part * (i + 1) / pieces;
            Vector2Int cell = Vector2Int.RoundToInt(line.GetPoint((start + end) / 2f));
            if (!_map.Contains(cell)) {
                continue;
            }

            PixelLine piece = new();
            piece.Add(line.From, line.To, line.Sag, color, StreetThickness, start, end, line.IsUnderground ? Dash : 0);
            AddPart(new Part { Cell = cell, Area = line.House?.Area ?? default, IsUnderRoof = isUnderRoof, IsStreet = !isInHouse, Renderer = CreateLine(piece, "Street", StreetOrder) });
        }
    }

    protected MeshRenderer CreateLine(PixelLine line, string name, int order) => line.Create(name, _root.transform, _config.Material, order);

    protected SpriteRenderer CreateIcon(Sprite sprite) {
        SpriteRenderer icon = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
        icon.transform.SetParent(_root.transform, false);
        icon.sprite = sprite;
        icon.sharedMaterial = _config.Material;
        icon.sortingOrder = PointOrder;
        return icon;
    }

    protected static Vector2Int GetStep(WireSides side) {
        return side switch { WireSides.Up => Vector2Int.up, WireSides.Right => Vector2Int.right, WireSides.Down => Vector2Int.down, _ => Vector2Int.left };
    }

    protected static Vector2 Snap(Vector2 position) {
        const float pixels = 32f;
        return new Vector2(Mathf.Round(position.x * pixels), Mathf.Round(position.y * pixels)) / pixels;
    }

    private void AddDimming(RectInt map) {
        SpriteRenderer dimming = new GameObject("Dimming").AddComponent<SpriteRenderer>();
        dimming.transform.SetParent(_root.transform, false);
        dimming.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
        dimming.sharedMaterial = _config.Material;
        dimming.color = _config.Dimming;
        dimming.sortingOrder = DimmingOrder;
        dimming.transform.position = new Vector3(map.xMin - 0.5f, map.yMin - 0.5f);
        dimming.transform.localScale = new Vector3(map.width, map.height, 1f);
    }

    protected Tilemap CreateTilemap(string name, int order, Vector2 shift = default) {
        Grid grid = new GameObject(name).AddComponent<Grid>();
        grid.transform.SetParent(_root.transform, false);
        grid.transform.position = shift;
        Tilemap tilemap = new GameObject("Tilemap", typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
        tilemap.transform.SetParent(grid.transform, false);
        // Середина клетки — в целых координатах
        tilemap.tileAnchor = Vector3.zero;
        TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
        renderer.sharedMaterial = _config.Material;
        renderer.sortingOrder = order;
        return tilemap;
    }

    // Линия из пикселей хранит цвет в самой сетке, а не в материале
    protected static void Paint(Renderer renderer, Color color) {
        if (renderer is SpriteRenderer sprite) {
            sprite.color = color;
        } else {
            Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            mesh.SetColors(Enumerable.Repeat(color, mesh.vertexCount).ToList());
        }
    }

    protected static LensTile CreateTile(Sprite sprite, Color color) {
        LensTile tile = ScriptableObject.CreateInstance<LensTile>();
        tile.sprite = sprite;
        tile.color = color;
        return tile;
    }
}
