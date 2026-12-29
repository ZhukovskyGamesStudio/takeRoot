using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using UnityEngine.Tilemaps;
using PipeTile = UnityEngine.Tilemaps.Tile;

// Линза воды: сухие трубы темнее, перекрытые краны жёлтые. Холодная и горячая трубы внутри стен, краны, котёл, стояки и водопровод под улицей
public class PipesLens : HouseLens {
    // Насколько у навесных предметов рисунок ниже середины клетки
    private const float WallItemShift = 0.28f;
    private const int HoseThickness = 2;

    // Ближе этого кран и так у самого смесителя
    private const float MinHose = 0.45f;

    // Холодный кран ниже горячего: иначе один шланг прячется под чужим краном
    private const float ColdTapDrop = 6f / 32f;
    private const float HoseBend = 0.12f;

    // Тёмная труба теряется на полу раньше яркой
    private const float DryHiddenAlpha = 0.75f;

    // Концы двух шлангов у смесителя не сливаются
    private static readonly Vector2 HoseEnd = new(2f / 32f, -2f / 32f);

    // Трубы рядом: горячая выше холодной, а где они идут вверх, левее
    private static readonly Vector2 ColdShift = new(4f / 32f, -4f / 32f);

    private class Pipes {
        public Vector2 Shift;
        public Color Color, DryColor;
        public Tilemap Tilemap;
        public PipeTiles Full, Dry;

        // Третье число разделяет трубы разных стен: на экране они перекрываются, но не соединены
        public readonly Dictionary<Vector3Int, PipeCell> Cells = new();
    }

    private class PipeTiles {
        public List<PipeTile> Clamped, Plain, UnderFloor;
    }

    // Цвет зависит от того, есть ли вода и открыт ли кран
    private class PipePart : Part {
        public Func<Color> GetColor;
        private Color? _shown;

        public override void Repaint() {
            Color color = GetColor();
            if (color != _shown) {
                _shown = color;
                Paint(Renderer, color);
            }
        }
    }

    private class PipeCell {
        // Чья это труба: по этой клетке решается, видна ли она
        public Vector2Int Source;
        public RectInt Area;
        public HouseWater Water;
        public WireSides Sides;
        public bool IsUnderFloor;
        public TileBase Shown;
    }

    private readonly PipesLensConfig _config;
    private readonly Pipes _cold, _hot;

    public PipesLens(PipesLensConfig config, IFogOfWarService fog, RectInt map, IEnumerable<HousePipes> houses, IEnumerable<StreetLine> street) : base("PipesLens", config, fog, map) {
        _config = config;
        _cold = CreatePipes("Cold", ColdShift, config.Cold);
        _hot = CreatePipes("Hot", -ColdShift, config.Hot);
        foreach (HousePipes house in houses) {
            AddWalls(house);
            AddHouse(house);
        }

        foreach (StreetLine line in street) {
            // Кусок под самим домом видно вместе с комнатами, а не с улицей
            bool isInHouse = line.House != null && line.House.Area.Contains(Vector2Int.RoundToInt(line.To));
            StreetLine shifted = new() { From = line.From + ColdShift, To = line.To + ColdShift, Part = line.Part, House = line.House, IsUnderground = line.IsUnderground };
            AddPieces(shifted, config.Street, null, isInHouse);
        }

        SetActive(false);
    }

    protected override void RefreshLines() {
        foreach (Pipes pipes in new[] { _cold, _hot }) {
            foreach ((Vector3Int cell, PipeCell pipe) in pipes.Cells) {
                TileBase tile = IsShown(pipe.Source, pipe.Area) ? GetTile(pipes, cell, pipe) : null;
                if (tile != pipe.Shown) {
                    pipe.Shown = tile;
                    pipes.Tilemap.SetTile(cell, tile);
                }
            }
        }
    }

    // Крепления через клетку, как у проводов
    private TileBase GetTile(Pipes pipes, Vector3Int cell, PipeCell pipe) {
        PipeTiles set = HasWater(pipes, pipe.Water) ? pipes.Full : pipes.Dry;
        List<PipeTile> tiles = pipe.IsUnderFloor ? set.UnderFloor : (cell.x + cell.y) % 2 == 0 ? set.Clamped : set.Plain;
        return tiles[(int)pipe.Sides];
    }

    private bool HasWater(Pipes pipes, HouseWater water) => pipes == _hot ? water.HasHot : water.HasCold;

    private void AddHouse(HousePipes house) {
        AddRuns(house, house.Plan.Cold, _cold);
        AddRuns(house, house.Plan.Hot, _hot);
        foreach (PipePoint point in house.Plan.Points) {
            if (point.HasCold && house.Plan.Cold.ContainsKey(point.Position)) {
                AddPoint(house, point, _cold);
            }

            if (point.HasHot && house.Plan.Hot.ContainsKey(point.Position)) {
                AddPoint(house, point, _hot);
            }

            Vector2Int cell = house.Position + point.Position;
            switch (point.Type) {
                case PipePointType.Boiler:
                    AddIcon(_config.Boiler, cell + Vector2.down * WallItemShift, cell, house, () => GetValveColor(house.Water.Boiler, Color.white));
                    break;
                case PipePointType.Meter:
                    AddMeter(house, cell, house.Plan.Cold[point.Position]);
                    break;
            }
        }
    }

    private void AddRuns(HousePipes house, Dictionary<Vector2Int, WireSides> runs, Pipes pipes) {
        foreach ((Vector2Int cell, WireSides sides) in runs) {
            Join(house, pipes, cell, 0, sides).IsUnderFloor = house.House.IsPassage(cell);
        }
    }

    // Подъём от магистрали у пола к крану, котлу или потолку
    private void AddPoint(HousePipes house, PipePoint point, Pipes pipes) {
        for (int i = 0; i < point.Height; i++) {
            Join(house, pipes, point.Position, i, WireSides.Up);
            Join(house, pipes, point.Position, i + 1, WireSides.Down);
        }

        Vector2Int cell = house.Position + point.Position;
        Vector2 end = cell + Vector2.up * point.Height + pipes.Shift;
        if (point.Type == PipePointType.Riser) {
            // Стояк снизу доходит до потолка, на верхнем этаже он уходит в пол
            AddIcon(_config.Riser, end, cell, house, () => HasWater(pipes, house.Water) ? pipes.Color : pipes.DryColor).flipY = point.Height == 0;
        } else if (point.Type == PipePointType.Tap) {
            AddTap(house, point, pipes, end);
        }
    }

    private void AddTap(HousePipes house, PipePoint point, Pipes pipes, Vector2 end) {
        Vector2Int cell = house.Position + point.Position;
        Vector2 mixer = house.Position + point.Mixer;
        bool hasHose = Vector2.Distance(mixer, cell + Vector2.up * point.Height) > MinHose, isCold = pipes == _cold;
        if (hasHose && isCold && point.HasHot) {
            end += Vector2.down * ColdTapDrop;
        }

        WaterValve valve = house.Water.GetValve(point);
        Color GetColor() => HasWater(pipes, house.Water) ? pipes.Color : pipes.DryColor;
        AddIcon(_config.Tap, end, cell, house, () => GetValveColor(valve, GetColor()));
        if (!hasHose) {
            return;
        }

        Vector2 to = mixer + (isCold ? HoseEnd : -HoseEnd), path = to - end;
        // Вниз к борту ванны шланги идут рядом, в остальных местах горячий выгнут вверх, когда иначе лёг бы на холодный
        bool isDrop = path.y < 0f && -path.y > Mathf.Abs(path.x);
        Vector2 bend = isDrop ? Vector2.left : !isCold && (path.y < 0f || path.x < 0f) ? Vector2.up : Vector2.down;
        PixelLine hose = new();
        hose.AddBent(end, to, bend * HoseBend, pipes.Color, HoseThickness);
        AddPart(new PipePart { GetColor = () => valve.IsOn ? GetColor() : pipes.DryColor, Cell = cell, Area = house.Area, Renderer = CreateLine(hose, "Hose", PointOrder) });
    }

    private void AddMeter(HousePipes house, Vector2Int cell, WireSides sides) {
        bool isVertical = (sides & (WireSides.Left | WireSides.Right)) == 0;
        AddIcon(isVertical ? _config.MeterVertical : _config.Meter, cell + ColdShift, cell, house, () => GetValveColor(house.Water.Main, Color.white));
    }

    private Color GetValveColor(WaterValve valve, Color color) => valve.IsOn ? color : _config.Closed;

    private SpriteRenderer AddIcon(Sprite sprite, Vector2 position, Vector2Int cell, HousePipes house, Func<Color> getColor) {
        SpriteRenderer icon = CreateIcon(sprite);
        icon.transform.position = position;
        AddPart(new PipePart { GetColor = getColor, Cell = cell, Area = house.Area, Renderer = icon });
        return icon;
    }

    private static PipeCell Join(HousePipes house, Pipes pipes, Vector2Int position, int height, WireSides sides) {
        Vector2Int source = house.Position + position;
        Vector3Int cell = new(source.x, source.y + height, source.y % Layers);
        if (!pipes.Cells.TryGetValue(cell, out PipeCell pipe)) {
            pipes.Cells[cell] = pipe = new PipeCell { Source = source, Area = house.Area, Water = house.Water };
        }

        pipe.Sides |= sides;
        return pipe;
    }

    private Pipes CreatePipes(string name, Vector2 shift, Color color) {
        List<Sprite> plain = _config.Pipes.ToList();
        plain[(int)(WireSides.Up | WireSides.Down)] = _config.PlainUp;
        plain[(int)(WireSides.Left | WireSides.Right)] = _config.PlainRight;
        Color dry = color * _config.Dry;
        return new Pipes {
            Shift = shift,
            Color = color,
            DryColor = dry,
            // Горячая рисуется поверх холодной: у подъёма одна обходит другую
            Tilemap = CreateTilemap(name, color == _config.Hot ? CordOrder : LineOrder, shift),
            Full = CreateTiles(color, HiddenAlpha),
            Dry = CreateTiles(dry, DryHiddenAlpha)
        };

        PipeTiles CreateTiles(Color tint, float hiddenAlpha) {
            Color underFloor = tint;
            underFloor.a *= hiddenAlpha;
            return new PipeTiles {
                Clamped = _config.Pipes.Select(s => CreateTile(s, tint)).ToList(),
                Plain = plain.Select(s => CreateTile(s, tint)).ToList(),
                UnderFloor = plain.Select(s => CreateTile(s, underFloor)).ToList()
            };
        }
    }
}
