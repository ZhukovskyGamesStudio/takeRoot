using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;
using WireTile = UnityEngine.Tilemaps.Tile;

// Линза проводов: всё вокруг темнеет, а поверх видно проводку внутри стен. Только там, где свои уже побывали
public class WiresLens {
    // Туман рисуется на тысячном слое, линза над ним
    private const int DimmingOrder = 1010, WireOrder = 1011, CordOrder = 1012, PointOrder = 1013;

    // Насколько у навесных предметов рисунок ниже середины клетки
    private const float WallItemShift = 0.28f;

    // Верх ящика счётчика над серединой клетки
    private const float MeterTop = 3f;
    private const int Dash = 14, StreetThickness = 3, CordThickness = 2;
    private const float CordBend = 0.22f;

    // Уличный провод открывается кусками такой длины
    private const float StreetPiece = 2f;

    // Провод над дверью или по потолку бледнее того, что в стене
    private const float OverheadAlpha = 0.45f;

    private class Part {
        public Vector2Int Cell;
        public RectInt Area;
        public Renderer Renderer;

        // Над крышами и под землёй, крыши его не закрывают
        public bool IsStreet;

        // Кусок ввода, который зависит от стены дома: целая она или срезана
        public Vector2Int? Wall;
        public bool IsWhenFull;

        // Прибор стоит за стеной с розеткой: пока она целая, шнура не видно
        public bool IsBehindWall;

        // Где рисунок, когда стена целая и когда срезана
        public Vector3 OnWall, InCell;
    }

    private class WireCell {
        // Чей это провод: по этой клетке решается, виден ли он
        public Vector2Int Source;
        public RectInt Area;
        public WireSides WhenFull, WhenCut;
        public bool IsOverhead;
    }

    private readonly WiresLensConfig _config;
    private readonly IFogOfWarService _fog;
    private readonly RectInt _map;
    private readonly GameObject _root;
    private readonly Tilemap _wires;
    private readonly List<WireTile> _tiles, _plainTiles, _overheadTiles;
    private readonly List<(Vector2Int wall, List<Renderer> drop)> _drops = new();
    private readonly Dictionary<Vector2Int, WireCell> _cells = new();
    private readonly List<Part> _parts = new();

    public WiresLens(WiresLensConfig config, IFogOfWarService fog, RectInt map, IEnumerable<HouseWires> houses, IEnumerable<PowerLine> street) {
        _config = config;
        _fog = fog;
        _map = map;
        _root = new GameObject("WiresLens");
        List<Sprite> plain = config.Wires.ToList();
        plain[(int)(WireSides.Up | WireSides.Down)] = config.PlainUp;
        plain[(int)(WireSides.Left | WireSides.Right)] = config.PlainRight;
        _tiles = config.Wires.Select(s => CreateTile(s, 1f)).ToList();
        _plainTiles = plain.Select(s => CreateTile(s, 1f)).ToList();
        _overheadTiles = plain.Select(s => CreateTile(s, OverheadAlpha)).ToList();
        AddDimming(map);
        _wires = CreateTilemap();
        foreach (HouseWires house in houses) {
            AddHouse(house);
        }

        foreach (PowerLine line in street) {
            AddStreetWire(line);
        }

        SetActive(false);
    }

    public bool IsActive => _root.activeSelf;

    public void SetActive(bool isActive) {
        _root.SetActive(isActive);
        if (isActive) {
            Refresh();
            return;
        }

        foreach (Renderer drop in _drops.SelectMany(d => d.drop)) {
            drop.forceRenderingOff = false;
        }
    }

    // Под целой крышей и в неразведанных комнатах провода не показываются
    public void Refresh() {
        List<Rect> roofs = _fog.OpaqueRoofs.ToList();
        Dictionary<RectInt, bool> covered = new();
        foreach ((Vector2Int cell, WireCell wire) in _cells) {
            WireSides sides = !IsShown(wire.Source, wire.Area) ? WireSides.None : _fog.IsWallFull(wire.Source) ? wire.WhenFull : wire.WhenCut;
            _wires.SetTile((Vector3Int)cell, GetTiles(cell, wire)[(int)sides]);
        }

        // К срезанному дому линза ведёт свой провод, прямо к значку счётчика
        foreach ((Vector2Int wall, List<Renderer> drop) in _drops) {
            bool isReplaced = !_fog.IsWallFull(wall);
            foreach (Renderer renderer in drop) {
                renderer.forceRenderingOff = isReplaced;
            }
        }

        foreach (Part part in _parts) {
            bool isRightWall = part.Wall == null || _fog.IsWallFull(part.Wall.Value) == part.IsWhenFull;
            bool isHidden = part.IsBehindWall && _fog.IsWallFull(part.Cell);
            part.Renderer.enabled = isRightWall && !isHidden && (part.IsStreet ? _fog.IsOpened(part.Cell) : IsShown(part.Cell, part.Area));
            part.Renderer.transform.position = _fog.IsWallFull(part.Cell) ? part.OnWall : part.InCell;
        }

        bool IsShown(Vector2Int cell, RectInt area) {
            if (!covered.TryGetValue(area, out bool isCovered)) {
                covered[area] = isCovered = roofs.Any(r => r.xMin <= area.center.x && r.xMax >= area.center.x && r.yMin <= area.yMax && r.yMax >= area.yMax);
            }

            return !isCovered && _fog.IsOpened(cell);
        }
    }

    // Скобы через клетку, иначе на длинной стене выходит линейка
    private List<WireTile> GetTiles(Vector2Int cell, WireCell wire) {
        return wire.IsOverhead ? _overheadTiles : (cell.x + cell.y) % 2 == 0 ? _tiles : _plainTiles;
    }

    private void AddHouse(HouseWires house) {
        if (house.Drop.Count > 0) {
            _drops.Add((house.Position + house.Plan.Points.Find(p => p.Type == WirePointType.Meter).Position, house.Drop));
        }

        foreach ((Vector2Int cell, WireSides sides) in house.Plan.Wires) {
            Join(cell + house.Position, cell + house.Position, house.Area, sides, true);
            _cells[cell + house.Position].IsOverhead = house.Plan.Overhead.Contains(cell);
        }

        foreach (WirePoint point in house.Plan.Points) {
            Vector2Int cell = house.Position + point.Position;
            AddRise(cell, house.Area, Mathf.RoundToInt(point.Height));
            AddIcon(point, cell, house.Area);
            if (point.Device != null) {
                Vector2 plug = GetPlug(point, house.Position);
                // Если прибор точно за розеткой, провисание не видно, и шнур выгнут вбок
                Vector2 bend = Mathf.Abs(plug.x - cell.x) < CordBend ? Vector2.right * CordBend : Vector2.down * 0.2f;
                PixelLine cord = new();
                cord.AddBent(cell, plug, bend, _config.DeviceCord, CordThickness);
                _parts.Add(new Part { Cell = cell, Area = house.Area, IsBehindWall = point.Device.Footprint.yMin > point.Position.y, Renderer = cord.Create("Cord", _root.transform, _config.Material, CordOrder) });
            }
        }
    }

    // Шнур приходит к ближнему боку прибора. У стола и тумбы под телевизором прибор посередине, у торшера — подставка
    private static Vector2 GetPlug(WirePoint point, Vector2Int house) {
        const int wide = 3;
        const float edge = 0.3f;
        RectInt device = point.Device.Footprint;
        if (device.width == 1) {
            return house + device.position;
        }

        float left = device.xMin - 0.5f, right = device.xMax - 0.5f;
        float x = device.width >= wide ? (left + right) / 2f : Mathf.Clamp(point.Position.x, left + edge, right - edge);
        return house + new Vector2(x, device.yMax - 0.5f);
    }

    private void AddIcon(WirePoint point, Vector2Int cell, RectInt area) {
        SpriteRenderer icon = new GameObject(point.Type.ToString()).AddComponent<SpriteRenderer>();
        icon.transform.SetParent(_root.transform, false);
        icon.sprite = GetSprite(point.Type);
        icon.sharedMaterial = _config.Material;
        icon.sortingOrder = PointOrder;
        Vector2 middle = Snap(cell - (Vector2)icon.sprite.bounds.center);
        // Щиток и счётчик — ровно там, где они висят. Со срезанной стеной они пропадают, и значок спускается в её клетку, к проводу.
        // Розетка всегда на проводе: настоящая висит чуть ниже, и конец кабеля остался бы открытым
        bool isItem = point.IsSeen && point.Type is (WirePointType.Panel or WirePointType.Meter);
        Vector2 onWall = isItem ? cell + Vector2.down * WallItemShift : middle + Vector2.up * Mathf.Round(point.Height);
        _parts.Add(new Part { Cell = cell, Area = area, Renderer = icon, OnWall = onWall, InCell = middle });
    }

    // Щиток висит на стене: провод к нему поднимается от пола
    private void AddRise(Vector2Int cell, RectInt area, int height) {
        for (int i = 0; i < height; i++) {
            Join(cell + Vector2Int.up * i, cell, area, WireSides.Up, false);
            Join(cell + Vector2Int.up * (i + 1), cell, area, WireSides.Down, false);
        }
    }

    private void Join(Vector2Int cell, Vector2Int source, RectInt area, WireSides sides, bool isAlways) {
        if (!_cells.TryGetValue(cell, out WireCell wire)) {
            _cells[cell] = wire = new WireCell { Source = source, Area = area };
        }

        wire.WhenFull |= sides;
        if (isAlways) {
            wire.WhenCut |= sides;
        }
    }

    private void AddStreetWire(PowerLine line) {
        WirePoint meter = line.IsUnderground ? null : line.House?.Plan.Wiring.Points.Find(p => p.Type == WirePointType.Meter);
        if (meter == null) {
            AddPieces(line, null, false);
            return;
        }

        // К целому дому провод приходит на крюк, оттуда вниз к счётчику. У срезанного крюка нет, и провод идёт прямо к значку
        Vector2Int wall = line.House.Position + meter.Position;
        AddPieces(line, wall, true);
        AddPieces(new PowerLine { From = line.From, To = wall, Sag = line.Sag, Part = line.Part }, wall, false);
        PixelLine down = new();
        down.Add(line.To, new Vector2(line.To.x, wall.y + (meter.IsSeen ? MeterTop : 0f)), 0f, _config.StreetWire, StreetThickness);
        _parts.Add(new Part { Cell = wall, Area = line.House.Area, Wall = wall, IsWhenFull = true, Renderer = down.Create("StreetWire", _root.transform, _config.Material, CordOrder) });
    }

    private void AddPieces(PowerLine line, Vector2Int? wall, bool isWhenFull) {
        int pieces = Mathf.CeilToInt(Vector2.Distance(line.From, line.To) * line.Part / StreetPiece);
        for (int i = 0; i < pieces; i++) {
            float start = line.Part * i / pieces, end = line.Part * (i + 1) / pieces;
            Vector2Int cell = Vector2Int.RoundToInt(line.GetPoint((start + end) / 2f));
            if (!_map.Contains(cell)) {
                continue;
            }

            PixelLine piece = new();
            piece.Add(line.From, line.To, line.Sag, _config.StreetWire, StreetThickness, start, end, line.IsUnderground ? Dash : 0);
            _parts.Add(new Part { Cell = cell, Wall = wall, IsWhenFull = isWhenFull, IsStreet = true, Renderer = piece.Create("StreetWire", _root.transform, _config.Material, CordOrder) });
        }
    }

    private static Vector2 Snap(Vector2 position) {
        const float pixels = 32f;
        return new Vector2(Mathf.Round(position.x * pixels), Mathf.Round(position.y * pixels)) / pixels;
    }

    private Sprite GetSprite(WirePointType type) {
        return type switch {
            WirePointType.Meter => _config.Meter,
            WirePointType.Panel => _config.Panel,
            WirePointType.Socket => _config.Socket,
            WirePointType.BigSocket => _config.BigSocket,
            WirePointType.Lamp => _config.Lamp,
            WirePointType.Riser => _config.Riser,
            _ => _config.Joint
        };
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

    private Tilemap CreateTilemap() {
        Grid grid = new GameObject("Wires").AddComponent<Grid>();
        grid.transform.SetParent(_root.transform, false);
        Tilemap tilemap = new GameObject("Tilemap", typeof(Tilemap), typeof(TilemapRenderer)).GetComponent<Tilemap>();
        tilemap.transform.SetParent(grid.transform, false);
        // Середина клетки — в целых координатах
        tilemap.tileAnchor = Vector3.zero;
        TilemapRenderer renderer = tilemap.GetComponent<TilemapRenderer>();
        renderer.sharedMaterial = _config.Material;
        renderer.sortingOrder = WireOrder;
        return tilemap;
    }

    private static WireTile CreateTile(Sprite sprite, float alpha) {
        WireTile tile = ScriptableObject.CreateInstance<WireTile>();
        tile.sprite = sprite;
        tile.color = new Color(1f, 1f, 1f, alpha);
        return tile;
    }
}
