using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;
using WireTile = UnityEngine.Tilemaps.Tile;

// Линза проводов: всё вокруг темнеет, а поверх видно проводку внутри стен и кабели под улицей. Только там, где свои уже побывали
public class WiresLens : HouseLens {
    // Середина розетки ниже середины клетки
    private const float SocketShift = 0.22f;

    // Ящик счётчика и крюк над ним, от середины клетки
    private const float MeterBottom = 1.6f, MeterTop = 3f, HookHeight = 4f;
    private const int CordThickness = 2;
    private const float CordBend = 0.22f;
    private const int LaneShift = 8;

    // У щитка вход и выход: два кабеля по сторонам от середины. Кабель второго прибора в той же клетке идёт рядом с первым
    private const float PairShift = 5f / 32f, BesideShift = 7f / 32f;

    // Коробка такого размера, ближе ставить вторую нельзя
    private const float BoxSize = 15f / 32f;

    // Провода под потолком чуть выше своей клетки: в комнатах глубиной с высоту стены на них иначе ложатся розетки дальней стены
    private const float RunShift = 12f / 32f;

    // Стрелка стояка не заслоняет коробку
    private const float RiserShift = 20f / 32f;

    // Длиннее этого шнур по полу не бросают: прибор включён в розетку в полу, и к ней под полом идёт кабель
    private const float LongCord = 2f;

    // Где на рисунке насосов моторы, от левой клетки
    private static readonly float[] Motors = { 0.7f, 2.35f };

    private const WireSides Vertical = WireSides.Up | WireSides.Down, Horizontal = WireSides.Left | WireSides.Right;

    private class WireCell : LensCell {
        public bool IsOverhead, IsPlug;

        // Лежит поверх такого же кабеля, вторая скоба не нужна
        public bool IsBare;
        public HousePower Power;
        public Circuits Load;
        public readonly Dictionary<WireSides, Circuits> SideLoads = new();
    }

    // Проводка одного хозяина: то, что идёт под потолком, коробки на нём и спуски. Всё, что сдвинуто иначе, лежит на своих слоях
    private class WireLayers {
        public StoreyView View;
        public HouseWires House;
        public CellLayer Runs, Boxes, Drops;
        public float Lane;
        public readonly Dictionary<Vector2, CellLayer> ByShift = new();
        public Func<Vector2, CellLayer> Create;

        public CellLayer Get(float x, float y) => Get(new Vector2(x, y));

        public CellLayer Get(Vector2 shift) {
            if (!ByShift.TryGetValue(shift, out CellLayer layer)) {
                ByShift[shift] = layer = Create(shift);
            }

            return layer;
        }
    }

    // Рисунки кабеля одного цвета: со скобой, без неё, по потолку или под полом и конец в розетке
    private class WireTiles {
        public List<WireTile> Clamped, Plain, Hidden;
        public WireTile Plug;
    }

    private readonly WiresLensConfig _config;
    private readonly DistrictUtilities _utilities;
    private readonly WireTiles _live, _dead;
    private readonly Dictionary<WireSides, WireTile> _deadEnds;
    private readonly WireTile _box, _deadBox;

    // Дома, к которым провод уже нарисован от столба или по старой подземной линии
    private readonly HashSet<Vector2Int> _connected;

    public WiresLens(WiresLensConfig config, NetworksLensConfig networks, IFogOfWarService fog, RectInt map, IEnumerable<HouseWires> houses, IReadOnlyList<StreetLine> street, DistrictUtilities utilities) : base("WiresLens", config, fog, map) {
        _config = config;
        _utilities = utilities;
        _live = CreateTiles(Color.white);
        _dead = CreateTiles(config.Dead);
        _deadEnds = AllSides.ToDictionary(s => s, CreateDeadEnd);
        _box = CreateBox(Color.white);
        _deadBox = CreateBox(config.Dead);
        _connected = street.Where(l => l.House != null).Select(l => l.House.Position).ToHashSet();
        AddStoreys(houses);
        AddNetworks(networks, utilities, NetworkKind.LowVoltage, NetworkKind.MidVoltage, NetworkKind.Lighting);
        foreach (StreetLine line in street) {
            AddStreetWire(line);
        }
    }

    protected override void AddStorey(StoreyView view, HouseStorey storey) {
        HouseWires house = (HouseWires)storey;
        float lane = GetLaneShift(house, LaneShift);
        Vector2 runShift = new(lane, lane + RunShift);
        WireLayers wires = new() { View = view, House = house, Lane = lane, Create = s => view.AddLayer("Wires", LineOrder, s, (position, cell) => GetTile(position, (WireCell)cell)) };
        wires.Runs = wires.Get(runShift);
        wires.Drops = wires.Get(lane, 0f);
        wires.Boxes = view.AddLayer("Boxes", BoxOrder, runShift, (_, cell) => ((WireCell)cell).Power.IsLive(((WireCell)cell).Load) ? _box : _deadBox);
        if (house.HasUnder) {
            AddUnder(view, house, wires);
        }

        AddWires(view, house, wires);
        foreach (WirePoint point in house.Plan.Points) {
            CutLoop(wires, point);
        }

        AddBoxes(wires);
        foreach (WireCell cell in wires.Drops.Cells.Where(d => IsOverRun(d.Key, d.Value)).Select(d => (WireCell)d.Value)) {
            cell.IsBare = true;
        }

        foreach ((Vector2 shift, CellLayer layer) in wires.ByShift.ToList()) {
            AddDeadEnds(view.AddLayer("DeadEnds", CordOrder, shift, (position, _) => GetDeadEnd(layer, position)), layer);
        }

        bool IsOverRun(Vector3Int position, LensCell drop) {
            return Enumerable.Range(0, Layers).Any(z => wires.Runs.Cells.TryGetValue(new Vector3Int(position.x, position.y, z), out LensCell run) && run != drop && (run.Sides & Vertical) != 0);
        }
    }

    // Скобы через клетку, иначе на длинной стене выходит линейка
    private TileBase GetTile(Vector3Int cell, WireCell wire) {
        WireTiles set = wire.Power.IsLive(wire.Load) ? _live : _dead;
        if (wire.IsPlug) {
            return set.Plug;
        }

        List<WireTile> tiles = wire.IsOverhead ? set.Hidden : (cell.x + cell.y) % 2 == 0 && !wire.IsBare ? set.Clamped : set.Plain;
        return tiles[(int)wire.Sides];
    }

    private void AddWires(StoreyView view, HouseWires house, WireLayers layer) {
        foreach ((Vector2Int cell, WireSides sides) in house.Plan.Wires) {
            Circuits load = house.Plan.Loads[cell];
            bool isOverhead = house.Plan.Overhead.Contains(cell);
            // К лампе провод идёт ровно над ней, а не по дорожке своей квартиры
            CellLayer line = isOverhead ? layer.Get(0f, RunShift) : layer.Runs;
            Join(line, cell + house.Position, WiringPlan.RunHeight, house.Power, load, WireSides.None).IsOverhead = isOverhead;
            foreach (WireSides side in AllSides.Where(s => (sides & s) != 0)) {
                // К щитку ток идёт весь, а от него только тот, что нужен дальше
                Circuits next = load & house.Plan.Loads[cell + GetStep(side)];
                next = next == Circuits.None ? load : next;
                if (layer.Lane != 0f && !isOverhead && house.Plan.Overhead.Contains(cell + GetStep(side))) {
                    AddLead(layer, cell, sides, side, next);
                } else {
                    Join(line, cell + house.Position, WiringPlan.RunHeight, house.Power, next, side);
                }
            }
        }

        if (house.Plan.Feeder is { } feeder) {
            AddFeeder(layer, feeder);
        }

        foreach (WirePoint point in house.Plan.Points) {
            Vector2Int cell = house.Position + point.Position;
            // Вводной щит питается с улицы, а не от автомата, который в нём стоит
            HousePower power = point.Type == WirePointType.MainBoard ? house.Main : house.Power;
            // На боковой стене спуск сливается с магистралью, и развилку видно только по коробке. У щитка она есть всегда
            bool isBoard = point.Type is WirePointType.Panel or WirePointType.FloorBoard or WirePointType.MainBoard;
            WireSides around = GetRun(house, point.Position);
            int height = Mathf.RoundToInt(point.Height);
            bool isBeside = house.Plan.Points.Any(p => p != point && p.Position == point.Position && p.Height < point.Height && p.Type != WirePointType.Riser);

            // У фонаря кабель тоже кончается в самом приборе
            bool isSocket = point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.WallLamp;
            if (point.Type == WirePointType.Meter && house.IsFromPole) {
                BypassHook(layer, house, cell, height);
            } else if (house.Plan.Wires.ContainsKey(point.Position) && height < WiringPlan.RunHeight) {
                // Щит квартиры питается от стояка, а квартиры от него: у каждой свой кабель
                bool isPair = isBoard && point.Type != WirePointType.MainBoard && (point.Type != WirePointType.FloorBoard || !house.House.IsApartments);
                AddDropTo(layer, cell, around, point.Circuit, height, isBoard && isPair, isBeside, isSocket);
            } else if (point.Type == WirePointType.Riser && height > 0) {
                Join(layer.Runs, cell, WiringPlan.RunHeight, house.Power, point.Circuit, WireSides.Up);
            }

            if (point.Type == WirePointType.Meter && !_connected.Contains(house.Position)) {
                AddRiseToMeter(view, house, cell);
            }

            // То, что висит под самым потолком, сидит на своём кабеле
            Vector2 aside = Vector2.right * (isBeside ? BesideShift : 0f);
            if (point.Type == WirePointType.Fixed && height >= WiringPlan.RunHeight && !house.Plan.Overhead.Contains(point.Position)) {
                // В конце линии он на самом её конце
                aside += around == Horizontal ? Vector2.up * layer.Lane : Vector2.one * layer.Lane;
            }

            AddPoint(view, house, point, cell, power, aside);
            if (point.Device != null) {
                Vector2 plug = GetPlug(point, house.Position), socket = cell + Vector2.down * SocketShift;
                bool isBehindWall = point.Device.Footprint.yMin > point.Position.y;
                if (Vector2.Distance(plug, socket) > LongCord) {
                    AddFloorSocket(view, house, point, cell, socket, plug, power, isBehindWall);
                    continue;
                }

                // Если прибор точно за розеткой, провисание не видно, и шнур выгнут вбок
                Vector2 bend = Mathf.Abs(plug.x - cell.x) < CordBend ? Vector2.right * CordBend : Vector2.down * 0.2f;
                PixelLine cord = new();
                cord.AddBent(socket, plug, bend, _config.DeviceCord, CordThickness);
                Color GetCordColor() => power.IsLive(point.Circuit) ? _config.DeviceCord : _config.DeadCord;
                view.AddLine(cord, "Cord", CordOrder, new Part { Cell = cell, Area = house.Area, IsBehindWall = isBehindWall, GetColor = GetCordColor });
            }
        }
    }

    // Стороны, в которые кабель из этой клетки идёт по стенам, без отводов к лампам
    private static WireSides GetRun(HouseWires house, Vector2Int cell) {
        WireSides sides = house.Plan.Wires.GetValueOrDefault(cell);
        return AllSides.Where(s => (sides & s) != 0 && !house.Plan.Overhead.Contains(cell + GetStep(s))).Aggregate(WireSides.None, (all, s) => all | s);
    }

    // Отвод от кабеля в стене к лампе. Начинается у самого кабеля, на какой бы дорожке тот ни лежал
    private void AddLead(WireLayers wires, Vector2Int cell, WireSides sides, WireSides side, Circuits load) {
        HouseWires house = wires.House;
        Vector2Int step = GetStep(side), at = cell + house.Position;
        bool isAcross = step.x != 0, isAway = wires.Lane * (step.x + step.y) < 0f;
        WireSides back = side switch { WireSides.Up => WireSides.Down, WireSides.Down => WireSides.Up, WireSides.Left => WireSides.Right, _ => WireSides.Left };
        Join(wires.Get(0f, RunShift), at, WiringPlan.RunHeight, house.Power, load, isAway ? side | back : side).IsOverhead = true;
        WireSides run = GetRun(house, cell);
        bool hasVertical = (run & Vertical) != 0, hasHorizontal = (run & Horizontal) != 0;
        Vector2 box = isAcross ? new Vector2(hasVertical ? wires.Lane : 0f, hasVertical ? 0f : wires.Lane / 2f) : new Vector2(hasHorizontal ? 0f : wires.Lane / 2f, hasHorizontal ? wires.Lane : 0f);
        AddBox(wires, at, box, load);
    }

    // Кабель квартиры выходит из щита на площадке рядом с тем, который в него приходит
    private void AddFeeder(WireLayers wires, Vector2Int cell) {
        HouseWires house = wires.House;
        WirePoint board = house.House.Wiring.Points.Find(p => p.Position == cell && p.Type == WirePointType.FloorBoard);
        if (board == null) {
            return;
        }

        bool isOnSide = (GetRun(house, cell) & Horizontal) == 0;
        float shift = isOnSide ? wires.Lane : wires.Lane == 0f ? 0f : Mathf.Sign(wires.Lane) * BesideShift;
        AddColumn(wires, cell + house.Position, shift, Circuits.Street, Mathf.RoundToInt(board.Height));
    }

    // Спуск к прибору. От кабеля вдоль стены он отходит ровно над прибором, а в боковой стене сливается с этим кабелем
    private void AddDropTo(WireLayers wires, Vector2Int cell, WireSides around, Circuits load, int height, bool isPair, bool isBeside, bool isSocket) {
        HousePower power = wires.House.Power;
        if ((around & Horizontal) == 0) {
            WireCell end = AddDrop(wires, cell, power, load, height);
            if (wires.Lane == 0f) {
                end.IsPlug = isSocket;
            } else {
                end.Sides |= wires.Lane > 0f ? WireSides.Left : WireSides.Right;
            }
        } else if (isPair) {
            AddColumn(wires, cell, -PairShift, load, height);
            AddColumn(wires, cell, PairShift, load, height);
            AddBox(wires, cell, new Vector2(0f, wires.Lane), load);
        } else if (isBeside) {
            AddColumn(wires, cell, BesideShift, load, height);
        } else if (wires.Lane == 0f) {
            AddDrop(wires, cell, power, load, height).IsPlug = isSocket;
        } else {
            AddColumn(wires, cell, 0f, load, height).IsPlug = isSocket;
            AddBox(wires, cell, new Vector2(0f, wires.Lane), load);
        }
    }

    // На боковой стене кабель доходит до клетки прибора снизу, а спуск идёт обратно по нему же. Лишняя петля вверх видна обрывком, её нет
    private static void CutLoop(WireLayers wires, WirePoint point) {
        HouseWires house = wires.House;
        Vector2Int position = point.Position;
        int height = Mathf.RoundToInt(point.Height);
        bool isDevice = point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.WallLamp or WirePointType.Fixed;
        if (!isDevice || height >= WiringPlan.RunHeight || house.Plan.Wires.GetValueOrDefault(position) != WireSides.Down || IsShared(position)) {
            return;
        }

        Vector2Int source = position + house.Position;
        int last = 0;
        while (last < WiringPlan.RunHeight - height && (last == 0 || (house.Plan.Wires[position + Vector2Int.down * last] == Vertical && !IsShared(position + Vector2Int.down * last)))) {
            wires.Runs.Cells.Remove(GetScreenCell(source + Vector2Int.down * last, WiringPlan.RunHeight));
            wires.Drops.Cells.Remove(GetScreenCell(source, WiringPlan.RunHeight - last));
            last++;
        }

        Vector2Int turn = position + Vector2Int.down * last;
        wires.Runs.Cells[GetScreenCell(turn + house.Position, WiringPlan.RunHeight)].Sides &= ~WireSides.Up;
        wires.Drops.Cells[GetScreenCell(source, WiringPlan.RunHeight - last)].Sides &= ~WireSides.Up;
        if ((house.Plan.Wires[turn] & Horizontal) != 0) {
            AddBox(wires, turn + house.Position, house.Power, house.Plan.Loads[turn]);
        }

        bool IsShared(Vector2Int cell) => house.Plan.Points.Any(p => p != point && p.Position == cell);
    }

    // Отвесный кабель от того, что под потолком, на shift в сторону от середины клетки. Возвращает его нижнюю клетку
    private static WireCell AddColumn(WireLayers wires, Vector2Int cell, float shift, Circuits load, int height) {
        HousePower power = wires.House.Power;
        CellLayer top = wires.Get(shift, wires.Lane + RunShift), column = wires.Get(shift, 0f);
        Join(top, cell, WiringPlan.RunHeight, power, load, WireSides.Down);
        Join(column, cell, WiringPlan.RunHeight, power, load, wires.Lane > 0f ? Vertical : WireSides.Down);
        for (int i = WiringPlan.RunHeight - 1; i >= height; i--) {
            Join(column, cell, i, power, load, i > height ? Vertical : WireSides.Up);
        }

        return Join(column, cell, height, power, load, WireSides.None);
    }

    // Коробка не на дорожке, а там, где от неё отходит другой кабель. shift — от кабеля под потолком на середине клетки
    private void AddBox(WireLayers wires, Vector2Int cell, Vector2 shift, Circuits load) {
        Vector2 place = cell + Vector2.up * (WiringPlan.RunHeight + RunShift) + shift;
        if (IsBoxBeside(wires.View, place)) {
            return;
        }

        wires.View.Boxes.Add(place);
        HousePower power = wires.House.Power;
        wires.View.AddIcon(_box.sprite, place, new Part { Cell = cell, Area = wires.House.Area, GetColor = () => power.IsLive(load) ? Color.white : _config.Dead });
    }

    private static bool IsBoxBeside(StoreyView view, Vector2 place) => view.Boxes.Any(b => Mathf.Abs(b.x - place.x) < BoxSize && Mathf.Abs(b.y - place.y) < BoxSize);

    // От розетки в стене под полом прямыми углами до розетки у прибора
    private void AddFloorSocket(StoreyView view, HouseWires house, WirePoint point, Vector2Int cell, Vector2 socket, Vector2 plug, HousePower power, bool isBehindWall) {
        plug = Snap(plug);
        // Кабель уходит от розетки вбок, а не вверх по спуску, который к ней пришёл
        Vector2 corner = plug.y > socket.y ? new Vector2(plug.x, socket.y) : new Vector2(socket.x, plug.y), half = Vector2.one * (StreetThickness / 2 / 32f);
        PixelLine cable = new();
        cable.Add(socket - half, corner - half, 0f, _config.DeviceCord, StreetThickness);
        cable.Add(corner - half, plug - half, 0f, _config.DeviceCord, StreetThickness);
        Color GetCableColor() {
            Color color = power.IsLive(point.Circuit) ? _config.DeviceCord : _config.DeadCord;
            color.a *= HiddenAlpha;
            return color;
        }

        view.AddLine(cable, "FloorCable", LineOrder, new Part { Cell = cell, Area = house.Area, IsBehindWall = isBehindWall, GetColor = GetCableColor });
        AddIcon(view, house, _config.Socket, plug - (Vector2)_config.Socket.bounds.center, cell, power, point.Circuit);
    }

    // Кабели под полом: от ввода к щиту и от него к стоякам. По стене они поднимаются снизу
    private void AddUnder(StoreyView view, HouseWires house, WireLayers wires) {
        Dictionary<Vector2Int, WireSides> under = house.House.Wiring.Under;
        if (under.Count == 0) {
            return;
        }

        CellLayer layer = view.AddLayer("Under", LineOrder, Vector2.zero, (position, cell) => GetTile(position, (WireCell)cell));
        List<WirePoint> points = house.House.Wiring.Points;
        WirePoint board = points.Find(p => p.Type == WirePointType.MainBoard) ?? points.Find(p => p.Type == WirePointType.Panel);
        HouseInlet inlet = house.House.Inlets.Find(i => i.Kind == NetworkKind.LowVoltage);
        HashSet<Vector2Int> street = inlet == null || board == null ? new HashSet<Vector2Int>() : GetCellsBefore(under, inlet.Position, board.Position);
        foreach ((Vector2Int cell, WireSides sides) in under) {
            Join(layer, cell + house.Position, 0, house.Main, street.Contains(cell) ? Circuits.Street : Circuits.Main, sides).IsOverhead = true;
        }

        foreach (WirePoint point in points.Where(p => under.ContainsKey(p.Position) && (p == board || p.Type == WirePointType.Riser))) {
            Circuits load = point == board ? Circuits.Street : Circuits.Main;
            for (int i = 0; i < Mathf.RoundToInt(point.Height); i++) {
                Join(wires, point.Position + house.Position, i, house.Main, load, WireSides.Up);
                Join(wires, point.Position + house.Position, i + 1, house.Main, load, WireSides.Down);
            }
        }
    }

    // Коробки на развилках. На боковой стене спуск с дальней клетки ложится на угол ближней: рисунки угла и прямого кабеля не совпадают, и стык тоже закрывает коробка
    private static void AddBoxes(WireLayers layers) {
        ILookup<Vector2Int, WireCell> drops = layers.Drops.Cells.ToLookup(c => (Vector2Int)c.Key, c => (WireCell)c.Value);
        foreach ((Vector3Int position, LensCell cell) in layers.Runs.Cells) {
            WireCell wire = (WireCell)cell;
            if (wire.IsOverhead) {
                continue;
            }

            WireCell crossing = IsCorner(wire.Sides) ? drops[(Vector2Int)position].FirstOrDefault(d => d.Source != wire.Source && d.Sides == Vertical) : null;
            if (crossing != null || AllSides.Count(s => (wire.Sides & s) != 0) > 2) {
                AddBox(layers, wire.Source, wire.Power, wire.Load | (crossing?.Load ?? 0));
            }
        }

        static bool IsCorner(WireSides sides) => (sides & Vertical) is WireSides.Up or WireSides.Down && (sides & Horizontal) is WireSides.Left or WireSides.Right;
    }

    private static void AddBox(WireLayers layers, Vector2Int source, HousePower power, Circuits load) {
        Vector2 place = source + Vector2.up * WiringPlan.RunHeight + new Vector2(layers.Lane, layers.Lane + RunShift);
        if (IsBoxBeside(layers.View, place)) {
            return;
        }

        layers.View.Boxes.Add(place);
        layers.Boxes.Cells[GetScreenCell(source, WiringPlan.RunHeight)] = new WireCell { Source = source, Power = power, Load = load };
    }

    // Шнур приходит к ближнему боку прибора. У стола и тумбы под телевизором прибор посередине, у торшера — подставка
    private static Vector2 GetPlug(WirePoint point, Vector2Int house) {
        const int wide = 3;
        const float edge = 0.3f;
        RectInt device = point.Device.Footprint;
        if (device.width == 1) {
            return house + device.position;
        }

        if (point.Device.Type == FurnitureType.PumpGroup) {
            return house + new Vector2(Motors.Select(m => device.xMin + m).OrderBy(m => Mathf.Abs(m - point.Position.x)).First(), device.yMax - 0.5f);
        }

        float left = device.xMin - 0.5f, right = device.xMax - 0.5f;
        float x = device.width >= wide ? (left + right) / 2f : Mathf.Clamp(point.Position.x, left + edge, right - edge);
        return house + new Vector2(x, device.yMax - 0.5f);
    }

    private void AddPoint(StoreyView view, HouseWires house, WirePoint point, Vector2Int cell, HousePower power, Vector2 aside) {
        Sprite sprite = GetSprite(point.Type);
        // Розетки, щиток и счётчик — ровно там, где они висят, остальное — на самом проводе
        bool isItem = point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.Panel or WirePointType.Meter;
        Vector2 place = isItem ? cell + Vector2.down * WallItemShift : Snap(cell - (Vector2)sprite.bounds.center) + Vector2.up * (point.Type == WirePointType.WallLamp ? point.Height : Mathf.Round(point.Height));
        place += aside;
        if (point.Type != WirePointType.WallLamp && Mathf.RoundToInt(point.Height) >= WiringPlan.RunHeight) {
            place += Vector2.up * (RunShift + (point.Type == WirePointType.Riser ? RiserShift : 0f));
        }

        AddIcon(view, house, sprite, place, cell, power, point.Circuit);
    }

    private void AddIcon(StoreyView view, HouseWires house, Sprite sprite, Vector2 position, Vector2Int cell, HousePower power, Circuits load) {
        view.AddIcon(sprite, position, new Part { Cell = cell, Area = house.Area, GetColor = () => power.IsLive(load) ? Color.white : _config.Dead });
    }

    // Спуск по стене из-под потолка. Возвращает его нижнюю клетку
    private static WireCell AddDrop(WireLayers layer, Vector2Int cell, HousePower power, Circuits load, int height) {
        for (int i = WiringPlan.RunHeight; i > height; i--) {
            Join(layer, cell, i, power, load, WireSides.Down);
            Join(layer, cell, i - 1, power, load, WireSides.Up);
        }

        return Join(layer, cell, height, power, load, WireSides.None);
    }

    // Над счётчиком висит крюк с проводом от столба, поэтому домашний кабель выходит из ящика вбок и поднимается рядом
    private static void BypassHook(WireLayers layer, HouseWires house, Vector2Int cell, int height) {
        const Circuits load = Circuits.Street;
        WireCell run = Join(layer, cell, WiringPlan.RunHeight, house.Power, load, WireSides.None);
        bool isLeftWall = IsWall(Vector2Int.left), isRightWall = IsWall(Vector2Int.right);
        WireSides walls = (isLeftWall ? WireSides.Left : WireSides.None) | (isRightWall ? WireSides.Right : WireSides.None);
        // Лучше туда, куда кабель и так идёт
        WireSides sides = (run.Sides & walls) != WireSides.None ? run.Sides & walls : walls;
        WireSides aside = (sides & WireSides.Left) != 0 ? WireSides.Left : sides & WireSides.Right;
        if (aside == WireSides.None) {
            AddDrop(layer, cell, house.Power, load, height);
            return;
        }

        Vector2Int next = cell + (aside == WireSides.Left ? Vector2Int.left : Vector2Int.right);
        WireSides back = aside == WireSides.Left ? WireSides.Right : WireSides.Left;
        Join(layer, cell, height, house.Power, load, aside);
        Join(layer, cell, WiringPlan.RunHeight, house.Power, load, aside);
        Join(layer, next, WiringPlan.RunHeight, house.Power, load, back);
        AddDrop(layer, next, house.Power, load, height).Sides |= back;
        // Кабель здесь кончался, и над счётчиком он больше не нужен
        if (run.Sides == aside) {
            run.Sides = WireSides.None;
            Join(layer, next, WiringPlan.RunHeight, house.Power, load, WireSides.None).Sides &= ~back;
        }

        bool IsWall(Vector2Int step) => house.House.Walls.Contains(cell - house.Position + step);
    }

    // Спуск начинается от верха своей клетки, а провод под потолком чуть выше неё
    private static WireCell Join(WireLayers layers, Vector2Int source, int height, HousePower power, Circuits load, WireSides sides) {
        if (height < WiringPlan.RunHeight) {
            return Join(layers.Drops, source, height, power, load, sides);
        }

        if ((sides & WireSides.Down) != 0) {
            Join(layers.Drops, source, height, power, load, layers.Lane > 0f ? Vertical : WireSides.Down);
        }

        return Join(layers.Runs, source, height, power, load, sides);
    }

    private static WireCell Join(CellLayer layer, Vector2Int source, int height, HousePower power, Circuits load, WireSides sides) {
        Vector3Int cell = GetScreenCell(source, height);
        if (!layer.Cells.TryGetValue(cell, out LensCell found)) {
            layer.Cells[cell] = found = new WireCell { Source = source, Power = power };
        }

        WireCell wire = (WireCell)found;
        wire.Sides |= sides;
        wire.Load |= load;
        foreach (WireSides side in AllSides.Where(s => (sides & s) != 0)) {
            wire.SideLoads[side] = wire.SideLoads.GetValueOrDefault(side) | load;
        }

        return wire;
    }

    // Ветки, которые могут остаться без тока, когда провод рядом живой. Тёмные они сразу от коробки
    private static void AddDeadEnds(CellLayer ends, CellLayer wires) {
        foreach ((Vector3Int position, LensCell cell) in wires.Cells) {
            WireCell wire = (WireCell)cell;
            foreach ((WireSides side, Circuits load) in wire.SideLoads.Where(s => !wire.IsOverhead && (wire.Sides & s.Key) != 0 && s.Value != wire.Load)) {
                ends.Cells[position + new Vector3Int(0, 0, Layers * (int)side)] = new LensCell { Source = wire.Source, Sides = side };
            }
        }
    }

    private TileBase GetDeadEnd(CellLayer wires, Vector3Int position) {
        WireSides side = (WireSides)(position.z / Layers);
        WireCell wire = (WireCell)wires.Cells[new Vector3Int(position.x, position.y, position.z % Layers)];
        return wire.Power.IsLive(wire.Load) && !wire.Power.IsLive(wire.SideLoads[side]) ? _deadEnds[side] : null;
    }

    private WireTile CreateBox(Color color) {
        Rect rect = _config.Box.rect;
        Vector2 pivot = new(Mathf.Floor(rect.width / 2f) / rect.width, Mathf.Floor(rect.height / 2f) / rect.height);
        return CreateTile(Sprite.Create(_config.Box.texture, rect, pivot, _config.Box.pixelsPerUnit, 0, SpriteMeshType.FullRect), color);
    }

    // Край прямого кабеля от коробки до границы клетки
    private WireTile CreateDeadEnd(WireSides side) {
        const int box = 8;
        Vector2Int step = GetStep(side);
        Sprite cable = step.x != 0 ? _config.PlainRight : _config.PlainUp;
        Rect rect = cable.rect;
        Vector2 center = rect.center;
        if (step.x != 0) {
            rect.xMin = step.x > 0 ? center.x + box : rect.xMin;
            rect.xMax = step.x < 0 ? center.x - box : rect.xMax;
        } else {
            rect.yMin = step.y > 0 ? center.y + box : rect.yMin;
            rect.yMax = step.y < 0 ? center.y - box : rect.yMax;
        }

        Vector2 pivot = (center - rect.min) / rect.size;
        return CreateTile(Sprite.Create(cable.texture, rect, pivot, cable.pixelsPerUnit, 0, SpriteMeshType.FullRect), _config.Dead);
    }

    private void AddStreetWire(StreetLine line) {
        Func<Color> getColor = GetStreetColor(line);
        WirePoint meter = line.House?.Plan.Wiring?.Points.Find(p => p.Type == WirePointType.Meter);
        if (meter == null) {
            AddPieces(line, _config.StreetWire, getColor);
            return;
        }

        Vector2Int wall = line.House.Position + meter.Position;
        if (line.IsUnderground) {
            AddPieces(line, _config.StreetWire, getColor);
            // Последний кусок приходит под стену, оттуда труба поднимается к ящику
            if (line.To == wall) {
                AddOnWall(line.To, wall + Vector2.up * MeterBottom);
            }

            return;
        }

        if (meter.IsSeen) {
            AddPieces(line, _config.StreetWire, getColor);
        } else {
            // Улица за домом: пока крыша цела, провод уходит за неё, а без крыши видно, как он приходит к задней стене
            AddPieces(line, _config.StreetWire, getColor, true);
            line = new StreetLine { From = line.From, To = new Vector2(line.To.x, wall.y + HookHeight), Sag = line.Sag, Part = line.Part, House = line.House };
            AddPieces(line, _config.StreetWire, getColor, false);
        }

        AddOnWall(line.To, new Vector2(line.To.x, wall.y + MeterTop));

        void AddOnWall(Vector2 from, Vector2 to) {
            PixelLine wire = new();
            wire.Add(from, to, 0f, _config.StreetWire, StreetThickness);
            AddOnStreet(wire, new Part { Cell = wall, Area = line.House.Area, GetColor = getColor });
        }
    }

    // Ввод зависит от своего дома, а провод вдоль улицы — от линии, которая по этим столбам идёт
    private Func<Color> GetStreetColor(StreetLine line) {
        if (_utilities == null) {
            return null;
        }

        if (line.House != null) {
            NetworkNode inlet = _utilities.GetInlet(line.House, NetworkKind.LowVoltage);
            return inlet == null ? null : () => _utilities.Flow.IsLive(inlet, NetworkKind.LowVoltage) ? _config.StreetWire : _config.Dead;
        }

        NetworkLine found = StreetNetworks.FindOverhead(_utilities.Networks, line);
        return found == null ? null : () => _utilities.Flow.IsLive(found) ? _config.StreetWire : _config.Dead;
    }

    // Кабель под землёй кончается у стены, дальше труба поднимается к ящику счётчика
    private void AddRiseToMeter(StoreyView view, HouseWires house, Vector2Int cell) {
        PixelLine wire = new();
        wire.Add(cell, cell + Vector2.up * MeterBottom, 0f, _config.StreetWire, StreetThickness);
        view.AddLine(wire, "StreetWire", StreetOrder, new Part { Cell = cell, Area = house.Area, GetColor = () => house.Power.IsLive(Circuits.Street) ? _config.StreetWire : _config.Dead });
    }

    private Sprite GetSprite(WirePointType type) {
        return type switch {
            WirePointType.Meter => _config.Meter,
            WirePointType.Panel => _config.Panel,
            WirePointType.Socket => _config.Socket,
            WirePointType.BigSocket => _config.BigSocket,
            WirePointType.Lamp or WirePointType.WallLamp => _config.Lamp,
            WirePointType.Riser => _config.Riser,
            WirePointType.MainBoard => _config.MainBoard,
            WirePointType.FloorBoard => _config.FloorBoard,
            _ => _config.Joint
        };
    }

    private WireTiles CreateTiles(Color color) {
        List<Sprite> plain = GetPlain(_config.Wires, _config.PlainUp, _config.PlainRight);
        return new WireTiles {
            Clamped = CreateTiles(_config.Wires, color),
            Plain = CreateTiles(plain, color),
            Hidden = CreateTiles(plain, color, HiddenAlpha),
            Plug = CreateTile(_config.Plug, color)
        };
    }
}
