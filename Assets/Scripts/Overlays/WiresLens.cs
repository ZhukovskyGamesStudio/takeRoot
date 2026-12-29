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
    private const int FlatShift = 3;

    private const WireSides Vertical = WireSides.Up | WireSides.Down, Horizontal = WireSides.Left | WireSides.Right;

    private class WireCell : LensCell {
        public bool IsOverhead, IsPlug;
        public HousePower Power;
        public Circuits Load;
        public readonly Dictionary<WireSides, Circuits> SideLoads = new();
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

    // Дома, к которым провод уже нарисован от столба или по старой подземной линии
    private readonly HashSet<Vector2Int> _connected;

    public WiresLens(WiresLensConfig config, NetworksLensConfig networks, IFogOfWarService fog, RectInt map, IEnumerable<HouseWires> houses, IReadOnlyList<StreetLine> street, DistrictUtilities utilities) : base("WiresLens", config, fog, map) {
        _config = config;
        _utilities = utilities;
        _live = CreateTiles(Color.white);
        _dead = CreateTiles(config.Dead);
        _deadEnds = AllSides.ToDictionary(s => s, CreateDeadEnd);
        _connected = street.Where(l => l.House != null).Select(l => l.House.Position).ToHashSet();
        AddStoreys(houses);
        AddNetworks(networks, utilities, NetworkKind.LowVoltage, NetworkKind.MidVoltage, NetworkKind.Lighting);
        foreach (StreetLine line in street) {
            AddStreetWire(line);
        }
    }

    protected override void AddStorey(StoreyView view, HouseStorey storey) {
        HouseWires house = (HouseWires)storey;
        Vector2 shift = GetFlatShift(house, FlatShift);
        CellLayer wires = view.AddLayer("Wires", LineOrder, shift, (position, cell) => GetTile(position, (WireCell)cell));
        if (house.HasUnder) {
            AddUnder(view, house, wires);
        }

        AddWires(view, house, wires);
        AddBoxes(view, house, wires);
        AddDeadEnds(view.AddLayer("DeadEnds", CordOrder, shift, (position, cell) => GetDeadEnd(wires, position)), wires);
    }

    // Скобы через клетку, иначе на длинной стене выходит линейка
    private TileBase GetTile(Vector3Int cell, WireCell wire) {
        WireTiles set = wire.Power.IsLive(wire.Load) ? _live : _dead;
        if (wire.IsPlug) {
            return set.Plug;
        }

        List<WireTile> tiles = wire.IsOverhead ? set.Hidden : (cell.x + cell.y) % 2 == 0 ? set.Clamped : set.Plain;
        return tiles[(int)wire.Sides];
    }

    private void AddWires(StoreyView view, HouseWires house, CellLayer layer) {
        foreach ((Vector2Int cell, WireSides sides) in house.Plan.Wires) {
            Circuits load = house.Plan.Loads[cell];
            WireCell wire = Join(layer, cell + house.Position, WiringPlan.RunHeight, house.Power, load, WireSides.None);
            wire.IsOverhead = house.Plan.Overhead.Contains(cell);
            foreach (WireSides side in AllSides.Where(s => (sides & s) != 0)) {
                // К щитку ток идёт весь, а от него только тот, что нужен дальше
                Join(layer, cell + house.Position, WiringPlan.RunHeight, house.Power, load & house.Plan.Loads[cell + GetStep(side)], side);
            }
        }

        foreach (WirePoint point in house.Plan.Points) {
            Vector2Int cell = house.Position + point.Position;
            // Вводной щит питается с улицы, а не от автомата, который в нём стоит
            HousePower power = point.Type == WirePointType.MainBoard ? house.Main : house.Power;
            // На боковой стене спуск сливается с магистралью, и развилку видно только по коробке
            if (point.Height < WiringPlan.RunHeight && (house.Plan.Wires.GetValueOrDefault(point.Position) & WireSides.Down) != 0) {
                AddIcon(view, house, _config.Box, Snap(cell - (Vector2)_config.Box.bounds.center) + Vector2.up * WiringPlan.RunHeight, cell, house.Power, house.Plan.Loads[point.Position]);
            }

            // У фонаря кабель тоже кончается в самом приборе
            bool isSocket = point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.WallLamp;
            if (point.Type == WirePointType.Meter && house.IsFromPole) {
                BypassHook(layer, house, cell, Mathf.RoundToInt(point.Height));
            } else if (house.Plan.Wires.ContainsKey(point.Position)) {
                AddDrop(layer, cell, house.Power, point.Circuit, Mathf.RoundToInt(point.Height)).IsPlug = isSocket;
            }

            if (point.Type == WirePointType.Meter && !_connected.Contains(house.Position)) {
                AddRiseToMeter(view, house, cell);
            }

            AddPoint(view, house, point, cell, power);
            if (point.Device != null) {
                Vector2 plug = GetPlug(point, house.Position), socket = cell + Vector2.down * SocketShift;
                // Если прибор точно за розеткой, провисание не видно, и шнур выгнут вбок
                Vector2 bend = Mathf.Abs(plug.x - cell.x) < CordBend ? Vector2.right * CordBend : Vector2.down * 0.2f;
                PixelLine cord = new();
                cord.AddBent(socket, plug, bend, _config.DeviceCord, CordThickness);
                Color GetCordColor() => power.IsLive(point.Circuit) ? _config.DeviceCord : _config.DeadCord;
                view.AddLine(cord, "Cord", CordOrder, new Part { Cell = cell, Area = house.Area, IsBehindWall = point.Device.Footprint.yMin > point.Position.y, GetColor = GetCordColor });
            }
        }
    }

    // Кабели под полом: от ввода к щиту и от него к стоякам. По стене они поднимаются снизу
    private void AddUnder(StoreyView view, HouseWires house, CellLayer wires) {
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

    // На боковой стене спуск с дальней клетки ложится на угол ближней. Рисунки угла и прямого кабеля не совпадают, и стык закрывает коробка
    private void AddBoxes(StoreyView view, HouseWires house, CellLayer wires) {
        foreach (IGrouping<Vector2Int, WireCell> place in wires.Cells.GroupBy(c => (Vector2Int)c.Key, c => (WireCell)c.Value).Where(g => g.Count() > 1)) {
            WireCell corner = place.FirstOrDefault(c => !c.IsOverhead && IsCorner(c.Sides));
            WireCell straight = place.FirstOrDefault(c => !c.IsOverhead && c != corner && c.Sides is Vertical or Horizontal);
            if (corner != null && straight != null) {
                AddIcon(view, house, _config.Box, Snap(place.Key - (Vector2)_config.Box.bounds.center), corner.Source, corner.Power, corner.Load | straight.Load);
            }
        }

        static bool IsCorner(WireSides sides) => (sides & Vertical) is WireSides.Up or WireSides.Down && (sides & Horizontal) is WireSides.Left or WireSides.Right;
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

    private void AddPoint(StoreyView view, HouseWires house, WirePoint point, Vector2Int cell, HousePower power) {
        Sprite sprite = GetSprite(point.Type);
        // Розетки, щиток и счётчик — ровно там, где они висят, остальное — на самом проводе
        bool isItem = point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.Panel or WirePointType.Meter;
        Vector2 place = isItem ? cell + Vector2.down * WallItemShift : Snap(cell - (Vector2)sprite.bounds.center) + Vector2.up * (point.Type == WirePointType.WallLamp ? point.Height : Mathf.Round(point.Height));
        AddIcon(view, house, sprite, place, cell, power, point.Circuit);
    }

    private void AddIcon(StoreyView view, HouseWires house, Sprite sprite, Vector2 position, Vector2Int cell, HousePower power, Circuits load) {
        view.AddIcon(sprite, position, new Part { Cell = cell, Area = house.Area, GetColor = () => power.IsLive(load) ? Color.white : _config.Dead });
    }

    // Спуск по стене из-под потолка. Возвращает его нижнюю клетку
    private static WireCell AddDrop(CellLayer layer, Vector2Int cell, HousePower power, Circuits load, int height) {
        for (int i = WiringPlan.RunHeight; i > height; i--) {
            Join(layer, cell, i, power, load, WireSides.Down);
            Join(layer, cell, i - 1, power, load, WireSides.Up);
        }

        return Join(layer, cell, height, power, load, WireSides.None);
    }

    // Над счётчиком висит крюк с проводом от столба, поэтому домашний кабель выходит из ящика вбок и поднимается рядом
    private static void BypassHook(CellLayer layer, HouseWires house, Vector2Int cell, int height) {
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
