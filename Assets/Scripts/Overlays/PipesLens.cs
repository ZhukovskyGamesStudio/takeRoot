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
    }

    private class PipeCell : LensCell {
        // Труба от стояка до крана квартиры: этот кран её не осушает
        public bool IsUnderFloor, IsBeforeMain;
    }

    private readonly PipesLensConfig _config;
    private readonly Pipes _cold, _hot;

    public PipesLens(PipesLensConfig config, NetworksLensConfig networks, IFogOfWarService fog, RectInt map, IEnumerable<HousePipes> houses, IEnumerable<StreetLine> street, DistrictUtilities utilities) : base("PipesLens", config, fog, map) {
        _config = config;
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
        AddPipes(view, house, _cold);
        AddPipes(view, house, _hot);
        foreach (PipePoint point in house.Plan.Points) {
            Vector2Int cell = house.Position + point.Position;
            switch (point.Type) {
                case PipePointType.Boiler:
                    AddIcon(view, house, _config.Boiler, cell + Vector2.down * WallItemShift, cell, () => GetValveColor(house.Water.Boiler, Color.white));
                    break;
                case PipePointType.Meter:
                    AddMeter(view, house, cell, house.Plan.Cold.GetValueOrDefault(point.Position));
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
        }

        CellLayer layer = view.AddLayer(pipes.IsHot ? "Hot" : "Cold", order, pipes.Shift + GetShift(house), (position, cell) => GetTile(pipes, house, position, (PipeCell)cell));
        HashSet<Vector2Int> beforeMain = GetCellsBeforeMain(house, runs);
        foreach ((Vector2Int cell, WireSides sides) in runs) {
            PipeCell pipe = Join(layer, house, cell, 0, sides);
            pipe.IsUnderFloor = house.House.IsPassage(cell);
            pipe.IsBeforeMain = beforeMain.Contains(cell);
        }

        foreach (PipePoint point in house.Plan.Points.Where(p => (pipes.IsHot ? p.HasHot : p.HasCold) && runs.ContainsKey(p.Position))) {
            AddPoint(view, layer, house, point, pipes);
        }
    }

    private static Vector2 GetShift(HouseStorey house) => Vector2.one * GetLaneShift(house, LaneShift);

    private static Dictionary<Vector2Int, WireSides> GetUnder(HousePipes house, bool isHot) => isHot ? house.House.Plumbing.HotUnder : house.House.Plumbing.ColdUnder;

    // Общая труба под полом идёт посередине, а подводка от неё к стояку квартиры сдвинута вместе с ним, иначе красная ложится на синюю
    private static void AddUnder(StoreyView view, HousePipes house, Pipes pipes) {
        Dictionary<Vector2Int, WireSides> lines = GetUnder(house, pipes.IsHot).ToDictionary(l => l.Key, l => l.Value);
        foreach (HousePipes owner in view.Owners.Cast<HousePipes>().Where(o => o.Lane != 0)) {
            CellLayer branches = null;
            foreach (PipePoint riser in owner.Plan.Points.Where(p => p.Type == PipePointType.Riser)) {
                if (!lines.TryGetValue(riser.Position, out WireSides way) || way is not (WireSides.Up or WireSides.Down)) {
                    continue;
                }

                branches ??= AddLayer(new Vector2(GetShift(owner).x, 0f));
                WireSides back = way == WireSides.Up ? WireSides.Down : WireSides.Up;
                // Под стояком труба доходит до его низа, где бы он ни был
                Join(branches, house, riser.Position, 0, way | WireSides.Up);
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
    private void AddPoint(StoreyView view, CellLayer layer, HousePipes house, PipePoint point, Pipes pipes) {
        // Стояк идёт мимо крана квартиры
        bool isRiser = point.Type == PipePointType.Riser, isBeforeMain = isRiser && house.Flat != 0;
        for (int i = 0; i < point.Height; i++) {
            Join(layer, house, point.Position, i, WireSides.Up).IsBeforeMain |= isBeforeMain;
            Join(layer, house, point.Position, i + 1, WireSides.Down).IsBeforeMain |= isBeforeMain;
        }

        Vector2Int cell = house.Position + point.Position;
        Vector2 end = cell + Vector2.up * point.Height + pipes.Shift + GetShift(house);
        if (isRiser) {
            // Стояк снизу доходит до потолка, на верхнем этаже он уходит в пол
            AddIcon(view, house, _config.Riser, end, cell, () => HasWater(pipes, house, isBeforeMain) ? pipes.Color : pipes.DryColor).flipY = point.Height == 0;
            bool hasFlow = pipes.IsHot ? house.Plan.Hot[point.Position].HasFlag(WireSides.Down) : house.Plan.Cold[point.Position].HasFlag(WireSides.Down);
            if (point.Height > 0 && !hasFlow && GetUnder(house, pipes.IsHot).ContainsKey(point.Position)) {
                AddSleeve(view, house, end + Vector2.down * point.Height, cell, () => HasWater(pipes, house, isBeforeMain) ? pipes.Color : pipes.DryColor);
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

    private void AddMeter(StoreyView view, HousePipes house, Vector2Int cell, WireSides sides) {
        bool isVertical = (sides & (WireSides.Left | WireSides.Right)) == 0;
        WireSides under = GetUnder(house, false).GetValueOrDefault(cell - house.Position);
        bool isOnCorner = sides == WireSides.None && (under & WireSides.Down) != 0 && (under & (WireSides.Left | WireSides.Right)) != 0;
        AddIcon(view, house, isVertical ? _config.MeterVertical : _config.Meter, cell + ColdShift + GetShift(house) + (isOnCorner ? Vector2.down * MeterDrop : Vector2.zero), cell, () => GetValveColor(house.Water.Main, Color.white));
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
            return new PipeTiles { Clamped = CreateTiles(_config.Pipes, tint), Plain = CreateTiles(plain, tint), UnderFloor = CreateTiles(plain, tint, hiddenAlpha) };
        }
    }
}
