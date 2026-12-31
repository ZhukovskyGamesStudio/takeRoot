using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using PipeTile = UnityEngine.Tilemaps.Tile;

// Линза воды: сухие трубы темнее, перекрытые краны жёлтые. Холодная и горячая трубы внутри стен, краны, котёл, стояки и водопровод под улицей
public class PipesLens : HouseLens {
    private const int HoseThickness = 2;

    // Ближе этого кран и так у самого смесителя
    private const float MinHose = 0.45f;

    // Холодный кран ниже горячего: иначе один шланг прячется под чужим краном
    private const float ColdTapDrop = 6f / 32f;
    private const float HoseBend = 0.12f;
    private const int LaneShift = 9;

    // Счётчик на колене садится на прямой кусок перед ним
    private const float MeterDrop = 22f / 32f;

    // Тёмная труба теряется на полу раньше яркой
    private const float DryHiddenAlpha = 0.75f;

    // Концы двух шлангов у смесителя не сливаются
    private static readonly Vector2 HoseEnd = new(2f / 32f, -2f / 32f);

    // Трубы рядом: горячая выше холодной, а где они идут вверх, левее
    private static readonly Vector2 ColdShift = new(4f / 32f, -4f / 32f);

    // Холодная или горячая
    private class Pipes {
        public bool IsHot;
        public Vector2 Shift;
        public Color Color, DryColor;
        public PipeTiles Full, Dry;
    }

    private class PipeTiles {
        public List<PipeTile> Clamped, Plain, UnderFloor;

        // Верхняя и правая половины прямого куска: ими закрыты щели между сдвинутыми клетками
        public PipeTile GapUp, GapRight, GapUpUnder, GapRightUnder;
    }

    private class PipeCell : LensCell {
        // Труба от стояка до крана квартиры: этот кран её не осушает
        public bool IsUnderFloor, IsBeforeMain, IsGap;
    }

    private readonly PipesLensConfig _config;
    private readonly Pipes _cold, _hot;
    private readonly Sprite _collar;
    private readonly Dictionary<HousePipes, WallLanes> _lanes = new();

    public PipesLens(PipesLensConfig config, NetworksLensConfig networks, IFogOfWarService fog, RectInt map, IEnumerable<HousePipes> houses, IEnumerable<StreetLine> street, DistrictUtilities utilities) : base("PipesLens", config, fog, map) {
        _config = config;
        _collar = CreateCollar(config.Pipes);
        _cold = CreatePipes(false, ColdShift, config.Cold);
        _hot = CreatePipes(true, -ColdShift, config.Hot);
        AddStoreys(houses);
        AddNetworks(networks, utilities, NetworkKind.ColdWater, NetworkKind.HotWater);
        foreach (StreetLine line in street) {
            // Кусок под самим домом видно вместе с комнатами, а не с улицей
            bool isInHouse = line.House != null && line.House.Area.Contains(Vector2Int.RoundToInt(line.To));
            StreetLine shifted = new() { From = line.From + ColdShift, To = line.To + ColdShift, Part = line.Part, House = line.House, IsUnderground = line.IsUnderground };
            AddPieces(shifted, config.Street, null, null, isInHouse);
        }
    }

    protected override void AddStorey(StoreyView view, HouseStorey storey) {
        HousePipes house = (HousePipes)storey;
        if (house.House.IsBasement && house.Flat == 0) {
            AddBasementPipes(view, house, _config.Riser, true, (p => p.Kind == NetworkKind.ColdWater, () => HasWater(_cold, house, true) ? _cold.Color : _cold.DryColor), (p => p.Kind == NetworkKind.HotWater, () => HasWater(_hot, house, true) ? _hot.Color : _hot.DryColor));
        }

        AddPipes(view, house, _cold);
        AddPipes(view, house, _hot);
        foreach (PipePoint point in house.Plan.Points) {
            Vector2Int cell = house.Position + point.Position;
            switch (point.Type) {
                case PipePointType.Boiler:
                    AddIcon(view, house, _config.Boiler, cell + Vector2.down * WallItemShift, cell, () => GetValveColor(house.Water.Boiler, Color.white));
                    break;
                case PipePointType.Meter:
                    AddMeter(view, house, cell, GetShift(view, house, point.Position), house.Plan.Cold.GetValueOrDefault(point.Position));
                    break;
            }
        }
    }

    private void AddPipes(StoreyView view, HousePipes house, Pipes pipes) {
        Dictionary<Vector2Int, WireSides> runs = pipes.IsHot ? house.Plan.Hot : house.Plan.Cold;
        // Горячая рисуется поверх холодной: у подъёма одна обходит другую
        int order = pipes.IsHot ? CordOrder : LineOrder;
        if (house.HasUnder) {
            AddUnder(view, house, pipes);
            NetworkKind kind = pipes.IsHot ? NetworkKind.HotWater : NetworkKind.ColdWater;
            AddFloorPipes(view, house, house.House.FloorPipes.Where(p => p.Kind == kind), house.House.FloorPipes.Where(p => !pipes.IsHot && p.Kind == NetworkKind.HotWater), () => {
                bool hasWater = HasWater(pipes, house, true);
                Color color = hasWater ? pipes.Color : pipes.DryColor;
                color.a *= hasWater ? HiddenAlpha : DryHiddenAlpha;
                return color;
            });
        }

        Dictionary<Vector2, CellLayer> layers = new(), upright = new(), lying = new();
        HashSet<Vector2Int> beforeMain = GetCellsBeforeMain(house, runs);
        foreach ((Vector2Int cell, WireSides sides) in runs) {
            Vector2 shift = GetShift(view, house, cell);
            AddPipe(layers, shift, cell, sides);
            // Соседние клетки сдвинуты по-разному, и между ними щель: её закрывает ещё один прямой кусок
            if ((sides & WireSides.Up) != 0 && GetShift(view, house, cell + Vector2Int.up) is var above && above.y > shift.y) {
                AddPipe(upright, new Vector2(shift.x, above.y), cell, WireSides.Up).IsGap = true;
            }

            if ((sides & WireSides.Right) != 0 && GetShift(view, house, cell + Vector2Int.right) is var next && next.x > shift.x) {
                AddPipe(lying, new Vector2(next.x, shift.y), cell, WireSides.Right).IsGap = true;
            }
        }

        foreach (PipePoint point in house.Plan.Points.Where(p => (pipes.IsHot ? p.HasHot : p.HasCold) && runs.ContainsKey(p.Position))) {
            Vector2 shift = GetShift(view, house, point.Position);
            AddPoint(view, GetLayer(layers, shift), house, point, pipes, shift);
        }

        PipeCell AddPipe(Dictionary<Vector2, CellLayer> to, Vector2 shift, Vector2Int cell, WireSides sides) {
            PipeCell pipe = Join(GetLayer(to, shift), house, cell, 0, sides);
            pipe.IsUnderFloor = house.House.IsPassage(cell);
            pipe.IsBeforeMain = beforeMain.Contains(cell);
            return pipe;
        }

        CellLayer GetLayer(Dictionary<Vector2, CellLayer> from, Vector2 shift) {
            if (!from.TryGetValue(shift, out CellLayer layer)) {
                from[shift] = layer = view.AddLayer(pipes.IsHot ? "Hot" : "Cold", order, pipes.Shift + shift, (position, cell) => GetTile(pipes, house, position, (PipeCell)cell));
            }

            return layer;
        }
    }

    // Где в клетке лежат трубы этой квартиры: у стены с соседями каждая со своей стороны
    private Vector2 GetShift(StoreyView view, HousePipes house, Vector2Int cell) {
        if (house.Flat == 0) {
            return Vector2.zero;
        }

        if (!_lanes.TryGetValue(house, out WallLanes lanes)) {
            Dictionary<Vector2Int, WireSides> lines = house.Plan.Cold.ToDictionary(l => l.Key, l => l.Value | house.Plan.Hot.GetValueOrDefault(l.Key));
            foreach ((Vector2Int hot, WireSides sides) in house.Plan.Hot) {
                lines.TryAdd(hot, sides);
            }

            _lanes[house] = lanes = new WallLanes(house, lines, view.Owners.Where(o => o != house && o.Flat != 0).SelectMany(o => o.Cells).ToHashSet());
        }

        return (Vector2)lanes.Get(cell) * (LaneShift / 32f);
    }

    private static Dictionary<Vector2Int, WireSides> GetUnder(HousePipes house, bool isHot) => isHot ? house.House.Plumbing.HotUnder : house.House.Plumbing.ColdUnder;

    // Общая труба под полом идёт посередине, а подводка от неё к стояку квартиры сдвинута вместе с ним, иначе красная ложится на синюю
    private void AddUnder(StoreyView view, HousePipes house, Pipes pipes) {
        Dictionary<Vector2Int, WireSides> lines = GetUnder(house, pipes.IsHot).ToDictionary(l => l.Key, l => l.Value);
        Dictionary<float, CellLayer> shifted = new();
        foreach (HousePipes owner in view.Owners.Cast<HousePipes>()) {
            foreach (PipePoint riser in owner.Plan.Points.Where(p => p.Type == PipePointType.Riser)) {
                float shift = GetShift(view, owner, riser.Position).x;
                if (shift == 0f || !lines.TryGetValue(riser.Position, out WireSides way) || way is not (WireSides.Up or WireSides.Down)) {
                    continue;
                }

                if (!shifted.TryGetValue(shift, out CellLayer branches)) {
                    shifted[shift] = branches = AddLayer(new Vector2(shift, 0f));
                }

                WireSides back = way == WireSides.Up ? WireSides.Down : WireSides.Up;
                // Под стояком труба доходит до его низа, где бы он ни был. А если она уходит вверх по экрану, стояк её здесь закрывает
                if (way == WireSides.Down || riser.Height == 0) {
                    Join(branches, house, riser.Position, 0, way | WireSides.Up);
                }

                lines.Remove(riser.Position);
                Vector2Int cell = riser.Position + GetStep(way);
                while (lines.TryGetValue(cell, out WireSides sides) && sides == (WireSides.Up | WireSides.Down)) {
                    Join(branches, house, cell, 0, sides);
                    lines.Remove(cell);
                    cell += GetStep(way);
                }

                if (lines.ContainsKey(cell)) {
                    lines[cell] &= ~back;
                    Join(branches, house, cell, 0, back);
                }
            }
        }

        CellLayer trunk = AddLayer(Vector2.zero);
        foreach ((Vector2Int cell, WireSides sides) in lines) {
            Join(trunk, house, cell, 0, sides);
        }

        CellLayer AddLayer(Vector2 shift) => view.AddLayer("Under", StreetOrder, pipes.Shift + shift, (_, cell) => (HasWater(pipes, house, true) ? pipes.Full : pipes.Dry).UnderFloor[(int)cell.Sides]);
    }

    // У квартиры от стояка до счётчика. В частном доме счётчик у самого ввода
    private static HashSet<Vector2Int> GetCellsBeforeMain(HousePipes house, Dictionary<Vector2Int, WireSides> runs) {
        PipePoint riser = house.Plan.Points.Find(p => p.Type == PipePointType.Riser), meter = house.Plan.Points.Find(p => p.Type == PipePointType.Meter);
        if (house.Flat == 0 || riser == null) {
            return new HashSet<Vector2Int>();
        }

        HashSet<Vector2Int> cells = GetCellsBefore(runs, riser.Position, meter?.Position ?? riser.Position);
        if (meter != null) {
            cells.Remove(meter.Position);
        }

        return cells;
    }

    // Крепления через клетку, как у проводов
    private static PipeTile GetTile(Pipes pipes, HousePipes house, Vector3Int cell, PipeCell pipe) {
        PipeTiles set = GetSet(pipes, house, pipe);
        if (pipe.IsGap) {
            return pipe.Sides == WireSides.Up ? pipe.IsUnderFloor ? set.GapUpUnder : set.GapUp : pipe.IsUnderFloor ? set.GapRightUnder : set.GapRight;
        }

        List<PipeTile> tiles = pipe.IsUnderFloor ? set.UnderFloor : (cell.x + cell.y) % 2 == 0 ? set.Clamped : set.Plain;
        return tiles[(int)pipe.Sides];
    }

    private static PipeTiles GetSet(Pipes pipes, HousePipes house, PipeCell pipe) => HasWater(pipes, house, pipe.IsBeforeMain) ? pipes.Full : pipes.Dry;

    private static bool HasWater(Pipes pipes, HousePipes house, bool isBeforeMain) {
        if (isBeforeMain) {
            return pipes.IsHot ? house.Water.HasHotBeforeMain : house.Water.HasColdBeforeMain;
        }

        return pipes.IsHot ? house.Water.HasHot : house.Water.HasCold;
    }

    // Подъём от магистрали у пола к крану, котлу или потолку
    private void AddPoint(StoreyView view, CellLayer layer, HousePipes house, PipePoint point, Pipes pipes, Vector2 shift) {
        // Стояк идёт мимо крана квартиры
        bool isRiser = point.Type == PipePointType.Riser, isBeforeMain = isRiser && house.Flat != 0;
        for (int i = 0; i < point.Height; i++) {
            Join(layer, house, point.Position, i, WireSides.Up).IsBeforeMain |= isBeforeMain;
            Join(layer, house, point.Position, i + 1, WireSides.Down).IsBeforeMain |= isBeforeMain;
        }

        Vector2Int cell = house.Position + point.Position;
        Vector2 end = cell + Vector2.up * point.Height + pipes.Shift + shift;
        if (isRiser) {
            // Стояк снизу доходит до потолка, на верхнем этаже он уходит в пол
            AddIcon(view, house, _config.Riser, end, cell, () => HasWater(pipes, house, isBeforeMain) ? pipes.Color : pipes.DryColor).flipY = point.Height == 0;
            bool isTurning = ((pipes.IsHot ? house.Plan.Hot : house.Plan.Cold)[point.Position] & ~WireSides.Up) != WireSides.None;
            if (point.Height > 0 && BasementNetworksPlanner.HasMains(house.House)) {
                // Труба приходит снизу, из подвала
                AddIcon(view, house, _config.Riser, end + Vector2.down * point.Height, cell, () => HasWater(pipes, house, isBeforeMain) ? pipes.Color : pipes.DryColor).flipY = true;
            } else if (point.Height > 0 && !isTurning && GetUnder(house, pipes.IsHot).ContainsKey(point.Position)) {
                AddCollar(view, house, _collar, end + Vector2.down * point.Height, cell, () => HasWater(pipes, house, isBeforeMain) ? pipes.Color : pipes.DryColor);
            }
        } else if (point.Type == PipePointType.Tap) {
            AddTap(view, house, point, pipes, end);
        }
    }

    private void AddTap(StoreyView view, HousePipes house, PipePoint point, Pipes pipes, Vector2 end) {
        Vector2Int cell = house.Position + point.Position;
        Vector2 mixer = house.Position + point.Mixer;
        bool hasHose = Vector2.Distance(mixer, cell + Vector2.up * point.Height) > MinHose, isCold = !pipes.IsHot;
        if (hasHose && isCold && point.HasHot) {
            end += Vector2.down * ColdTapDrop;
        }

        WaterValve valve = house.Water.GetValve(point);
        Color GetColor() => HasWater(pipes, house, false) ? pipes.Color : pipes.DryColor;
        AddIcon(view, house, _config.Tap, end, cell, () => GetValveColor(valve, GetColor()));
        if (!hasHose) {
            return;
        }

        Vector2 to = mixer + (isCold ? HoseEnd : -HoseEnd), path = to - end;
        // Вниз к борту ванны шланги идут рядом, в остальных местах горячий выгнут вверх, когда иначе лёг бы на холодный
        bool isDrop = path.y < 0f && -path.y > Mathf.Abs(path.x);
        Vector2 bend = isDrop ? Vector2.left : !isCold && (path.y < 0f || path.x < 0f) ? Vector2.up : Vector2.down;
        PixelLine hose = new();
        hose.AddBent(end, to, bend * HoseBend, pipes.Color, HoseThickness);
        view.AddLine(hose, "Hose", PointOrder, new Part { Cell = cell, Area = house.Area, GetColor = () => valve.IsOn ? GetColor() : pipes.DryColor });
    }

    private void AddMeter(StoreyView view, HousePipes house, Vector2Int cell, Vector2 shift, WireSides sides) {
        bool isVertical = (sides & (WireSides.Left | WireSides.Right)) == 0;
        WireSides under = GetUnder(house, false).GetValueOrDefault(cell - house.Position);
        bool isOnCorner = sides == WireSides.None && (under & WireSides.Down) != 0 && (under & (WireSides.Left | WireSides.Right)) != 0;
        AddIcon(view, house, isVertical ? _config.MeterVertical : _config.Meter, cell + ColdShift + shift + (isOnCorner ? Vector2.down * MeterDrop : Vector2.zero), cell, () => GetValveColor(house.Water.Main, Color.white));
    }

    private Color GetValveColor(WaterValve valve, Color color) => valve.IsOn ? color : _config.Closed;

    private static SpriteRenderer AddIcon(StoreyView view, HousePipes house, Sprite sprite, Vector2 position, Vector2Int cell, Func<Color> getColor) {
        return view.AddIcon(sprite, position, new Part { Cell = cell, Area = house.Area, GetColor = getColor });
    }

    private static PipeCell Join(CellLayer layer, HousePipes house, Vector2Int position, int height, WireSides sides) {
        Vector2Int source = house.Position + position;
        Vector3Int cell = GetScreenCell(source, height);
        if (!layer.Cells.TryGetValue(cell, out LensCell pipe)) {
            layer.Cells[cell] = pipe = new PipeCell { Source = source };
        }

        pipe.Sides |= sides;
        return (PipeCell)pipe;
    }

    private Pipes CreatePipes(bool isHot, Vector2 shift, Color color) {
        List<Sprite> plain = GetPlain(_config.Pipes, _config.PlainUp, _config.PlainRight);
        Color dry = color * _config.Dry;
        return new Pipes { IsHot = isHot, Shift = shift, Color = color, DryColor = dry, Full = CreateSet(color, HiddenAlpha), Dry = CreateSet(dry, DryHiddenAlpha) };

        PipeTiles CreateSet(Color tint, float hiddenAlpha) {
            // Чуть заходит за середину: щель бывает на пару точек шире половины клетки
            const int overlap = 4;
            PipeTiles tiles = new() { Clamped = CreateTiles(_config.Pipes, tint), Plain = CreateTiles(plain, tint), UnderFloor = CreateTiles(plain, tint, hiddenAlpha) };
            Vector2Int size = Vector2Int.RoundToInt(_config.PlainUp.rect.size), half = size / 2 - Vector2Int.one * overlap;
            const int upright = (int)(WireSides.Up | WireSides.Down), lying = (int)(WireSides.Left | WireSides.Right);
            tiles.GapUp = CreateCutUp(tiles.Plain[upright], half.y, size.y);
            tiles.GapUpUnder = CreateCutUp(tiles.UnderFloor[upright], half.y, size.y);
            tiles.GapRight = CreateCut(tiles.Plain[lying], half.x, size.x);
            tiles.GapRightUnder = CreateCut(tiles.UnderFloor[lying], half.x, size.x);
            return tiles;
        }
    }
}
