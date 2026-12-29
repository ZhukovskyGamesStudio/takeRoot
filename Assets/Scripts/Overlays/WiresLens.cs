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

    // Розетка вплотную к повороту кабеля висит сбоку от коробки, на коротком отводе
    private const float TurnSocketShift = 0.375f;

    // Ящик счётчика и крюк над ним, от середины клетки
    private const float MeterBottom = 1.6f, MeterTop = 3f, HookHeight = 5f;
    private const int CordThickness = 2;
    private const float CordBend = 0.22f;
    private const int LaneShift = 8;

    // У щитка вход и выход: два кабеля по сторонам от середины. Кабель второго прибора в той же клетке идёт рядом с первым
    private const float PairShift = 5f / 32f, BesideShift = 7f / 32f, FeederShift = 7f / 32f;

    private const float SideFeederShift = -6f / 32f, UpperFeederShift = 4f / 32f, BoardHalf = 8.5f / 32f;

    // После вводного щита кабель под полом сдвинут, а из щита выходит рядом с вводом
    private const float MainShift = 12f / 32f, OutShift = 12f / 32f;

    // На боковой стене: насколько середина щита отходит от кабеля, который идёт мимо: между ними видно отвод
    private const float BoardShift = 18f / 32f;

    // Коробка такого размера, ближе ставить вторую нельзя
    private const float BoxSize = 15f / 32f, SmallBoxSize = 12f / 32f, SmallBoxGap = 6.5f / 32f;

    // Провода под потолком чуть выше своей клетки: в комнатах глубиной с высоту стены на них иначе ложатся розетки дальней стены
    private const float RunShift = 12f / 32f;

    // Стрелка стояка не заслоняет коробку
    private const float RiserShift = 20f / 32f;

    // Длиннее этого шнур по полу не бросают: прибор включён в розетку в полу, и к ней под полом идёт кабель
    private const float LongCord = 2f;

    // Ближе этого шнур сливается с отвесным проводом
    private const float FreeColumn = 10f / 32f;
    private const int PlugHalf = 3;

    // Шнур от розетки, вплотную к которой коробка: насколько он заходит на прибор, опускается и провисает
    private const float TurnCordIn = 0.3f, TurnCordDrop = 0.7f, TurnCordBend = 0.15f;

    // Где на рисунке насосов моторы, от левой клетки
    private static readonly float[] Motors = { 0.7f, 2.35f };

    private const WireSides Vertical = WireSides.Up | WireSides.Down, Horizontal = WireSides.Left | WireSides.Right;

    private class WireCell : LensCell {
        public bool IsOverhead, IsPlug;

        // Коробка в пучке кабелей
        public bool IsSmall;

        // Кончается в розетке сбоку от кабеля
        public WireSides Hook;

        // Пока у клетки только эти стороны, от рисунка остаётся часть: столбцы или строки from — to
        public WireSides CutSides;
        public bool IsCutUp;
        public int CutFrom, CutTo;

        // Лежит поверх такого же кабеля, вторая скоба не нужна
        public bool IsBare;

        // Отвод у развилки, для коробки которой нет места: на её рисунке коробка уже есть, поэтому отвод лежит отдельно
        public WireSides Branch;
        public HousePower Power;
        public Circuits Load;
        public readonly Dictionary<WireSides, Circuits> SideLoads = new();
    }

    // Проводка одного хозяина: то, что идёт под потолком, коробки на нём и спуски. Всё, что сдвинуто иначе, лежит на своих слоях
    private class WireLayers {
        public StoreyView View;
        public HouseWires House;
        public CellLayer Runs, Boxes, Drops, Branches;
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
        public WireTile Plug, HookLeft, HookRight;
        public readonly Dictionary<(WireTile, bool, int, int), WireTile> Cuts = new();
    }

    private readonly WiresLensConfig _config;
    private readonly DistrictUtilities _utilities;
    private readonly WireTiles _live, _dead;
    private readonly Dictionary<WireSides, WireTile> _deadEnds;
    private readonly WireTile _box, _deadBox, _smallBox, _deadSmallBox;

    // Дома, к которым провод уже нарисован от столба или по старой подземной линии
    private readonly HashSet<Vector2Int> _connected;

    public WiresLens(WiresLensConfig config, NetworksLensConfig networks, IFogOfWarService fog, RectInt map, IEnumerable<HouseWires> houses, IReadOnlyList<StreetLine> street, DistrictUtilities utilities) : base("WiresLens", config, fog, map) {
        _config = config;
        _utilities = utilities;
        _live = CreateTiles(Color.white);
        _dead = CreateTiles(config.Dead);
        _deadEnds = AllSides.ToDictionary(s => s, CreateDeadEnd);
        _box = CreateBox(config.Box, Color.white);
        _deadBox = CreateBox(config.Box, config.Dead);
        _smallBox = CreateBox(config.SmallBox, Color.white);
        _deadSmallBox = CreateBox(config.SmallBox, config.Dead);
        _connected = street.Where(l => l.House != null).Select(l => l.House.Position).ToHashSet();
        AddStoreys(houses);
        AddNetworks(networks, utilities, NetworkKind.LowVoltage, NetworkKind.MidVoltage, NetworkKind.Lighting);
        foreach (StreetLine line in street) {
            AddStreetWire(line);
        }
    }

    protected override int OuterLane => 2;

    // Кабель, который идёт по боковой стене мимо щита вниз: щит остаётся на своём месте, и между ними видно отвод
    // Отводу к лампе лучше уходить от пучка, а не поперёк него: иначе он сливается с отводом общего кабеля на той же высоте
    protected override float GetLaneCost(HouseStorey storey, List<HouseStorey> others, int lane) {
        const float outer = 1000f, lead = 200f, beside = 100f, socket = 1000f, clear = 12f / 32f;
        HouseWires house = (HouseWires)storey;
        float cost = house.Plan.Feeder is { } feeder && GetRun(house, feeder) == WireSides.Down ? outer * (OuterLane - Mathf.Abs(lane)) : 0f;
        foreach (Vector2Int cell in house.Plan.Wires.Keys.Where(c => !house.Plan.Overhead.Contains(c) && others.Any(o => o.GetSides(c) != WireSides.None))) {
            WireSides leads = house.Plan.Wires[cell] & ~GetRun(house, cell);
            cost += AllSides.Where(s => (leads & s) != 0).Select(GetStep).Count(s => (s.x + s.y) * lane < 0) * lead;
            // От общего кабеля здесь тоже отходит лампа: двум коробкам на соседних дорожках тесно
            if ((leads & Horizontal) != 0 && others.Any(o => o.Flat == 0 && (((HouseWires)o).Plan.Wires.GetValueOrDefault(cell) & ~GetRun((HouseWires)o, cell) & Horizontal) != 0)) {
                cost += beside * (OuterLane - Mathf.Abs(lane));
            }
        }

        // Кабель под потолком ближней стены приходится на низ дальней. Поверх розетки, которая там висит, он читается подключённым к ней
        foreach (WirePoint point in others.Append(storey).SelectMany(o => ((HouseWires)o).Plan.Points).Where(p => p.Type is WirePointType.Socket or WirePointType.BigSocket)) {
            for (int height = WiringPlan.RunHeight; height <= WiringPlan.RunHeight + 2; height++) {
                Vector2Int cell = point.Position + Vector2Int.down * height;
                float gap = Mathf.Abs(WiringPlan.RunHeight - height + RunShift + lane * LaneShift / 32f + WallItemShift);
                if (gap < clear && (house.Plan.Wires.GetValueOrDefault(cell) & Horizontal) != 0 && !house.Plan.Overhead.Contains(cell)) {
                    cost += socket * (1f - gap / clear);
                }
            }
        }

        return cost;
    }

    protected override void AddStorey(StoreyView view, HouseStorey storey) {
        HouseWires house = (HouseWires)storey;
        if (house.House.IsBasement && house.Flat == 0) {
            AddBasementPipes(view, house, _config.Riser, false, (p => p.Kind == NetworkKind.LowVoltage && p.Start != PipeEnd.Wall, () => house.Main.IsLive(Circuits.Main) ? _config.StreetWire : _config.Dead), (p => p.Kind == NetworkKind.LowVoltage && p.Start == PipeEnd.Wall, () => house.Main.IsLive(Circuits.Street) ? _config.StreetWire : _config.Dead));
        }

        // Своей проводки в подвале может и не быть
        if (house.House.Wiring == null) {
            return;
        }

        float lane = GetLaneShift(house, LaneShift);
        Vector2 runShift = new(lane, lane + RunShift);
        WireLayers wires = new() { View = view, House = house, Lane = lane, Create = s => view.AddLayer("Wires", LineOrder, s, (position, cell) => GetTile(position, (WireCell)cell)) };
        wires.Runs = wires.Get(runShift);
        wires.Drops = wires.Get(lane, 0f);
        wires.Boxes = view.AddLayer("Boxes", BoxOrder, runShift, (_, cell) => GetBox((WireCell)cell));
        wires.Branches = view.AddLayer("Branches", StreetOrder, runShift, (_, cell) => (((WireCell)cell).Power.IsLive(((WireCell)cell).Load) ? _live : _dead).Plain[(int)cell.Sides]);
        bool isBoardTurned = house.HasUnder && AddUnder(view, house, wires);
        AddWires(view, house, wires);
        if (house.HasUnder) {
            AddRises(view, house, wires, isBoardTurned);
        }

        foreach (WirePoint point in house.Plan.Points) {
            CutLoop(wires, point);
        }

        AddBoxes(wires);
        AddPartings(wires);
        TrimEnds(wires);
        if (house.Flat == 0) {
            ShowCorners(wires);
        }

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

    // Кабель лежит в стороне от середины своей клетки, а спуски и коробки на ней: у последнего куска лишнее срезано, недостающее добавлено
    private static void TrimEnds(WireLayers wires) {
        const int center = 16, size = 32, bend = 6;
        HouseWires house = wires.House;
        int lane = Mathf.RoundToInt(wires.Lane * size);
        if (lane == 0) {
            return;
        }

        foreach (WireCell wire in wires.Runs.Cells.Values.Cast<WireCell>().Where(w => !w.IsOverhead && w.Sides is WireSides.Left or WireSides.Right).ToList()) {
            if (wire.IsOverhead || wire.CutSides != WireSides.None || wire.Source - house.Position == house.Plan.Feeder) {
                continue;
            }

            int edge = Mathf.Clamp(center - lane, 0, size);
            Cut(wire, wire.Sides == WireSides.Right ? edge : 0, wire.Sides == WireSides.Right ? size : edge);
        }

        if (house.Plan.Feeder is not { } feeder || GetRun(house, feeder) is not (WireSides.Left or WireSides.Right)) {
            return;
        }

        // Колено к щиту стоит не на дорожке, и соседний кусок доходил бы дальше него
        WireSides along = GetRun(house, feeder);
        int shift = Mathf.RoundToInt(GetSlot(wires.View, house, feeder) * size), sign = along == WireSides.Right ? 1 : -1;
        WireCell next = wires.Runs.Cells.Values.Cast<WireCell>().FirstOrDefault(w => w.Source == feeder + house.Position + GetStep(along));
        if (next == null || next.Sides != Horizontal || (shift - lane) * sign <= center / 2) {
            return;
        }

        int start = shift + sign * bend - lane - sign * size + center;
        Cut(next, sign > 0 ? start : 0, sign > 0 ? size : start);

        static void Cut(WireCell wire, int from, int to) {
            wire.Sides = from < to ? Horizontal : WireSides.None;
            (wire.CutSides, wire.IsCutUp, wire.CutFrom, wire.CutTo) = (Horizontal, false, from, to);
        }
    }

    // Кабели двух квартир на одной дорожке какое-то время лежат друг на друге. Где они расходятся, стоит коробка, иначе поворот обрывается под чужим кабелем
    private static void AddPartings(WireLayers wires) {
        HouseWires house = wires.House;
        foreach (HouseWires other in wires.View.Owners.Cast<HouseWires>().Where(o => o != house && house.Flat != 0 && o.Flat != 0 && o.Lane == house.Lane)) {
            foreach (Vector2Int cell in house.Plan.Wires.Keys.Where(c => other.Plan.Wires.ContainsKey(c) && house.Plan.Feeder != c && !house.Plan.Overhead.Contains(c) && !other.Plan.Overhead.Contains(c))) {
                WireSides mine = GetRun(house, cell), others = GetRun(other, cell);
                if ((mine & others) != 0 && mine != others && AllSides.Count(s => ((mine | others) & s) != 0) > 2) {
                    AddBox(wires, cell + house.Position, house.Power, house.Plan.Loads[cell]);
                }
            }
        }
    }

    // Общий кабель поворачивает поверх кабелей квартир: из-под них виден только косой обрывок, и кажется, что он к ним подключён
    private void ShowCorners(WireLayers wires) {
        HashSet<Vector2Int> flats = wires.View.Owners.Where(o => o.Flat != 0).SelectMany(o => o.Cells).ToHashSet();
        CellLayer corners = wires.View.AddLayer("Corners", CordOrder, new Vector2(wires.Lane, wires.Lane + RunShift), (position, cell) => GetTile(position, (WireCell)cell));
        foreach ((Vector3Int position, LensCell cell) in wires.Runs.Cells.Where(c => flats.Contains(c.Value.Source - wires.House.Position))) {
            bool isCorner = (cell.Sides & Vertical) is WireSides.Up or WireSides.Down && (cell.Sides & Horizontal) is WireSides.Left or WireSides.Right;
            if (isCorner && !((WireCell)cell).IsOverhead) {
                corners.Cells[position] = cell;
            }
        }
    }

    // Скобы через клетку, иначе на длинной стене выходит линейка
    private TileBase GetTile(Vector3Int cell, WireCell wire) {
        WireTiles set = wire.Power.IsLive(wire.Load) ? _live : _dead;
        if (wire.IsPlug) {
            return set.Plug;
        }

        if (wire.Hook != WireSides.None && wire.Sides == (WireSides.Up | wire.Hook)) {
            return wire.Hook == WireSides.Left ? set.HookLeft : set.HookRight;
        }

        WireSides sides = wire.Sides & ~wire.Branch;
        List<WireTile> tiles = wire.IsOverhead ? set.Hidden : (cell.x + cell.y) % 2 == 0 && !wire.IsBare ? set.Clamped : set.Plain;
        WireTile tile = tiles[(int)sides];
        if (wire.CutSides == WireSides.None || wire.Sides != wire.CutSides) {
            return tile;
        }

        (WireTile, bool, int, int) key = (tile, wire.IsCutUp, wire.CutFrom, wire.CutTo);
        if (!set.Cuts.TryGetValue(key, out WireTile cut)) {
            set.Cuts[key] = cut = wire.IsCutUp ? CreateCutUp(tile, wire.CutFrom, wire.CutTo) : CreateCut(tile, wire.CutFrom, wire.CutTo);
        }

        return cut;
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
                aside += (around & Vertical) == 0 ? Vector2.up * layer.Lane : Vector2.one * layer.Lane;
            }

            if (point.Type == WirePointType.FloorBoard) {
                aside += Vector2.right * GetBoardAside(view, point.Position);
            }

            if (IsAtTurn(layer, point)) {
                // Крюк от дальней дорожки кончается ближе к середине клетки
                aside += new Vector2(TurnSocketShift + layer.Lane + LaneShift / 32f, SocketShift);
            } else if (IsFromBelow(layer, point)) {
                aside += Vector2.right * layer.Lane;
            } else if (isSocket && !point.IsSeen && (around & Horizontal) == 0 && Mathf.Abs(layer.Lane) > LaneShift / 32f) {
                // Крюк от дальней дорожки до середины стены не достаёт
                aside += Vector2.right * (layer.Lane - Mathf.Sign(layer.Lane) * LaneShift / 32f);
            }

            AddPoint(view, house, point, cell, power, aside);
            // В одну розетку бывает включено два прибора
            foreach (FurniturePlan device in house.Plan.Devices.Where(d => d.Value == point).Select(d => d.Key)) {
                Vector2 plug = GetPlug(device, point, house.Position), socket = cell + Vector2.down * SocketShift + aside;
                bool isBehindWall = device.Footprint.yMin > point.Position.y;
                if (IsAtTurn(layer, point)) {
                    // Коробка рядом: шнур идёт ниже неё и поверх кабелей, до самого корпуса
                    plug = Snap(plug + new Vector2(Mathf.Sign(plug.x - socket.x) * TurnCordIn, -TurnCordDrop));
                    PixelLine low = new();
                    low.AddBent(socket + Vector2.down * SocketShift, plug, Vector2.down * TurnCordBend, _config.DeviceCord, CordThickness);
                    view.AddLine(low, "Cord", PointOrder, new Part { Cell = cell, Area = house.Area, IsBehindWall = isBehindWall, GetColor = () => power.IsLive(point.Circuit) ? _config.DeviceCord : _config.DeadCord });
                    AddPlug(view, house, point, cell, plug, power, isBehindWall);
                    continue;
                }

                if (Vector2.Distance(plug, socket) > LongCord) {
                    if (device != point.Device && device.Footprint.width > 1) {
                        // Вторую машину включают посередине, а не у края, где может идти чужой кабель
                        plug.x = house.Position.x + device.Footprint.center.x - 0.5f;
                    }

                    plug.x = FindFreeColumn(view, device, plug.x, socket, plug.y, house.Position);
                    AddFloorCord(view, house, point, cell, socket, plug, power, isBehindWall);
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
        WireCell lead = Join(wires.Get(0f, RunShift), at, WiringPlan.RunHeight, house.Power, load, isAway ? side | back : side);
        lead.IsOverhead = true;
        WireSides run = GetRun(house, cell);
        bool hasVertical = (run & Vertical) != 0, hasHorizontal = (run & Horizontal) != 0;
        Vector2 box = isAcross ? new Vector2(hasVertical ? wires.Lane : 0f, hasVertical ? 0f : wires.Lane / 2f) : new Vector2(hasHorizontal ? 0f : wires.Lane / 2f, hasHorizontal ? wires.Lane : 0f);
        if (isAcross && hasVertical && !hasHorizontal && IsBoxBeside(wires.View, at + Vector2.up * (WiringPlan.RunHeight + RunShift) + box)) {
            // Рядом коробка общего стояка: своя стоит вплотную к своему кабелю с другой стороны
            box.x *= 2f;
        }

        if (!isAway && (isAcross ? hasVertical : hasHorizontal) && lead.Sides == side) {
            // Отвод начинается у кабеля, а не с середины стены
            const int middle = 16, all = 32;
            int from = Mathf.RoundToInt(Mathf.Abs(wires.Lane) * all);
            (lead.CutSides, lead.IsCutUp) = (side, !isAcross);
            (lead.CutFrom, lead.CutTo) = step.x + step.y > 0 ? (middle + from, all) : (0, middle - from);
        }

        AddBox(wires, at, box, load);
        if (hasVertical && hasHorizontal) {
            ReachLead(wires, at, isAcross ? run & Vertical : run & Horizontal, load);
        }

        WireSides end = wires.Lane < 0f ? WireSides.Up : WireSides.Down;
        if (isAcross && run == end) {
            // Кабель кончается на высоте отвода, а не там, где его собственная середина
            const int center = 16, half = 3, size = 32;
            WireCell last = Join(wires.Runs, at, WiringPlan.RunHeight, house.Power, load, WireSides.None);
            (last.CutSides, last.IsCutUp) = (end, true);
            int aside = Mathf.RoundToInt(Mathf.Abs(wires.Lane) * size);
            (last.CutFrom, last.CutTo) = end == WireSides.Up ? (center + aside - half, size) : (0, center - aside + half);
        } else if (isAcross && wires.Lane != 0f && run is WireSides.Up or WireSides.Down) {
            // Наоборот, до отвода не достаёт
            const int center = 16, size = 32;
            int aside = Mathf.RoundToInt(Mathf.Abs(wires.Lane) * size);
            WireCell last = Join(wires.Runs, at, WiringPlan.RunHeight, house.Power, load, WireSides.None);
            (last.Sides, last.CutSides, last.IsCutUp) = (Vertical, Vertical, true);
            (last.CutFrom, last.CutTo) = run == WireSides.Up ? (center - aside, size) : (0, center + aside);
        }
    }

    // На углу кабель сворачивает на своей дорожке и до коробки посередине клетки может не дойти
    private static void ReachLead(WireLayers wires, Vector2Int at, WireSides side, Circuits load) {
        const int center = 16, size = 32, bend = 6;
        if (side is Horizontal or Vertical) {
            return;
        }

        Vector2Int step = GetStep(side);
        int gap = Mathf.RoundToInt(wires.Lane * (step.x + step.y) * size);
        if (gap <= 0) {
            return;
        }

        bool isUp = step.y != 0;
        WireCell piece = Join(wires.Get(isUp ? wires.Lane : 0f, isUp ? RunShift : wires.Lane + RunShift), at, WiringPlan.RunHeight, wires.House.Power, load, side);
        (piece.CutSides, piece.IsCutUp, piece.IsBare) = (side, isUp, true);
        (piece.CutFrom, piece.CutTo) = step.x + step.y > 0 ? (center, Mathf.Min(center + gap + bend, size)) : (Mathf.Max(center - gap - bend, 0), center);
    }

    // Кабель квартиры выходит из щита на площадке рядом с тем, который в него приходит
    private void AddFeeder(WireLayers wires, Vector2Int cell) {
        HouseWires house = wires.House;
        WirePoint board = house.House.Wiring.Points.Find(p => p.Position == cell && p.Type == WirePointType.FloorBoard);
        if (board == null) {
            return;
        }

        WireSides run = GetRun(house, cell), along = run & Horizontal;
        int height = Mathf.RoundToInt(board.Height);
        Vector2Int source = cell + house.Position;
        if (along == WireSides.None) {
            HouseWires passing = GetPassing(wires.View, cell);
            if (house == passing) {
                AddSideFeeder(wires, source, height, run);
                return;
            }

            AddColumn(wires, source, wires.Lane, Circuits.Street, height);
            float aside = wires.Lane - GetBoardAside(wires.View, cell);
            if (Mathf.Abs(aside) > BoardHalf) {
                // Щит уже пучка: кабель сворачивает к нему сбоку, выше отвода от того, что идёт мимо
                const int center = 16, size = 32, bend = 8;
                WireCell end = Join(wires.Get(wires.Lane, 0f), source, height, house.Power, Circuits.Street, WireSides.None);
                (end.CutSides, end.IsCutUp, end.CutFrom, end.CutTo) = (WireSides.Up, true, center + bend + Mathf.RoundToInt(UpperFeederShift * size), size);
                Join(wires.Get(wires.Lane, UpperFeederShift), source, height, house.Power, Circuits.Street, WireSides.Up | (aside > 0f ? WireSides.Left : WireSides.Right));
            }

            return;
        }

        if (wires.Lane == 0f) {
            AddColumn(wires, source, 0f, Circuits.Street, height);
            return;
        }

        float shift = GetSlot(wires.View, house, cell);
        AddKnee(wires, source, run, shift, Circuits.Street, height);
        if (along == Horizontal) {
            // Кабель идёт дальше в обе стороны, спуск к щиту отходит от него в коробке
            AddBox(wires, source, new Vector2(shift, wires.Lane), Circuits.Street);
        }

        if (Mathf.Abs(shift) > FeederShift * 1.5f) {
            // Щит уже: крайний кабель спускается рядом и входит в него сбоку, следующий за ним чуть ниже
            float lower = Mathf.Abs(shift) > FeederShift * 2.5f ? SideFeederShift : 0f;
            Join(wires.Get(shift, lower), source, height, house.Power, Circuits.Street, WireSides.Up | (shift > 0f ? WireSides.Left : WireSides.Right));
        }
    }

    // Кабель у щита кончается и сворачивает к нему коленом, в shift от середины. Если он идёт дальше, к щиту от него только спуск
    private static void AddKnee(WireLayers wires, Vector2Int source, WireSides run, float shift, Circuits load, int height) {
        WireSides along = run & Horizontal;
        AddColumn(wires, source, shift, load, height);
        if (along == Horizontal || (run & Vertical) != 0) {
            return;
        }

        Join(wires.Get(shift, wires.Lane + RunShift), source, WiringPlan.RunHeight, wires.House.Power, load, along);
        float gap = along == WireSides.Right ? wires.Lane - shift : shift - wires.Lane;
        WireCell end = Join(wires.Runs, source, WiringPlan.RunHeight, wires.House.Power, load, WireSides.None);
        if (gap <= 0f && end.Sides == along) {
            end.Sides = WireSides.None;
        } else if (gap < 2f / 32f && end.Sides == along) {
            // Колено рисует почти весь кусок сам, от кабеля остаётся край: без него на границе клетки щель в пиксель
            const int edge = 6, size = 32;
            end.CutSides = along;
            (end.CutFrom, end.CutTo) = along == WireSides.Right ? (size - edge, size) : (0, edge);
        }
    }

    // На сколько от середины щита входит в него кабель квартиры: слева те, что уходят влево, справа — вправо, посередине общий.
    // Верхние ближе к середине, тогда они не пересекают нижние
    private static float GetSlot(StoreyView view, HouseWires house, Vector2Int cell) {
        WireSides along = GetSlotSide(house, cell);
        int inner = view.Owners.Cast<HouseWires>().Count(o => o != house && o.Flat != 0 && o.Plan.Feeder == cell && (GetRun(o, cell) & Horizontal) != 0 && GetSlotSide(o, cell) == along && (o.Lane > house.Lane || o.Lane == house.Lane && o.Flat < house.Flat));
        return (along == WireSides.Right ? 1f : -1f) * FeederShift * (inner + 1) + GetBoardAside(view, cell);
    }

    // Тот, что идёт в обе стороны, входит со стороны своей дорожки
    private static WireSides GetSlotSide(HouseWires house, Vector2Int cell) {
        WireSides along = GetRun(house, cell) & Horizontal;
        return along is WireSides.Left or WireSides.Right ? along : house.Lane > 0 ? WireSides.Right : WireSides.Left;
    }

    // На боковой стене щит сдвинут от кабеля, который идёт мимо него дальше, иначе кажется, что кабель проходит щит насквозь
    private static float GetBoardAside(StoreyView view, Vector2Int cell) => GetPassing(view, cell) is { } passing ? GetLaneShift(passing, LaneShift) - Mathf.Sign(passing.Lane) * BoardShift : 0f;

    private static HouseWires GetPassing(StoreyView view, Vector2Int cell) {
        List<HouseWires> passing = view.Owners.Cast<HouseWires>().Where(o => o.Lane != 0 && o.Plan.Feeder == cell && (GetRun(o, cell) & Horizontal) == 0 && (GetRun(o, cell) & WireSides.Down) != 0).ToList();
        return passing.Count == 1 ? passing[0] : null;
    }

    // Кабель идёт по стене мимо щита и подключён к нему коротким отводом сбоку
    private void AddSideFeeder(WireLayers wires, Vector2Int source, int height, WireSides run) {
        const int center = 16, half = 3, size = 32;
        HouseWires house = wires.House;
        int lane = Mathf.RoundToInt(wires.Lane * size), tap = Mathf.RoundToInt(SideFeederShift * size), row = Mathf.RoundToInt(RunShift * size);
        Join(wires.Get(wires.Lane, SideFeederShift), source, height, house.Power, Circuits.Street, lane > 0 ? WireSides.Left : WireSides.Right);
        if (run == WireSides.Down) {
            // Выше отвода кабеля нет
            for (int i = 0; i <= WiringPlan.RunHeight; i++) {
                WireCell wire = wires.Runs.Cells.Values.Cast<WireCell>().FirstOrDefault(w => w.Source == source + Vector2Int.down * i);
                int above = row + lane + size * (WiringPlan.RunHeight - height - i) - tap, to = Mathf.Clamp(center - above + half, 0, size);
                if (wire == null || (wire.Sides & Horizontal) != 0) {
                    break;
                }

                if (to < size) {
                    wire.Sides = to == 0 ? WireSides.None : Vertical;
                    (wire.CutSides, wire.IsCutUp, wire.CutFrom, wire.CutTo) = (Vertical, true, 0, to);
                }
            }
        }

        Vector2 box = source + new Vector2(wires.Lane, height + SideFeederShift);
        wires.View.Boxes.Add(box);
        wires.View.AddIcon(_smallBox.sprite, box, new Part { Cell = source, Area = house.Area, GetColor = () => house.Power.IsLive(Circuits.Street) ? Color.white : _config.Dead });
    }

    // Спуск к прибору. От кабеля вдоль стены он отходит ровно над прибором, а в боковой стене сливается с этим кабелем
    private void AddDropTo(WireLayers wires, Vector2Int cell, WireSides around, Circuits load, int height, bool isPair, bool isBeside, bool isSocket) {
        HousePower power = wires.House.Power;
        if ((around & Horizontal) == 0) {
            WireCell end = AddDrop(wires, cell, power, load, height);
            if (wires.Lane == 0f) {
                end.IsPlug = isSocket;
            } else {
                end.Hook = wires.Lane > 0f ? WireSides.Left : WireSides.Right;
                end.Sides |= end.Hook;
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
        Vector2Int position = point.Position, source = position + house.Position;
        int last = GetLoop(house, point);
        if (last == 0) {
            return;
        }

        for (int i = 0; i < last; i++) {
            wires.Runs.Cells.Remove(GetScreenCell(source + Vector2Int.down * i, WiringPlan.RunHeight));
            wires.Drops.Cells.Remove(GetScreenCell(source, WiringPlan.RunHeight - i));
        }

        if (IsFromBelow(wires, point)) {
            // Розетка сидит на самом конце кабеля, выше неё ничего нет
            const int end = 14;
            wires.Runs.Cells.Remove(GetScreenCell(source + Vector2Int.down * last, WiringPlan.RunHeight));
            wires.Drops.Cells.Remove(GetScreenCell(source, WiringPlan.RunHeight - last));
            WireCell below = (WireCell)wires.Runs.Cells[GetScreenCell(source + Vector2Int.down * (last + 1), WiringPlan.RunHeight)];
            if (below.Sides == Vertical) {
                (below.CutSides, below.IsCutUp, below.CutFrom, below.CutTo) = (Vertical, true, 0, end);
            }

            return;
        }

        Vector2Int turn = position + Vector2Int.down * last;
        wires.Runs.Cells[GetScreenCell(turn + house.Position, WiringPlan.RunHeight)].Sides &= ~WireSides.Up;
        // На верхней дорожке магистраль дальше от спуска, и до неё нужен ещё кусок
        if (wires.Lane <= 0f) {
            wires.Drops.Cells[GetScreenCell(source, WiringPlan.RunHeight - last)].Sides &= ~WireSides.Up;
        }

        if ((house.Plan.Wires[turn] & Horizontal) != 0) {
            AddBox(wires, turn + house.Position, house.Power, house.Plan.Loads[turn]);
        }
    }

    // Сколько клеток лишней петли над прибором на боковой стене
    private static int GetLoop(HouseWires house, WirePoint point) {
        Vector2Int position = point.Position;
        int height = Mathf.RoundToInt(point.Height), length = 0;
        bool isDevice = point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.WallLamp or WirePointType.Fixed;
        if (!isDevice || height >= WiringPlan.RunHeight || house.Plan.Wires.GetValueOrDefault(position) != WireSides.Down || IsShared(position)) {
            return 0;
        }

        while (length < WiringPlan.RunHeight - height && (length == 0 || (house.Plan.Wires[position + Vector2Int.down * length] == Vertical && !IsShared(position + Vector2Int.down * length)))) {
            length++;
        }

        return length;

        bool IsShared(Vector2Int cell) => house.Plan.Points.Any(p => p != point && p.Position == cell);
    }

    // Кабель поворачивает прямо у розетки, и спуска к ней не остаётся
    private static bool IsAtTurn(WireLayers wires, WirePoint point) {
        return wires.Lane < 0f && !point.IsSeen && (point.Type is WirePointType.Socket or WirePointType.BigSocket) && GetLoop(wires.House, point) == WiringPlan.RunHeight - Mathf.RoundToInt(point.Height);
    }

    // Кабель приходит к розетке на боковой стене снизу и дальше неё не идёт
    private static bool IsFromBelow(WireLayers wires, WirePoint point) {
        int loop = WiringPlan.RunHeight - Mathf.RoundToInt(point.Height);
        return wires.Lane > 0f && !point.IsSeen && (point.Type is WirePointType.Socket or WirePointType.BigSocket) && GetLoop(wires.House, point) == loop && wires.House.Plan.Wires.GetValueOrDefault(point.Position + Vector2Int.down * loop) == Vertical;
    }

    // Отвесный кабель от того, что под потолком, на shift в сторону от середины клетки. Возвращает его нижнюю клетку
    private static WireCell AddColumn(WireLayers wires, Vector2Int cell, float shift, Circuits load, int height) {
        HousePower power = wires.House.Power;
        CellLayer top = wires.Get(shift, wires.Lane + RunShift), column = wires.Get(shift, 0f);
        Join(top, cell, WiringPlan.RunHeight, power, load, WireSides.Down);
        if (wires.Lane >= -LaneShift / 32f) {
            Join(column, cell, WiringPlan.RunHeight, power, load, wires.Lane > 0f ? Vertical : WireSides.Down);
        }

        for (int i = WiringPlan.RunHeight - 1; i >= height; i--) {
            Join(column, cell, i, power, load, i > height ? Vertical : WireSides.Up);
        }

        return Join(column, cell, height, power, load, WireSides.None);
    }

    // Коробка не на дорожке, а там, где от неё отходит другой кабель. shift — от кабеля под потолком на середине клетки
    private void AddBox(WireLayers wires, Vector2Int cell, Vector2 shift, Circuits load) {
        Vector2 place = cell + Vector2.up * (WiringPlan.RunHeight + RunShift) + shift;
        bool isSmall = IsBundle(wires, cell);
        if (IsBoxBeside(wires.View, place, isSmall)) {
            return;
        }

        wires.View.Boxes.Add(place);
        if (isSmall) {
            wires.View.SmallBoxes.Add(place);
        }

        HousePower power = wires.House.Power;
        wires.View.AddIcon((isSmall ? _smallBox : _box).sprite, place, new Part { Cell = cell, Area = wires.House.Area, GetColor = () => power.IsLive(load) ? Color.white : _config.Dead });
    }

    private static bool IsBoxBeside(StoreyView view, Vector2 place, bool isSmall = false) {
        // Две маленькие помещаются на соседних дорожках наискось
        float size = isSmall ? SmallBoxSize : BoxSize;
        return view.Boxes.Any(b => Mathf.Abs(b.x - place.x) < size && Mathf.Abs(b.y - place.y) < size && !(isSmall && view.SmallBoxes.Contains(b) && Mathf.Abs(b.x - place.x) > SmallBoxGap && Mathf.Abs(b.y - place.y) > SmallBoxGap));
    }

    // Рядом в той же стене идут кабели других хозяев или на экране проходит стояк
    private static bool IsBundle(WireLayers wires, Vector2Int source) {
        Vector2Int cell = source - wires.House.Position;
        return wires.View.Owners.Cast<HouseWires>().Any(o => o != wires.House && o.Plan.Wires.ContainsKey(cell)) || wires.House.Flat != 0 && wires.House.House.Wiring.Points.Any(p => p.Type == WirePointType.Riser && p.Position.x == cell.x && p.Position.y >= cell.y && p.Position.y <= cell.y + WiringPlan.RunHeight);
    }

    // От розетки в стене под полом прямыми углами до розетки у прибора
    private void AddFloorCord(StoreyView view, HouseWires house, WirePoint point, Vector2Int cell, Vector2 socket, Vector2 plug, HousePower power, bool isBehindWall) {
        plug = Snap(plug);
        // Кабель уходит от розетки вбок: вверх к ней пришёл спуск, а внизу могут висеть чужие коробки
        Vector2 corner = plug.y > socket.y || Mathf.Abs(plug.x - socket.x) > FreeColumn / 2f ? new Vector2(plug.x, socket.y) : new Vector2(socket.x, plug.y), half = Vector2.one * (StreetThickness / 2 / 32f);
        PixelLine cable = new();
        cable.Add(socket - half, corner - half, 0f, _config.DeviceCord, StreetThickness);
        cable.Add(corner - half, plug - half, 0f, _config.DeviceCord, StreetThickness);
        Color GetCableColor() {
            Color color = power.IsLive(point.Circuit) ? _config.DeviceCord : _config.DeadCord;
            color.a *= HiddenAlpha;
            return color;
        }

        view.AddLine(cable, "FloorCable", LineOrder, new Part { Cell = cell, Area = house.Area, IsBehindWall = isBehindWall, GetColor = GetCableColor });
        AddPlug(view, house, point, cell, plug, power, isBehindWall);
    }

    private void AddPlug(StoreyView view, HouseWires house, WirePoint point, Vector2Int cell, Vector2 plug, HousePower power, bool isBehindWall) {
        // Вилка на самом приборе. Второй значок розетки читался бы ещё одной розеткой
        Vector2Int end = Vector2Int.RoundToInt(plug * 32f);
        PixelLine head = new();
        head.AddPixels(new RectInt(end - Vector2Int.one * PlugHalf, Vector2Int.one * (PlugHalf * 2)).GetCells());
        view.AddLine(head, "Plug", PointOrder, new Part { Cell = cell, Area = house.Area, IsBehindWall = isBehindWall, GetColor = () => power.IsLive(point.Circuit) ? _config.DeviceCord : _config.DeadCord });
    }

    // Где у прибора спустить шнур, чтобы он не лёг на чужой провод: ближайшее к x место не ближе FreeColumn к отвесным кабелям между розеткой и вилкой
    private static float FindFreeColumn(StoreyView view, FurniturePlan device, float x, Vector2 socket, float plugY, Vector2Int position) {
        const float edge = 0.2f, step = 1f / 32f;
        float low = Mathf.Min(socket.y, plugY) - 0.5f, high = Mathf.Max(socket.y, plugY) + 0.5f;
        List<float> busy = new();
        foreach (HouseWires owner in view.Owners.Cast<HouseWires>()) {
            float lane = GetLaneShift(owner, LaneShift);
            foreach (WirePoint point in owner.Plan.Points.Where(p => p.Height < WiringPlan.RunHeight)) {
                AddBusy(point.Position.x, point.Position.y + point.Height, point.Position.y + WiringPlan.RunHeight + 1f);
            }

            foreach (Vector2Int cell in owner.Plan.Wires.Where(w => (w.Value & Vertical) != 0).Select(w => w.Key)) {
                AddBusy(cell.x + lane, cell.y + WiringPlan.RunHeight - 0.5f, cell.y + WiringPlan.RunHeight + 1f);
            }
        }

        float left = position.x + device.Footprint.xMin - 0.5f + edge, right = position.x + device.Footprint.xMax - 0.5f - edge;
        List<float> places = new() { x };
        for (float place = left; place <= right; place += step) {
            places.Add(place);
        }

        return places.OrderByDescending(p => Mathf.Min(FreeColumn, busy.Select(b => Mathf.Abs(b - p)).DefaultIfEmpty(FreeColumn).Min())).ThenBy(p => Mathf.Abs(p - x)).First();

        void AddBusy(float column, float from, float to) {
            if (from + position.y < high && to + position.y > low) {
                busy.Add(column + position.x);
            }
        }
    }

    // Кабели под полом: от ввода к щиту и от него к стоякам. По стене они поднимаются снизу.
    // true — ввод уже повёрнут вверх к щиту
    private bool AddUnder(StoreyView view, HouseWires house, WireLayers wires) {
        Dictionary<Vector2Int, WireSides> under = house.House.Wiring.Under;
        if (under.Count == 0) {
            return false;
        }

        CellLayer layer = view.AddLayer("Under", LineOrder, Vector2.zero, (position, cell) => GetTile(position, (WireCell)cell));
        List<WirePoint> points = house.House.Wiring.Points;
        WirePoint board = points.Find(p => p.Type == WirePointType.MainBoard) ?? points.Find(p => p.Type == WirePointType.Panel);
        HouseInlet inlet = house.House.Inlets.Find(i => i.Kind == NetworkKind.LowVoltage);
        if (inlet == null || board == null) {
            return false;
        }

        AddWay(layer, inlet.Position, board.Position, Circuits.Street);
        bool isTurned = TurnUp(layer, board.Position, Circuits.Street) && Mathf.RoundToInt(board.Height) > 0;
        List<WirePoint> risers = points.Where(p => p.Type == WirePointType.Riser && under.ContainsKey(p.Position)).ToList();
        if (risers.Count == 0) {
            return isTurned;
        }

        // После щита кабель идёт рядом с вводом, а не по нему: иначе кажется, что ток щит обходит
        CellLayer main = view.AddLayer("Under", LineOrder, new Vector2(0f, -MainShift), (position, cell) => GetTile(position, (WireCell)cell));
        risers.ForEach(r => AddWay(main, board.Position, r.Position, Circuits.Main));
        risers.ForEach(r => TurnUp(main, r.Position, Circuits.Main));
        if (!main.Cells.TryGetValue(GetScreenCell(board.Position + house.Position, 0), out LensCell found)) {
            return isTurned;
        }

        WireCell start = (WireCell)found;
        WireSides ways = start.Sides;
        float side = (ways & WireSides.Left) != 0 && (ways & WireSides.Right) == 0 ? -1f : 1f;
        CellLayer rise = wires.Get(side * OutShift, 0f);
        for (int i = 0; i < Mathf.RoundToInt(board.Height); i++) {
            Join(rise, board.Position + house.Position, i, house.Main, Circuits.Main, WireSides.Up);
            Join(rise, board.Position + house.Position, i + 1, house.Main, Circuits.Main, WireSides.Down);
        }

        // Внизу колено, наверху вбок до щита
        const int center = 16, size = 32;
        int aside = Mathf.RoundToInt(OutShift * size);
        WireSides away = side > 0f ? WireSides.Right : WireSides.Left, back = side > 0f ? WireSides.Left : WireSides.Right;
        CellLayer turn = view.AddLayer("Under", LineOrder, new Vector2(side * OutShift, -MainShift), (position, cell) => GetTile(position, (WireCell)cell));
        Join(turn, board.Position + house.Position, 0, house.Main, Circuits.Main, WireSides.Up | ((ways & Horizontal) == 0 ? back : ways & Horizontal));
        Join(rise, board.Position + house.Position, Mathf.RoundToInt(board.Height), house.Main, Circuits.Main, side > 0f ? WireSides.Left : WireSides.Right);

        if ((ways & Horizontal) == 0) {
            start.Sides |= away;
            start.CutSides = start.Sides;
            (start.CutFrom, start.CutTo) = side > 0f ? (0, center + aside) : (center - aside, size);
        } else {
            start.Sides &= ~away;
        }

        return isTurned;

        // Кабель приходит под стену и коленом поворачивает вверх, уже поверх неё
        bool TurnUp(CellLayer line, Vector2Int position, Circuits load) {
            if (!line.Cells.ContainsKey(GetScreenCell(position + house.Position, 0))) {
                return false;
            }

            Join(line, position + house.Position, 0, house.Main, load, WireSides.Up).IsOverhead = false;
            return true;
        }

        void AddWay(CellLayer to, Vector2Int start, Vector2Int end, Circuits load) {
            List<Vector2Int> way = GetWay(under, start, end);
            for (int i = 0; i < way.Count; i++) {
                WireSides sides = (i > 0 ? WireSidesExtensions.GetSide(way[i - 1] - way[i]) : WireSides.None) | (i < way.Count - 1 ? WireSidesExtensions.GetSide(way[i + 1] - way[i]) : WireSides.None);
                Join(to, way[i] + house.Position, 0, house.Main, load, sides).IsOverhead = true;
            }
        }
    }

    // По стене кабели из-под пола или из подвала поднимаются к щиту и стоякам
    private void AddRises(StoreyView view, HouseWires house, WireLayers wires, bool isBoardTurned) {
        List<WirePoint> points = house.House.Wiring.Points;
        WirePoint board = points.Find(p => p.Type == WirePointType.MainBoard) ?? points.Find(p => p.Type == WirePointType.Panel);
        bool hasMains = BasementNetworksPlanner.HasMains(house.House);
        foreach (WirePoint point in points.Where(p => (hasMains || house.House.Wiring.Under.ContainsKey(p.Position)) && (p == board || p.Type == WirePointType.Riser))) {
            Circuits load = point == board ? Circuits.Street : Circuits.Main;
            if (hasMains) {
                Vector2Int foot = house.Position + point.Position;
                view.AddIcon(_config.Riser, foot, new Part { Cell = foot, Area = house.Area, GetColor = () => house.Main.IsLive(load) ? Color.white : _config.Dead }).flipY = true;
            }

            for (int i = 0; i < Mathf.RoundToInt(point.Height); i++) {
                // Нижнюю половину клетки у пола занимает колено
                if (i > 0 || point != board || !isBoardTurned) {
                    Join(wires, point.Position + house.Position, i, house.Main, load, WireSides.Up);
                }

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

            WireCell crossing = IsCorner(wire.Sides) ? drops[(Vector2Int)position].FirstOrDefault(d => d.Source != wire.Source && (d.Sides == Vertical || IsRiserFoot(d) || layers.Lane != 0f && layers.Lane > -LaneShift * 1.5f / 32f && (d.Sides & WireSides.Up) != 0)) : null;
            bool isFork = AllSides.Count(s => (wire.Sides & s) != 0) > 2;
            bool hasBox = (crossing != null || isFork) && AddBox(layers, wire.Source, wire.Power, wire.Load | (crossing?.Load ?? 0));
            // На рисунке развилки коробка большая: в пучке развилку составляют из прямых кусков
            if (isFork && (!hasBox || IsBundle(layers, wire.Source))) {
                WireSides through = (wire.Sides & Horizontal) == Horizontal ? Horizontal : Vertical;
                wire.Branch = wire.Sides & ~through;
                foreach (WireSides side in AllSides.Where(s => (wire.Branch & s) != 0)) {
                    layers.Branches.Cells[position + new Vector3Int(0, 0, Layers * (int)side)] = new WireCell { Source = wire.Source, Power = wire.Power, Load = wire.SideLoads.GetValueOrDefault(side, wire.Load), Sides = side };
                }
            }
        }

        // Стояк кончается у пола, но дальше его продолжает кабель под полом, и поворот под ним тоже не виден
        bool IsRiserFoot(WireCell drop) => drop.Sides == WireSides.Up && layers.House.House.Wiring.Points.Any(p => p.Type == WirePointType.Riser && p.Position + layers.House.Position == drop.Source);

        static bool IsCorner(WireSides sides) => (sides & Vertical) is WireSides.Up or WireSides.Down && (sides & Horizontal) is WireSides.Left or WireSides.Right;
    }

    // false — вплотную уже стоит другая
    private static bool AddBox(WireLayers layers, Vector2Int source, HousePower power, Circuits load) {
        Vector2 place = source + Vector2.up * WiringPlan.RunHeight + new Vector2(layers.Lane, layers.Lane + RunShift);
        bool isSmall = IsBundle(layers, source);
        if (IsBoxBeside(layers.View, place, isSmall)) {
            return false;
        }

        layers.View.Boxes.Add(place);
        if (isSmall) {
            layers.View.SmallBoxes.Add(place);
        }

        layers.Boxes.Cells[GetScreenCell(source, WiringPlan.RunHeight)] = new WireCell { Source = source, Power = power, Load = load, IsSmall = isSmall };
        return true;
    }

    // Шнур приходит к ближнему боку прибора. У стола и тумбы под телевизором прибор посередине, у торшера — подставка
    private static Vector2 GetPlug(FurniturePlan item, WirePoint point, Vector2Int house) {
        const int wide = 3;
        const float edge = 0.3f;
        RectInt device = item.Footprint;
        if (device.width == 1) {
            return house + device.position;
        }

        if (item.Type == FurnitureType.PumpGroup) {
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

        if (sprite == _config.Joint) {
            // Коробка соседней линии уже стоит здесь
            if (IsBoxBeside(view, place)) {
                return;
            }

            view.Boxes.Add(place);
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

    private WireTile GetBox(WireCell cell) {
        bool isLive = cell.Power.IsLive(cell.Load);
        return cell.IsSmall ? isLive ? _smallBox : _deadSmallBox : isLive ? _box : _deadBox;
    }

    private static WireTile CreateBox(Sprite box, Color color) {
        Rect rect = box.rect;
        Vector2 pivot = new(Mathf.Floor(rect.width / 2f) / rect.width, Mathf.Floor(rect.height / 2f) / rect.height);
        return CreateTile(Sprite.Create(box.texture, rect, pivot, box.pixelsPerUnit, 0, SpriteMeshType.FullRect), color);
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
            line = new StreetLine { From = line.From, To = new Vector2(line.To.x, wall.y + HookHeight), Sag = line.Sag, Part = line.Part, House = line.House, Meter = line.Meter };
            AddPieces(line, _config.StreetWire, getColor, false);
        }

        Vector2 top = line.Meter ?? line.To;
        if (top != line.To) {
            AddOnWall(line.To, top);
        }

        AddOnWall(top, new Vector2(top.x, wall.y + MeterTop));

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
        List<WireTile> tiles = CreateTiles(plain, color);
        List<WireTile> hidden = CreateTiles(plain, color, HiddenAlpha);
        int width = Mathf.RoundToInt(_config.PlainRight.rect.width), center = width / 2;
        return new WireTiles {
            Clamped = CreateTiles(_config.Wires, color),
            Plain = tiles,
            HookLeft = CreateCut(tiles[(int)(WireSides.Up | WireSides.Left)], center - LaneShift, width),
            HookRight = CreateCut(tiles[(int)(WireSides.Up | WireSides.Right)], 0, center + LaneShift),
            Hidden = hidden,
            Plug = CreateTile(_config.Plug, color)
        };
    }
}
