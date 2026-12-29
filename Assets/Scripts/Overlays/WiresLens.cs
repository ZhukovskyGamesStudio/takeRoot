using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;
using WireTile = UnityEngine.Tilemaps.Tile;

// Линза проводов: всё вокруг темнеет, а поверх видно проводку внутри стен. Только там, где свои уже побывали
public class WiresLens : HouseLens {
    // Насколько у навесных предметов рисунок ниже середины клетки
    private const float WallItemShift = 0.28f;

    // Середина розетки ниже середины клетки
    private const float SocketShift = 0.22f;

    // Ящик счётчика и крюк над ним, от середины клетки
    private const float MeterBottom = 1.6f, MeterTop = 3f, HookHeight = 4f;
    private const int CordThickness = 2;
    private const float CordBend = 0.22f;

    // Цвет зависит от того, есть ли ток
    private class WirePart : Part {
        // null — провод на улице, под током всегда
        public HousePower Power;
        public Circuits Load;
        public Color Color, DeadColor;
        private bool _isDead;

        public override void Repaint() {
            bool isDead = Power?.IsLive(Load) == false;
            if (isDead != _isDead) {
                _isDead = isDead;
                Paint(Renderer, isDead ? DeadColor : Color);
            }
        }
    }

    private class WireCell {
        // Чей это провод: по этой клетке решается, виден ли он
        public Vector2Int Source;
        public RectInt Area;
        public WireSides Sides;
        public bool IsOverhead, IsPlug;
        public HousePower Power;
        public Circuits Load;
        public readonly Dictionary<WireSides, Circuits> SideLoads = new();
        public TileBase Shown;
        public WireSides ShownEnds;
    }

    // Рисунки кабеля одного цвета: со скобой, без неё, по потолку и конец в розетке
    private class WireTiles {
        public List<WireTile> Clamped, Plain, Overhead;
        public WireTile Plug;
    }

    private readonly WiresLensConfig _config;
    private readonly Tilemap _wires, _ends;
    private readonly WireTiles _live, _dead;
    private readonly Dictionary<WireSides, WireTile> _deadEnds;

    // Клетка на экране, а третье число разделяет провода разных стен: они перекрываются, но не соединены
    private readonly Dictionary<Vector3Int, WireCell> _cells = new();

    public WiresLens(WiresLensConfig config, IFogOfWarService fog, RectInt map, IEnumerable<HouseWires> houses, IEnumerable<StreetLine> street) : base("WiresLens", config, fog, map) {
        _config = config;
        _live = CreateTiles(Color.white);
        _dead = CreateTiles(config.Dead);
        _deadEnds = AllSides.ToDictionary(s => s, CreateDeadEnd);
        _wires = CreateTilemap("Wires", LineOrder);
        _ends = CreateTilemap("DeadEnds", CordOrder);
        foreach (HouseWires house in houses) {
            AddWalls(house);
            AddHouse(house);
        }

        foreach (StreetLine line in street) {
            AddStreetWire(line);
        }

        SetActive(false);
    }

    protected override void RefreshLines() {
        foreach ((Vector3Int cell, WireCell wire) in _cells) {
            TileBase tile = IsShown(wire.Source, wire.Area) ? GetTile(cell, wire) : null;
            if (tile != wire.Shown) {
                wire.Shown = tile;
                _wires.SetTile(cell, tile);
            }

            WireSides ends = tile == null ? WireSides.None : GetDeadEnds(wire);
            if (ends != wire.ShownEnds) {
                wire.ShownEnds = ends;
                foreach (WireSides side in AllSides) {
                    _ends.SetTile(new Vector3Int(cell.x, cell.y, cell.z + Layers * (int)side), (ends & side) != 0 ? _deadEnds[side] : null);
                }
            }
        }
    }

    // Скобы через клетку, иначе на длинной стене выходит линейка
    private TileBase GetTile(Vector3Int cell, WireCell wire) {
        WireTiles set = wire.Power.IsLive(wire.Load) ? _live : _dead;
        if (wire.IsPlug) {
            return set.Plug;
        }

        List<WireTile> tiles = wire.IsOverhead ? set.Overhead : (cell.x + cell.y) % 2 == 0 ? set.Clamped : set.Plain;
        return tiles[(int)wire.Sides];
    }

    private void AddHouse(HouseWires house) {
        foreach ((Vector2Int cell, WireSides sides) in house.Plan.Wires) {
            Circuits load = house.Plan.Loads[cell];
            WireCell wire = Join(cell + house.Position, WiringPlan.RunHeight, house, load, WireSides.None);
            wire.IsOverhead = house.Plan.Overhead.Contains(cell);
            foreach (WireSides side in AllSides.Where(s => (sides & s) != 0)) {
                // К щитку ток идёт весь, а от него только тот, что нужен дальше
                Join(cell + house.Position, WiringPlan.RunHeight, house, load & house.Plan.Loads[cell + GetStep(side)], side);
            }
        }

        foreach (WirePoint point in house.Plan.Points) {
            Vector2Int cell = house.Position + point.Position;
            // На боковой стене спуск сливается с магистралью, и развилку видно только по коробке
            if (point.Height < WiringPlan.RunHeight && (house.Plan.Wires.GetValueOrDefault(point.Position) & WireSides.Down) != 0) {
                AddIcon(new WirePoint { Height = WiringPlan.RunHeight, Circuit = house.Plan.Loads[point.Position] }, _config.Box, cell, house);
            }

            // У фонаря кабель тоже кончается в самом приборе
            bool isSocket = point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.WallLamp;
            if (point.Type == WirePointType.Meter && house.IsFromPole) {
                BypassHook(house, cell, Mathf.RoundToInt(point.Height));
            } else {
                AddDrop(cell, house, point.Circuit, Mathf.RoundToInt(point.Height)).IsPlug = isSocket;
            }

            AddIcon(point, GetSprite(point.Type), cell, house);
            if (point.Device != null) {
                Vector2 plug = GetPlug(point, house.Position), socket = cell + Vector2.down * SocketShift;
                // Если прибор точно за розеткой, провисание не видно, и шнур выгнут вбок
                Vector2 bend = Mathf.Abs(plug.x - cell.x) < CordBend ? Vector2.right * CordBend : Vector2.down * 0.2f;
                PixelLine cord = new();
                cord.AddBent(socket, plug, bend, _config.DeviceCord, CordThickness);
                AddPart(new WirePart { Cell = cell, Area = house.Area, Power = house.Power, Load = point.Circuit, Color = _config.DeviceCord, DeadColor = _config.DeadCord, IsBehindWall = point.Device.Footprint.yMin > point.Position.y, Renderer = CreateLine(cord, "Cord", CordOrder) });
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

    private void AddIcon(WirePoint point, Sprite sprite, Vector2Int cell, HouseWires house) {
        SpriteRenderer icon = CreateIcon(sprite);
        // Розетки, щиток и счётчик — ровно там, где они висят, остальное — на самом проводе
        bool isItem = sprite != _config.Box && point.Type is WirePointType.Socket or WirePointType.BigSocket or WirePointType.Panel or WirePointType.Meter;
        icon.transform.position = isItem ? cell + Vector2.down * WallItemShift : Snap(cell - (Vector2)icon.sprite.bounds.center) + Vector2.up * (point.Type == WirePointType.WallLamp ? point.Height : Mathf.Round(point.Height));
        AddPart(new WirePart { Cell = cell, Area = house.Area, Power = house.Power, Load = point.Circuit, Color = Color.white, DeadColor = _config.Dead, Renderer = icon });
    }

    // Спуск по стене из-под потолка. Возвращает его нижнюю клетку
    private WireCell AddDrop(Vector2Int cell, HouseWires house, Circuits load, int height) {
        for (int i = WiringPlan.RunHeight; i > height; i--) {
            Join(cell, i, house, load, WireSides.Down);
            Join(cell, i - 1, house, load, WireSides.Up);
        }

        return Join(cell, height, house, load, WireSides.None);
    }

    // Над счётчиком висит крюк с проводом от столба, поэтому домашний кабель выходит из ящика вбок и поднимается рядом
    private void BypassHook(HouseWires house, Vector2Int cell, int height) {
        const Circuits load = Circuits.Street;
        WireCell run = Join(cell, WiringPlan.RunHeight, house, load, WireSides.None);
        bool isLeftWall = IsWall(Vector2Int.left), isRightWall = IsWall(Vector2Int.right);
        WireSides walls = (isLeftWall ? WireSides.Left : WireSides.None) | (isRightWall ? WireSides.Right : WireSides.None);
        // Лучше туда, куда кабель и так идёт
        WireSides sides = (run.Sides & walls) != WireSides.None ? run.Sides & walls : walls;
        WireSides aside = (sides & WireSides.Left) != 0 ? WireSides.Left : sides & WireSides.Right;
        if (aside == WireSides.None) {
            AddDrop(cell, house, load, height);
            return;
        }

        Vector2Int next = cell + (aside == WireSides.Left ? Vector2Int.left : Vector2Int.right);
        WireSides back = aside == WireSides.Left ? WireSides.Right : WireSides.Left;
        Join(cell, height, house, load, aside);
        Join(cell, WiringPlan.RunHeight, house, load, aside);
        Join(next, WiringPlan.RunHeight, house, load, back);
        AddDrop(next, house, load, height).Sides |= back;
        // Кабель здесь кончался, и над счётчиком он больше не нужен
        if (run.Sides == aside) {
            run.Sides = WireSides.None;
            Join(next, WiringPlan.RunHeight, house, load, WireSides.None).Sides &= ~back;
        }

        bool IsWall(Vector2Int step) => house.House.Walls.Contains(cell - house.Position + step);
    }

    private WireCell Join(Vector2Int source, int height, HouseWires house, Circuits load, WireSides sides) {
        Vector3Int cell = new(source.x, source.y + height, source.y % Layers);
        if (!_cells.TryGetValue(cell, out WireCell wire)) {
            _cells[cell] = wire = new WireCell { Source = source, Area = house.Area, Power = house.Power };
        }

        wire.Sides |= sides;
        wire.Load |= load;
        foreach (WireSides side in AllSides.Where(s => (sides & s) != 0)) {
            wire.SideLoads[side] = wire.SideLoads.GetValueOrDefault(side) | load;
        }

        return wire;
    }

    // Ветки без тока, которые отходят от живого провода. Тёмные они сразу от коробки
    private static WireSides GetDeadEnds(WireCell wire) {
        WireSides ends = WireSides.None;
        if (wire.IsOverhead || !wire.Power.IsLive(wire.Load)) {
            return ends;
        }

        foreach ((WireSides side, Circuits load) in wire.SideLoads) {
            if ((wire.Sides & side) != 0 && !wire.Power.IsLive(load)) {
                ends |= side;
            }
        }

        return ends;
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
        WirePoint meter = line.House?.Plan.Wiring.Points.Find(p => p.Type == WirePointType.Meter);
        if (meter == null) {
            AddPieces(line, _config.StreetWire);
            return;
        }

        Vector2Int wall = line.House.Position + meter.Position;
        if (line.IsUnderground) {
            AddPieces(line, _config.StreetWire);
            // Последний кусок приходит под стену, оттуда труба поднимается к ящику
            if (line.To == wall) {
                AddOnWall(line.To, wall + Vector2.up * MeterBottom);
            }

            return;
        }

        if (meter.IsSeen) {
            AddPieces(line, _config.StreetWire);
        } else {
            // Улица за домом: пока крыша цела, провод уходит за неё, а без крыши видно, как он приходит к задней стене
            AddPieces(line, _config.StreetWire, true);
            line = new StreetLine { From = line.From, To = new Vector2(line.To.x, wall.y + HookHeight), Sag = line.Sag, Part = line.Part, House = line.House };
            AddPieces(line, _config.StreetWire, false);
        }

        AddOnWall(line.To, new Vector2(line.To.x, wall.y + MeterTop));

        void AddOnWall(Vector2 from, Vector2 to) {
            PixelLine wire = new();
            wire.Add(from, to, 0f, _config.StreetWire, StreetThickness);
            AddPart(new Part { Cell = wall, Area = line.House.Area, Renderer = CreateLine(wire, "StreetWire", StreetOrder) });
        }
    }

    private Sprite GetSprite(WirePointType type) {
        return type switch {
            WirePointType.Meter => _config.Meter,
            WirePointType.Panel => _config.Panel,
            WirePointType.Socket => _config.Socket,
            WirePointType.BigSocket => _config.BigSocket,
            WirePointType.Lamp or WirePointType.WallLamp => _config.Lamp,
            WirePointType.Riser => _config.Riser,
            _ => _config.Joint
        };
    }

    private WireTiles CreateTiles(Color color) {
        List<Sprite> plain = _config.Wires.ToList();
        plain[(int)(WireSides.Up | WireSides.Down)] = _config.PlainUp;
        plain[(int)(WireSides.Left | WireSides.Right)] = _config.PlainRight;
        Color overhead = color;
        overhead.a *= HiddenAlpha;
        return new WireTiles {
            Clamped = _config.Wires.Select(s => CreateTile(s, color)).ToList(),
            Plain = plain.Select(s => CreateTile(s, color)).ToList(),
            Overhead = plain.Select(s => CreateTile(s, overhead)).ToList(),
            Plug = CreateTile(_config.Plug, color)
        };
    }
}
