using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using LensTile = UnityEngine.Tilemaps.Tile;

// Линза отопления, стоков, газа или связи: линии в стенах и под полом, приборы на них и сеть под улицей
public class NetworkLens : HouseLens {
    // Подача и обратка отопления, каждая в свою сторону от середины
    private static readonly Vector2 PairShift = new(5f / 32f, -5f / 32f);

    // Стояк в боковой стене идёт рядом с трубой, которая на экране поднимается вдоль той же стены
    private const int RiserAside = 14;

    // Между патрубками счётчика трубы нет: до какого столбца клетки она доходит слева и с какого продолжается
    private const int CutTo = 13, CutFrom = 18, FarCutTo = 29, FarCutFrom = 2, FullCell = 32;

    private class LineTiles {
        public List<LensTile> Clamped, Plain, Under;
        private readonly Dictionary<(WireSides, int, int), LensTile> _cuts = new();

        public LensTile GetCut(LineCell cell) {
            if (!_cuts.TryGetValue((cell.Sides, cell.From, cell.To), out LensTile tile)) {
                _cuts[(cell.Sides, cell.From, cell.To)] = tile = CreateCut(Plain[(int)cell.Sides], cell.From, cell.To);
            }

            return tile;
        }
    }

    private class LineCell : LensCell {
        public int From, To = FullCell;
        public bool IsCut => From > 0 || To < FullCell;
    }

    // Одна труба: у отопления их две
    private class Run {
        public Vector2 Shift;
        public Color Color;
        public LineTiles Live, Dead;
    }

    private readonly NetworksLensConfig _config;
    private readonly List<Run> _runs = new();

    public NetworkLens(string name, NetworksLensConfig config, IFogOfWarService fog, RectInt map, IEnumerable<HouseNetworkStorey> houses, DistrictUtilities utilities, params NetworkKind[] kinds) : base(name, config, fog, map) {
        _config = config;
        // В домах есть только первая из сетей, ливнёвка идёт по улице
        NetworkStyle style = config.Styles[kinds[0]];
        if (kinds[0] == NetworkKind.Heat) {
            _runs.Add(CreateRun(style, config.HeatReturn, PairShift));
            _runs.Add(CreateRun(style, style.Color, -PairShift));
        } else {
            _runs.Add(CreateRun(style, style.Color, Vector2.zero));
        }

        AddStoreys(houses.Where(h => h.Plan.Kind == kinds[0]));
        AddNetworks(config, utilities, kinds);
    }

    protected override void AddStorey(StoreyView view, HouseStorey storey) {
        HouseNetworkStorey house = (HouseNetworkStorey)storey;
        foreach (Run run in _runs) {
            CellLayer under = view.AddLayer("Under", LineOrder, run.Shift, (_, cell) => GetSet(run, house).Under[(int)cell.Sides]);
            CellLayer lines = view.AddLayer("Lines", LineOrder, run.Shift, (position, cell) => GetLine(GetSet(run, house), position, (LineCell)cell));
            CellLayer cuts = view.AddLayer("Cuts", LineOrder, run.Shift, (position, cell) => GetLine(GetSet(run, house), position, (LineCell)cell));
            Color GetColor() => house.IsLive.Value ? run.Color : run.Color * _config.Dead;
            foreach ((Vector2Int cell, WireSides sides) in house.Plan.Under) {
                Join(under, house, cell, 0, sides);
            }

            foreach ((Vector2Int cell, WireSides sides) in house.Plan.Lines) {
                // Под дверью труба уходит в пол
                Join(house.House.IsPassage(cell) ? under : lines, house, cell, 0, sides);
            }

            // От трубы у пола до прибора или до потолка
            foreach (HouseNode node in house.Plan.Nodes) {
                if (IsAside(house, node)) {
                    AddRiserAside(view, run, house, node);
                    continue;
                }

                AddRise(lines, house, node.Position, GetHeight(house, node));
                if (node.Type == HouseNodeType.Riser && GetHeight(house, node) > 0 && house.Plan.Under.ContainsKey(node.Position)) {
                    Vector2Int cell = house.Position + node.Position;
                    AddSleeve(view, house, cell + run.Shift, cell, GetColor);
                }

                if (node.Exit is { } exit) {
                    AddRise(lines, house, exit, GetHeight(house, node));
                    MoveUp(lines, house, node.Position, exit, GetHeight(house, node));
                    MoveUp(lines, house, exit, node.Position, GetHeight(house, node));
                    LineCell near = Join(lines, house, node.Position, GetHeight(house, node), WireSides.None), far = Join(lines, house, exit, GetHeight(house, node), WireSides.None);
                    (exit.x > node.Position.x ? near : far).To = FarCutTo;
                    (exit.x > node.Position.x ? far : near).From = FarCutFrom;
                }
            }

            foreach (HouseNode node in house.Plan.Nodes) {
                CutLoop(lines, house, node);
            }

            foreach (HouseNode meter in house.Plan.Nodes.Where(n => n.Type == HouseNodeType.GasMeter && n.Exit == null)) {
                LineCell line = Join(lines, house, meter.Position, 0, WireSides.None);
                if (line.Sides == (WireSides.Left | WireSides.Right)) {
                    (line.Sides, line.To) = (WireSides.Left, CutTo);
                    Join(cuts, house, meter.Position, 0, WireSides.Right).From = CutFrom;
                }
            }
        }

        foreach (HouseNode node in house.Plan.Nodes) {
            AddNode(view, house, node);
        }
    }

    private static LensTile GetLine(LineTiles set, Vector3Int position, LineCell cell) {
        return cell.IsCut ? set.GetCut(cell) : ((position.x + position.y) % 2 == 0 ? set.Clamped : set.Plain)[(int)cell.Sides];
    }

    private bool IsAside(HouseNetworkStorey house, HouseNode node) {
        return _runs.Count == 1 && node.Type == HouseNodeType.Riser && GetHeight(house, node) > 0 && (house.Plan.Lines.GetValueOrDefault(node.Position) & WireSides.Up) != 0;
    }

    // Стояк ближе к улице, внизу коленом соединён с трубой, которая идёт в дом
    private static void AddRiserAside(StoreyView view, Run run, HouseNetworkStorey house, HouseNode node) {
        bool isLeft = GetAside(house, node) < 0f;
        CellLayer riser = view.AddLayer("Riser", LineOrder, run.Shift + Vector2.right * GetAside(house, node), (position, cell) => GetLine(GetSet(run, house), position, (LineCell)cell));
        AddRise(riser, house, node.Position, GetHeight(house, node));
        Join(riser, house, node.Position, 0, isLeft ? WireSides.Right : WireSides.Left);
    }

    private static float GetAside(HouseNetworkStorey house, HouseNode node) => (node.Position.x * 2 < house.House.Size.x ? -RiserAside : RiserAside) / 32f;

    private static void AddRise(CellLayer lines, HouseStorey house, Vector2Int position, int height) {
        for (int i = 0; i < height; i++) {
            Join(lines, house, position, i, WireSides.Up);
            Join(lines, house, position, i + 1, WireSides.Down);
        }
    }

    // На боковой стене труба у пола приходит к прибору сверху, а подъём к нему идёт обратно по ней же. Ниже прибора трубы нет
    private static void CutLoop(CellLayer lines, HouseNetworkStorey house, HouseNode node) {
        int height = GetHeight(house, node);
        if (height == 0 || node.Type == HouseNodeType.Riser || node.Exit != null || house.Plan.Lines.GetValueOrDefault(node.Position) != WireSides.Up || house.Plan.Under.ContainsKey(node.Position)) {
            return;
        }

        int last = 0;
        while (last < height && (last == 0 || IsStraight(node.Position + Vector2Int.up * last))) {
            lines.Cells.Remove(GetScreenCell(house.Position + node.Position, last));
            lines.Cells.Remove(GetScreenCell(house.Position + node.Position + Vector2Int.up * last, 0));
            last++;
        }

        Join(lines, house, node.Position + Vector2Int.up * last, 0, WireSides.None).Sides &= ~WireSides.Down;
        Join(lines, house, node.Position, last, WireSides.None).Sides &= ~WireSides.Down;

        bool IsStraight(Vector2Int cell) {
            return house.Plan.Lines.GetValueOrDefault(cell) == (WireSides.Up | WireSides.Down) && !house.House.IsPassage(cell) && house.Plan.Nodes.All(n => n.Position != cell);
        }
    }

    // У счётчика труба переходит в соседнюю клетку наверху, а не у пола
    private static void MoveUp(CellLayer lines, HouseStorey house, Vector2Int from, Vector2Int to, int height) {
        WireSides side = WireSidesExtensions.GetSide(to - from);
        Join(lines, house, from, 0, WireSides.None).Sides &= ~side;
        Join(lines, house, from, height, side);
    }

    private void AddNode(StoreyView view, HouseNetworkStorey house, HouseNode node) {
        Vector2Int cell = house.Position + node.Position;
        // Котёл висит ровно там, где он в комнате
        Vector2 place = node.Type == HouseNodeType.Boiler ? cell + Vector2.down * WallItemShift : cell + Vector2.up * GetHeight(house, node);
        if (node.Type == HouseNodeType.GasMeter && node.Exit is { } exit) {
            // Счётчик висит между двумя трубами, входит одна и выходит другая
            place += (Vector2)(exit - node.Position) / 2f;
        } else if (node.Type == HouseNodeType.HeatNode && node.Device != null) {
            // Обе трубы проходят прибор и кончаются у фланцев теплообменника
            place = cell + Vector2.up * (GetHeight(house, node) / 2f);
        } else if (IsAside(house, node)) {
            place.x += GetAside(house, node);
        }

        if (node.Type == HouseNodeType.Riser) {
            foreach (Run run in _runs) {
                view.AddIcon(_config.Riser, place + run.Shift, CreatePart(house, cell, () => house.IsLive.Value ? run.Color : run.Color * _config.Dead)).flipY = !IsGoingUp(house, node);
            }
        } else if (_config.HouseIcons.TryGetValue(node.Type, out Sprite sprite)) {
            SpriteRenderer icon = null;
            icon = view.AddIcon(sprite, place, CreatePart(house, cell, GetColor));

            Color GetColor() {
                bool isClosed = node.Type == HouseNodeType.HeatNode && house.IsClosed();
                icon.sprite = isClosed ? _config.Closed : sprite;
                return isClosed || house.IsLive.Value ? Color.white : _config.Dead;
            }
        }
    }

    // Стояк снизу доходит до потолка, а там, где он кончается, уходит в пол
    private static int GetHeight(HouseNetworkStorey house, HouseNode node) {
        return node.Type != HouseNodeType.Riser ? Mathf.RoundToInt(node.Height) : IsGoingUp(house, node) ? WiringPlan.RunHeight : 0;
    }

    private static bool IsGoingUp(HouseNetworkStorey house, HouseNode riser) {
        return house.House.Upper?.Networks.Find(n => n.Kind == house.Plan.Kind)?.Nodes.Any(n => n.Type == HouseNodeType.Riser && n.Position == riser.Position) == true;
    }

    private static Part CreatePart(HouseStorey house, Vector2Int cell, System.Func<Color> getColor) => new() { Cell = cell, Area = house.Area, GetColor = getColor };

    private static LineTiles GetSet(Run run, HouseNetworkStorey house) => house.IsLive.Value ? run.Live : run.Dead;

    private static LineCell Join(CellLayer layer, HouseStorey house, Vector2Int position, int height, WireSides sides) {
        Vector2Int source = house.Position + position;
        Vector3Int cell = GetScreenCell(source, height);
        if (!layer.Cells.TryGetValue(cell, out LensCell line)) {
            layer.Cells[cell] = line = new LineCell { Source = source };
        }

        line.Sides |= sides;
        return (LineCell)line;
    }

    private Run CreateRun(NetworkStyle style, Color color, Vector2 shift) {
        return new Run { Shift = shift + style.Shift, Color = color, Live = CreateSet(color), Dead = CreateSet(_config.Dead) };

        LineTiles CreateSet(Color tint) {
            List<Sprite> plain = GetPlain(style.Lines, style.PlainUp, style.PlainRight);
            return new LineTiles { Clamped = CreateTiles(style.Lines, tint), Plain = CreateTiles(plain, tint), Under = CreateTiles(plain, tint, HiddenAlpha) };
        }
    }
}
