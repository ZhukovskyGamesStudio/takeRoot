using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;
using LensTile = UnityEngine.Tilemaps.Tile;

// Линза того, что спрятано в стенах и под землёй: всё вокруг темнеет, от срезанных стен остаются силуэты, а провода или трубы
// видно поверх. Только там, где свои уже побывали. Этаж строится, когда в него впервые заглянули
public abstract class HouseLens {
    // Туман рисуется на тысячном слое, линза над ним
    protected const int DimmingOrder = 1010, WallOrder = 1011, StreetOrder = 1012, LineOrder = 1013, CordOrder = 1014, BoxOrder = 1015, PointOrder = 1016;

    // Линии стольких соседних рядов клеток на экране не смешиваются
    protected const int Layers = 8;

    // То, что идёт не в стене, а по потолку или под полом, бледнее
    protected const float HiddenAlpha = 0.45f;
    protected const int StreetThickness = 3;

    // Насколько у навесных предметов рисунок ниже середины клетки
    protected const float WallItemShift = 0.28f;

    protected static readonly WireSides[] AllSides = { WireSides.Up, WireSides.Right, WireSides.Down, WireSides.Left };

    // Высота дверного проёма
    private const int DoorHeight = 4;

    // Уличная линия открывается кусками такой длины, под землёй она штрихами
    private const float StreetPiece = 2f;
    private const int Dash = 14;
    private const int StreetSquare = 32;

    // Сколько можно обновлять за раз, остальное ждёт следующего
    private const double RefreshMilliseconds = 1.5;

    // Разведанное место не бывает уже трёх клеток: вместе с полом открываются стены вокруг него
    private const int ExploredStep = 3;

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

        // Цвет зависит от того, есть ли ток или вода и открыт ли кран
        public Func<Color> GetColor;
        private Color? _shown;

        public void Repaint() {
            if (GetColor == null) {
                return;
            }

            Color color = GetColor();
            if (color != _shown) {
                _shown = color;
                Paint(Renderer, color);
            }
        }
    }

    protected class LensCell {
        // Чей это провод или труба: по этой клетке решается, видно ли их
        public Vector2Int Source;
        public WireSides Sides;
        public TileBase Shown;
    }

    // Линии одного вида на этаже. Третье число клетки разделяет то, что идёт в разных стенах: на экране они перекрываются, но не соединены
    protected class CellLayer {
        public Tilemap Tilemap;
        public Func<Vector3Int, LensCell, TileBase> GetTile;
        public readonly Dictionary<Vector3Int, LensCell> Cells = new();
    }

    // Клетка силуэта: какая стена её закрывает, если смотреть спереди
    private class WallCell {
        public Vector2Int Source;
        public bool IsTop, IsShown;
    }

    // Один этаж одного дома
    protected class StoreyView : ILensView {
        private readonly HouseLens _lens;
        private readonly List<HouseStorey> _owners;
        private readonly Dictionary<Vector2Int, WallCell> _wallCells = new();
        private readonly List<CellLayer> _layers = new();
        private readonly List<Part> _parts = new();
        private Tilemap _walls;
        private GameObject _root;

        public RectInt Area => _owners[0].Area;
        public IReadOnlyList<HouseStorey> Owners => _owners;

        // Где уже нарисованы коробки: вторая вплотную к первой не нужна
        public readonly List<Vector2> Boxes = new();

        // Те из них, что стоят в пучке и вдвое меньше
        public readonly HashSet<Vector2> SmallBoxes = new();

        // owners — всё, что линза показывает на этом этаже: у каждой квартиры своё
        public StoreyView(HouseLens lens, List<HouseStorey> owners) {
            _lens = lens;
            _owners = owners;
        }

        public void Refresh() {
            if (_lens.IsCovered(Area) || _root == null && !_lens.IsExplored(Area)) {
                if (_root != null) {
                    _root.SetActive(false);
                }

                return;
            }

            if (_root == null) {
                Build();
            }

            _root.SetActive(true);
            foreach (CellLayer layer in _layers) {
                foreach ((Vector3Int position, LensCell cell) in layer.Cells) {
                    TileBase tile = _lens._fog.IsOpened(cell.Source) ? layer.GetTile(position, cell) : null;
                    if (tile != cell.Shown) {
                        cell.Shown = tile;
                        layer.Tilemap.SetTile(position, tile);
                    }
                }
            }

            // Срезанная стена стоит силуэтом, иначе линия на ней висит посреди комнаты
            foreach ((Vector2Int cell, WallCell wall) in _wallCells) {
                bool isShown = _lens._fog.IsOpened(wall.Source) && !_lens._fog.IsWallFull(wall.Source);
                if (isShown != wall.IsShown) {
                    wall.IsShown = isShown;
                    _walls.SetTile((Vector3Int)cell, !isShown ? null : wall.IsTop ? _lens._wallTop : _lens._wall);
                }
            }

            _lens.RefreshParts(_parts);
        }

        public CellLayer AddLayer(string name, int order, Vector2 shift, Func<Vector3Int, LensCell, TileBase> getTile) {
            CellLayer layer = new() { Tilemap = _lens.CreateTilemap(name, order, _root.transform, shift), GetTile = getTile };
            _layers.Add(layer);
            return layer;
        }

        public void AddLine(PixelLine line, string name, int order, Part part) {
            part.Renderer = line.Create(name, _root.transform, _lens._config.Material, order);
            _parts.Add(part);
        }

        public SpriteRenderer AddIcon(Sprite sprite, Vector2 position, Part part) {
            SpriteRenderer icon = _lens.CreateIcon(sprite, _root.transform);
            icon.transform.position = position;
            part.Renderer = icon;
            _parts.Add(part);
            return icon;
        }

        private void Build() {
            _root = new GameObject("Storey");
            _root.transform.SetParent(_lens._root.transform, false);
            _walls = _lens.CreateTilemap("Walls", WallOrder, _root.transform);
            AddWalls(_owners[0]);
            SetLanes(_owners);
            if (_lens.OuterLane > 1) {
                SpreadLanes(_owners, _lens.OuterLane, _lens.GetLaneCost);
            }

            // Общее раньше квартир: им придётся обходить его коробки
            foreach (HouseStorey owner in _owners.OrderBy(o => o.Flat != 0)) {
                _lens.AddStorey(this, owner);
            }
        }

        private void AddWalls(HouseStorey house) {
            HashSet<Vector2Int> walls = house.House.Walls, passages = house.House.Passages.SelectMany(p => p.Area.GetCells()).ToHashSet();
            foreach (Vector2Int cell in walls.Concat(passages).SelectMany(c => Enumerable.Range(0, WallsView.FULL_WALL_HEIGHT + 1).Select(i => c + Vector2Int.up * i)).Distinct()) {
                // Ближняя к зрителю стена закрывает дальние, а сквозь проём их видно
                for (int height = WallsView.FULL_WALL_HEIGHT; height >= 0; height--) {
                    Vector2Int source = cell + Vector2Int.down * height;
                    if (walls.Contains(source) || height >= DoorHeight && passages.Contains(source)) {
                        _wallCells[cell + house.Position] = new WallCell { Source = GetWall(source) + house.Position, IsTop = height == WallsView.FULL_WALL_HEIGHT };
                        break;
                    }
                }
            }

            // Стена над проёмом срезается вместе с той, что рядом
            Vector2Int GetWall(Vector2Int cell) {
                Vector2Int step = passages.Contains(cell + Vector2Int.up) || walls.Contains(cell + Vector2Int.up) ? Vector2Int.down : Vector2Int.left;
                while (passages.Contains(cell)) {
                    cell += step;
                }

                return cell;
            }
        }
    }

    // Провода на столбах в одном квадрате улицы
    private class StreetView : ILensView {
        private readonly HouseLens _lens;

        public readonly List<Part> Parts = new();
        public RectInt Area { get; }

        public StreetView(HouseLens lens, RectInt area) {
            _lens = lens;
            Area = area;
        }

        public void Refresh() => _lens.RefreshParts(Parts);
    }

    private readonly LensConfig _config;
    private readonly IFogOfWarService _fog;
    private readonly RectInt _map;
    private readonly GameObject _root;
    private readonly LensTile _wall, _wallTop;
    private readonly List<ILensView> _views = new();
    private readonly Dictionary<Vector2Int, StreetView> _streets = new();
    private readonly Dictionary<RectInt, bool> _covered = new();
    private readonly Stopwatch _watch = new();

    // Этажи, которые с включения линзы ещё не попадали на экран: строить их рано
    private readonly HashSet<ILensView> _waiting = new();
    private int _next;

    // Камера отдалена: дома закрыты крышами, видна только улица
    private bool _isFar;

    protected HouseLens(string name, LensConfig config, IFogOfWarService fog, RectInt map) {
        _config = config;
        _fog = fog;
        _map = map;
        _root = new GameObject(name);
        _root.SetActive(false);
        AddDimming(map);
        Sprite pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one / 2f, 1f, 0, SpriteMeshType.FullRect);
        _wall = CreateTile(pixel, config.Wall);
        _wallTop = CreateTile(pixel, config.WallTop);
    }

    public void SetActive(bool isActive) {
        _root.SetActive(isActive);
        if (isActive) {
            RefreshAll();
        }
    }

    public void SetFar(bool isFar) {
        if (isFar == _isFar) {
            return;
        }

        _isFar = isFar;
        if (_root.activeSelf) {
            RefreshAll();
        }
    }

    // Под целой крышей и в неразведанных комнатах ничего не показывается. Обновляется только то, что на экране, и сколько успеется: по кругу, с того места, где остановились
    public void Refresh() {
        _covered.Clear();
        _watch.Restart();
        RectInt screen = GetScreen();
        foreach (ILensView view in _waiting.Where(v => v.Area.Overlaps(screen)).ToList()) {
            view.Refresh();
            _waiting.Remove(view);
        }

        for (int i = 0; i < _views.Count && _watch.Elapsed.TotalMilliseconds < RefreshMilliseconds; i++) {
            _next = (_next + 1) % _views.Count;
            if (_views[_next].Area.Overlaps(screen)) {
                _views[_next].Refresh();
            }
        }
    }

    private void RefreshAll() {
        _covered.Clear();
        _waiting.Clear();
        RectInt screen = GetScreen();
        foreach (ILensView view in _views) {
            if (!view.Area.Overlaps(screen)) {
                _waiting.Add(view);
            } else {
                view.Refresh();
            }
        }
    }

    // Нарисовать то, что принадлежит одному хозяину на одном этаже
    protected abstract void AddStorey(StoreyView view, HouseStorey storey);

    protected void AddStoreys(IEnumerable<HouseStorey> storeys) {
        _views.AddRange(storeys.GroupBy(s => s.Position).Select(g => new StoreyView(this, g.ToList())));
    }

    // Подземные линии города с колодцами и камерами
    protected void AddNetworks(NetworksLensConfig config, DistrictUtilities utilities, params NetworkKind[] kinds) {
        if (utilities != null) {
            _views.AddRange(new StreetNetworks(config, utilities, kinds, _map, _root.transform, IsShown, () => _isFar).Views);
        }
    }

    protected void AddPieces(StreetLine line, Color color, Func<Color> getColor, bool? isUnderRoof = null, bool isInHouse = false) {
        int pieces = Mathf.CeilToInt(Vector2.Distance(line.From, line.To) * line.Part / StreetPiece);
        for (int i = 0; i < pieces; i++) {
            float start = line.Part * i / pieces, end = line.Part * (i + 1) / pieces;
            Vector2Int cell = Vector2Int.RoundToInt(line.GetPoint((start + end) / 2f));
            if (_map.Contains(cell)) {
                PixelLine piece = new();
                piece.Add(line.From, line.To, line.Sag, color, StreetThickness, start, end, line.IsUnderground ? Dash : 0);
                AddOnStreet(piece, new Part { Cell = cell, Area = line.House?.Area ?? default, IsUnderRoof = isUnderRoof, IsStreet = !isInHouse, GetColor = getColor });
            }
        }
    }

    protected void AddOnStreet(PixelLine line, Part part) {
        Vector2Int square = Vector2Int.FloorToInt((Vector2)part.Cell / StreetSquare);
        if (!_streets.TryGetValue(square, out StreetView street)) {
            _streets[square] = street = new StreetView(this, new RectInt(square * StreetSquare, Vector2Int.one * StreetSquare));
            _views.Add(street);
        }

        part.Renderer = line.Create("Street", _root.transform, _config.Material, StreetOrder);
        street.Parts.Add(part);
    }

    protected static Vector2Int GetStep(WireSides side) {
        return side switch { WireSides.Up => Vector2Int.up, WireSides.Right => Vector2Int.right, WireSides.Down => Vector2Int.down, _ => Vector2Int.left };
    }

    // Клетка на экране: высота над полом поднимает её вверх
    protected static Vector3Int GetScreenCell(Vector2Int source, int height) => new(source.x, source.y + height, source.y % Layers);

    // Клетки линии от начала до щита или крана, вместе с ним
    protected static HashSet<Vector2Int> GetCellsBefore(Dictionary<Vector2Int, WireSides> line, Vector2Int start, Vector2Int end) {
        HashSet<Vector2Int> cells = new();
        Queue<Vector2Int> queue = new();
        if (line.ContainsKey(start)) {
            cells.Add(start);
            queue.Enqueue(start);
        }

        while (queue.Count > 0) {
            Vector2Int cell = queue.Dequeue();
            if (cell == end) {
                continue;
            }

            foreach (WireSides side in AllSides) {
                Vector2Int next = cell + GetStep(side);
                if ((line[cell] & side) != 0 && line.ContainsKey(next) && cells.Add(next)) {
                    queue.Enqueue(next);
                }
            }
        }

        return cells;
    }

    // Путь по линии от одной клетки до другой, вместе с ними. Пустой, если они не соединены
    protected static List<Vector2Int> GetWay(Dictionary<Vector2Int, WireSides> line, Vector2Int start, Vector2Int end) {
        Dictionary<Vector2Int, Vector2Int> previous = new();
        Queue<Vector2Int> queue = new();
        if (line.ContainsKey(end)) {
            previous[end] = end;
            queue.Enqueue(end);
        }

        while (queue.Count > 0 && !previous.ContainsKey(start)) {
            Vector2Int cell = queue.Dequeue();
            foreach (WireSides side in AllSides.Where(s => (line[cell] & s) != 0)) {
                Vector2Int next = cell + GetStep(side);
                if (line.ContainsKey(next) && previous.TryAdd(next, cell)) {
                    queue.Enqueue(next);
                }
            }
        }

        List<Vector2Int> way = new();
        if (previous.ContainsKey(start)) {
            way.Add(start);
            while (way[^1] != end) {
                way.Add(previous[way[^1]]);
            }
        }

        return way;
    }

    // Линии соседних квартир в общей стене лежат рядом, а не друг на друге: по середине общие, по сторонам от них соседи, каждый со своей стороны.
    // Дорожек для квартир две, поэтому на одной оказываются те, кому делить почти нечего. У отдельного дома и подъезда сдвига нет
    private static void SetLanes(List<HouseStorey> owners) {
        const int rounds = 3;
        const float sameLane = 3f, crossing = 10f;
        List<HashSet<Vector2Int>> cells = owners.Select(o => o.Cells.ToHashSet()).ToList();
        List<Vector2> middles = owners.Select(o => o.Middle).ToList();
        for (int round = 0; round < rounds; round++) {
            for (int i = 0; i < owners.Count; i++) {
                if (owners[i].Flat == 0) {
                    continue;
                }

                // Насколько дорожка справа и сверху хуже той, что слева и снизу
                float cost = 0f;
                bool hasShared = false;
                for (int j = 0; j < owners.Count; j++) {
                    if (i != j && (owners[j].Flat == 0 || owners[j].Lane != 0)) {
                        cost += crossing * (CountCrossings(owners[i], owners[j], 1 - owners[j].Lane) - CountCrossings(owners[i], owners[j], -1 - owners[j].Lane));
                    }

                    int shared = i == j || owners[j].Flat == 0 ? 0 : cells[i].Count(cells[j].Contains);
                    if (shared == 0) {
                        continue;
                    }

                    hasShared = true;
                    Vector2 way = middles[i] - middles[j];
                    cost += shared * (owners[j].Lane * sameLane - Mathf.Sign(Mathf.Abs(way.x) > Mathf.Abs(way.y) ? way.x : way.y));
                }

                bool isWithCommon = Enumerable.Range(0, owners.Count).Any(j => owners[j].Flat == 0 && cells[i].Overlaps(cells[j]));
                owners[i].Lane = !hasShared && !isWithCommon ? 0 : cost < 0f || cost == 0f && i % 2 != 0 ? 1 : -1;
            }
        }
    }

    // Самая дальняя от середины стены дорожка
    protected virtual int OuterLane => 1;

    // Чем эта дорожка плоха самому хозяину, помимо соседей
    protected virtual float GetLaneCost(HouseStorey storey, List<HouseStorey> others, int lane) => 0f;

    // Две квартиры на одной дорожке одной стены читаются одним кабелем. Одна из них уходит на дорожку дальше от середины
    private static void SpreadLanes(List<HouseStorey> owners, int outer, Func<HouseStorey, List<HouseStorey>, int, float> getOwnCost) {
        const int rounds = 4, few = 6;
        const float same = 100f, crossing = 10f, far = 3f;
        List<HouseStorey> flats = owners.Where(o => o.Flat != 0 && o.Lane != 0).ToList();
        int[] lanes = Enumerable.Range(-outer, 2 * outer + 1).Where(l => l != 0).ToArray();
        Dictionary<HouseStorey, List<HouseStorey>> near = flats.ToDictionary(f => f, f => owners.Where(o => o != f && (o.Flat == 0 || o.Lane != 0) && f.Cells.Any(c => o.GetSides(c) != WireSides.None)).ToList());
        HashSet<HouseStorey> done = new();
        foreach (HouseStorey first in flats) {
            if (!done.Add(first)) {
                continue;
            }

            // Соседи по стенам, прямые и через других: их дорожки зависят друг от друга
            List<HouseStorey> group = new() { first };
            for (int i = 0; i < group.Count; i++) {
                group.AddRange(near[group[i]].Where(o => o.Flat != 0 && done.Add(o)));
            }

            if (group.Count <= few) {
                PickBest(group);
            } else {
                PickInTurn(group);
            }
        }

        // Перебор всех раскладок: по одной дорожки застревают на неудачной
        void PickBest(List<HouseStorey> group) {
            int count = group.Count, size = lanes.Length;
            float[,] own = new float[count, size];
            float[,,,] pairs = new float[count, count, size, size];
            for (int i = 0; i < count; i++) {
                for (int l = 0; l < size; l++) {
                    own[i, l] = getOwnCost(group[i], near[group[i]], lanes[l]) + far * (Mathf.Abs(lanes[l]) - 1) + (Math.Sign(lanes[l]) != Math.Sign(group[i].Lane) ? 1f : 0f) + near[group[i]].Where(o => o.Flat == 0).Sum(o => GetPairCost(group[i], lanes[l], o, o.Lane));
                    for (int j = 0; j < i; j++) {
                        for (int k = 0; k < size && near[group[i]].Contains(group[j]); k++) {
                            pairs[i, j, l, k] = GetPairCost(group[i], lanes[l], group[j], lanes[k]);
                        }
                    }
                }
            }

            int[] picked = new int[count], best = null;
            float bestCost = float.MaxValue;
            Pick(0, 0f);
            for (int i = 0; i < count; i++) {
                group[i].Lane = lanes[best[i]];
            }

            void Pick(int index, float cost) {
                if (cost >= bestCost) {
                    return;
                }

                if (index == count) {
                    (best, bestCost) = ((int[])picked.Clone(), cost);
                    return;
                }

                for (int l = 0; l < size; l++) {
                    picked[index] = l;
                    float next = cost + own[index, l];
                    for (int j = 0; j < index; j++) {
                        next += pairs[index, j, l, picked[j]];
                    }

                    Pick(index + 1, next);
                }
            }
        }

        void PickInTurn(List<HouseStorey> group) {
            for (int round = 0; round < rounds; round++) {
                bool isChanged = false;
                foreach (HouseStorey flat in group) {
                    int best = lanes.OrderBy(l => getOwnCost(flat, near[flat], l) + far * (Mathf.Abs(l) - 1) + (Math.Sign(l) != Math.Sign(flat.Lane) ? 1f : 0f) + near[flat].Sum(o => GetPairCost(flat, l, o, o.Lane))).ThenBy(l => l != flat.Lane).First();
                    isChanged |= best != flat.Lane;
                    flat.Lane = best;
                }

                if (!isChanged) {
                    return;
                }
            }
        }

        float GetPairCost(HouseStorey flat, int lane, HouseStorey other, int otherLane) => lane == otherLane ? same * flat.Cells.Count(c => other.GetSides(c) != WireSides.None) : crossing * CountCrossings(flat, other, lane - otherLane);
    }

    // Сколько раз одна линия на повороте перешла бы через другую, если она на gap дорожек дальше. Две косые линии вплотную читаются как соединение
    private static int CountCrossings(HouseStorey owner, HouseStorey other, int gap) {
        int aside = Math.Sign(gap);
        return aside == 0 ? 0 : owner.Cells.Count(c => IsCrossing(owner.GetSides(c), other.GetSides(c), aside) || IsCrossing(other.GetSides(c), owner.GetSides(c), -aside));

        // Первая сворачивает поперёк второй в сторону от своей дорожки
        static bool IsCrossing(WireSides turn, WireSides straight, int side) {
            const WireSides vertical = WireSides.Up | WireSides.Down, horizontal = WireSides.Left | WireSides.Right, positive = WireSides.Up | WireSides.Right;
            WireSides away = straight == vertical ? turn & horizontal : straight == horizontal ? turn & vertical : WireSides.None;
            bool isCorner = away is WireSides.Up or WireSides.Down or WireSides.Left or WireSides.Right && (turn & ~away) is WireSides.Up or WireSides.Down or WireSides.Left or WireSides.Right;
            return isCorner && (away & positive) != 0 != side > 0;
        }
    }

    protected static float GetLaneShift(HouseStorey storey, int pixels) => storey.Lane * pixels / 32f;

    protected static Vector2 Snap(Vector2 position) {
        const float pixels = 32f;
        return new Vector2(Mathf.Round(position.x * pixels), Mathf.Round(position.y * pixels)) / pixels;
    }

    protected static LensTile CreateTile(Sprite sprite, Color color) {
        LensTile tile = ScriptableObject.CreateInstance<LensTile>();
        tile.sprite = sprite;
        tile.color = color;
        return tile;
    }

    protected static List<LensTile> CreateTiles(IEnumerable<Sprite> sprites, Color color, float alpha = 1f) {
        color.a *= alpha;
        return sprites.Select(s => CreateTile(s, color)).ToList();
    }

    // Кусок рисунка от столбца from до столбца to, на том же месте клетки: там, где труба прерывается прибором
    protected static LensTile CreateCut(LensTile tile, int from, int to) {
        Rect rect = tile.sprite.rect;
        float center = rect.width / 2f;
        Rect part = new(rect.x + from, rect.y, to - from, rect.height);
        Vector2 pivot = new((center - from) / part.width, 0.5f);
        return CreateTile(Sprite.Create(tile.sprite.texture, part, pivot, tile.sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect), tile.color);
    }

    // То же по высоте: от строки from до строки to
    protected static LensTile CreateCutUp(LensTile tile, int from, int to) {
        Rect rect = tile.sprite.rect;
        Rect part = new(rect.x, rect.y + from, rect.width, to - from);
        Vector2 pivot = new(0.5f, (rect.height / 2f - from) / part.height);
        return CreateTile(Sprite.Create(tile.sprite.texture, part, pivot, tile.sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect), tile.color);
    }

    // Кольцо там, где отвесная труба уходит под пол. Если у пола она поворачивает, хватает её же колена
    protected static void AddCollar(StoreyView view, HouseStorey house, Sprite collar, Vector2 end, Vector2Int cell, Func<Color> getColor) {
        view.AddIcon(collar, end, new Part { Cell = cell, Area = house.Area, GetColor = getColor });
    }

    // Трубы под полом мимо сетки клеток. above проходят над ними. Видно их вместе с прибором, к которому они приходят
    protected static void AddFloorPipes(StoreyView view, HouseStorey house, IEnumerable<FloorPipe> pipes, IEnumerable<FloorPipe> above, Func<Color> getColor) {
        List<FloorPipe> all = pipes.ToList();
        if (all.Count == 0) {
            return;
        }

        FloorPipeLines lines = new(all, house.Position);
        lines.CutUnder(new FloorPipeLines(above, house.Position));
        FloorPipe first = all.Find(p => p.Start == FloorPipeEnd.Flange || p.End == FloorPipeEnd.Flange) ?? all[0];
        Vector2Int cell = house.Position + Vector2Int.RoundToInt(first.End == FloorPipeEnd.Flange ? first.Way[^1] : first.Way[0]);
        foreach ((PixelLine line, Color tone) in lines.Create()) {
            view.AddLine(line, "FloorPipes", LineOrder, new Part { Cell = cell, Area = house.Area, GetColor = () => getColor() * tone });
        }
    }

    // Открытые трубы подвала и стрелки на них: вверх на первый этаж, с улицы и на улицу. runs — трубы одного цвета, isTinted — красить ли стрелку в него
    protected static void AddBasementPipes(StoreyView view, HouseStorey house, Sprite arrow, bool isTinted, params (Func<BasementPipe, bool> IsOwn, Func<Color> GetColor)[] runs) {
        BasementPipeLines lines = new(house.House);
        List<List<BasementPipe>> pipes = runs.Select(r => house.House.Pipes.Where(r.IsOwn).ToList()).ToList();
        for (int i = 0; i < runs.Length; i++) {
            pipes[i].ForEach(p => lines.Add(p, i));
        }

        foreach (BasementPipeLines.Part part in lines.Create(house.Position)) {
            Func<Color> getColor = runs[part.Run].GetColor;
            Color tone = part.Tone;
            tone.a *= part.IsBuried ? HiddenAlpha : 1f;
            view.AddLine(part.Line, "BasementPipes", part.IsBuried ? StreetOrder : LineOrder, new Part { Cell = part.Cell, Area = house.Area, GetColor = () => getColor() * tone });
        }

        for (int i = 0; i < runs.Length; i++) {
            foreach (BasementPipe pipe in pipes[i]) {
                AddArrow(pipe, pipe.Start, pipe.Way[0], pipe.Way[1], runs[i].GetColor);
                AddArrow(pipe, pipe.End, pipe.Way[^1], pipe.Way[^2], runs[i].GetColor);
            }
        }

        void AddArrow(BasementPipe pipe, PipeEnd end, Vector3 point, Vector3 next, Func<Color> getColor) {
            // Там, где кончился подвал, труба идёт дальше в земле
            bool isCut = house.House.Pipes.Any(p => p != pipe && p.Kind == pipe.Kind && (p.Way[0] == point || p.Way[^1] == point));
            if (end != PipeEnd.Ceiling && (end != PipeEnd.Wall || isCut)) {
                return;
            }

            const float right = 90f;
            Vector2 way = end == PipeEnd.Ceiling ? Vector2.up : pipe.Kind.IsDrain() ? point - next : next - point;
            Vector2Int cell = house.Position + new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.y));
            SpriteRenderer icon = view.AddIcon(arrow, house.Position + new Vector2(point.x, point.y + point.z), new Part { Cell = cell, Area = house.Area, GetColor = isTinted ? getColor : () => Color.white });
            icon.transform.rotation = Quaternion.Euler(0f, 0f, way.x > 0f ? -right : way.x < 0f ? right : way.y < 0f ? 2f * right : 0f);
        }
    }

    // Крепление с середины прямого куска трубы
    protected static Sprite CreateCollar(List<Sprite> lines) {
        const int below = 4, above = 4;
        Sprite pipe = lines[(int)(WireSides.Up | WireSides.Down)];
        int middle = Mathf.RoundToInt(pipe.rect.height / 2f);
        return CreateCutUp(CreateTile(pipe, Color.white), middle - below, middle + above).sprite;
    }

    // Те же рисунки, но прямые куски без креплений
    protected static List<Sprite> GetPlain(List<Sprite> sprites, Sprite up, Sprite right) {
        List<Sprite> plain = sprites.ToList();
        plain[(int)(WireSides.Up | WireSides.Down)] = up;
        plain[(int)(WireSides.Left | WireSides.Right)] = right;
        return plain;
    }

    // С запасом: стены выше своих клеток, а камера успевает сдвинуться
    private static RectInt GetScreen() {
        const int margin = 12;
        Camera camera = Camera.main;
        Vector2 half = new Vector2(camera!.orthographicSize * camera.aspect, camera.orthographicSize) + Vector2.one * margin;
        return new RectInt(Vector2Int.FloorToInt((Vector2)camera.transform.position - half), Vector2Int.CeilToInt(half * 2f));
    }

    private bool IsShown(Vector2Int cell, RectInt? house) => (house == null || !IsCovered(house.Value)) && _fog.IsOpened(cell);

    private bool IsCovered(RectInt area) {
        if (!_covered.TryGetValue(area, out bool isCovered)) {
            _covered[area] = isCovered = _fog.OpaqueRoofs.Any(r => r.xMin <= area.center.x && r.xMax >= area.center.x && r.yMin <= area.yMax && r.yMax >= area.yMax);
        }

        return isCovered;
    }

    private bool IsExplored(RectInt area) {
        for (int x = area.xMin; x < area.xMax; x += ExploredStep) {
            for (int y = area.yMin; y < area.yMax; y += ExploredStep) {
                if (_fog.IsOpened(new Vector2Int(x, y))) {
                    return true;
                }
            }
        }

        return false;
    }

    private void RefreshParts(List<Part> parts) {
        foreach (Part part in parts) {
            bool isRightRoof = part.IsUnderRoof == null || IsCovered(part.Area) == part.IsUnderRoof;
            bool isHidden = part.IsBehindWall && _fog.IsWallFull(part.Cell);
            bool isShown = isRightRoof && !isHidden && IsShown(part.Cell, part.IsStreet ? null : part.Area);
            part.Renderer.enabled = isShown;
            if (isShown) {
                part.Repaint();
            }
        }
    }

    private SpriteRenderer CreateIcon(Sprite sprite, Transform parent) {
        SpriteRenderer icon = new GameObject(sprite.name).AddComponent<SpriteRenderer>();
        icon.transform.SetParent(parent, false);
        icon.sprite = sprite;
        icon.sharedMaterial = _config.Material;
        icon.sortingOrder = PointOrder;
        return icon;
    }

    private void AddDimming(RectInt map) {
        // За краем карты трава продолжается, без затемнения она самое яркое пятно на экране
        const int beyond = 80;
        map = new RectInt(map.xMin - beyond, map.yMin - beyond, map.width + 2 * beyond, map.height + 2 * beyond);
        SpriteRenderer dimming = new GameObject("Dimming").AddComponent<SpriteRenderer>();
        dimming.transform.SetParent(_root.transform, false);
        dimming.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
        dimming.sharedMaterial = _config.Material;
        dimming.color = _config.Dimming;
        dimming.sortingOrder = DimmingOrder;
        dimming.transform.position = new Vector3(map.xMin - 0.5f, map.yMin - 0.5f);
        dimming.transform.localScale = new Vector3(map.width, map.height, 1f);
    }

    private Tilemap CreateTilemap(string name, int order, Transform parent, Vector2 shift = default) {
        Grid grid = new GameObject(name).AddComponent<Grid>();
        grid.transform.SetParent(parent, false);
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
    private static void Paint(Renderer renderer, Color color) {
        if (renderer is SpriteRenderer sprite) {
            sprite.color = color;
        } else {
            Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            mesh.SetColors(Enumerable.Repeat(color, mesh.vertexCount).ToList());
        }
    }
}
