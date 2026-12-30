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

    // Подводка под полом рядом со стояком: между двумя парами труб виден пол
    private const int UnderAside = 22;

    // Между патрубками счётчика трубы нет: до какого столбца клетки она доходит слева и с какого продолжается
    private const int CutTo = 17, CutFrom = 25, FarCutTo = 29, FarCutFrom = 2, FullCell = 32;

    // Счётчик у трубы, которая поднимается к нему из угла, висит в стороне от неё: труба огибает ящик и входит в ближний патрубок
    private const int CornerMeterRight = 8, CornerMeterLeft = -18, CornerCutTo = 25, CornerCutFrom = 7, NextCut = 2;

    // Колено между стояком и трубой рядом с ним сходится посередине
    private const int KneeTo = 23, KneeFrom = 9;

    protected class LineTiles {
        public List<LensTile> Clamped, Plain, Under;
        private readonly Dictionary<(WireSides, int, int), LensTile> _cuts = new();

        public LensTile GetCut(LineCell cell) {
            if (!_cuts.TryGetValue((cell.Sides, cell.From, cell.To), out LensTile tile)) {
                _cuts[(cell.Sides, cell.From, cell.To)] = tile = CreateCut(Plain[(int)cell.Sides], cell.From, cell.To);
            }

            return tile;
        }
    }

    protected class LineCell : LensCell {
        public int From, To = FullCell;
        public bool IsCut => From > 0 || To < FullCell;
    }

    // Одна труба: у отопления их две
    protected class Run {
        public Vector2 Shift;
        public Color Color;
        public bool IsReturn;
        public LineTiles Live, Dead;
    }

    private readonly NetworksLensConfig _config;
    private readonly List<Run> _runs = new();

    // У кабелей связи колец нет
    private readonly Sprite _collar;

    public NetworkLens(string name, NetworksLensConfig config, IFogOfWarService fog, RectInt map, IEnumerable<HouseNetworkStorey> houses, DistrictUtilities utilities, params NetworkKind[] kinds) : base(name, config, fog, map) {
        _config = config;
        // В домах есть только первая из сетей, ливнёвка идёт по улице
        NetworkStyle style = config.Styles[kinds[0]];
        _collar = kinds[0] == NetworkKind.Telecom ? null : CreateCollar(style.Lines);
        if (kinds[0] == NetworkKind.Heat) {
            _runs.Add(CreateRun(style, config.HeatReturn, PairShift, true));
            _runs.Add(CreateRun(style, style.Color, -PairShift));
        } else {
            _runs.Add(CreateRun(style, style.Color, Vector2.zero));
        }

        AddStoreys(houses.Where(h => h.Plan.Kind == kinds[0]));
        AddNetworks(config, utilities, kinds);
    }

    protected override void AddStorey(StoreyView view, HouseStorey storey) {
        HouseNetworkStorey house = (HouseNetworkStorey)storey;
        if (house.House.IsBasement) {
            AddBasementPipes(view, house, _config.Riser, true, _runs.Select(r => ((System.Func<BasementPipe, bool>)(p => p.Kind == house.Plan.Kind && p.IsReturn == r.IsReturn), (System.Func<Color>)(() => house.IsLive.Value ? r.Color : r.Color * _config.Dead))).ToArray());
        }

        foreach (Run run in _runs) {
            CellLayer under = view.AddLayer("Under", LineOrder, run.Shift, (_, cell) => GetSet(run, house).Under[(int)cell.Sides]);
            CellLayer lines = view.AddLayer("Lines", LineOrder, run.Shift, (position, cell) => GetLine(GetSet(run, house), position, (LineCell)cell));
            CellLayer cuts = view.AddLayer("Cuts", LineOrder, run.Shift, (position, cell) => GetLine(GetSet(run, house), position, (LineCell)cell));
            Color GetColor() => house.IsLive.Value ? run.Color : run.Color * _config.Dead;
            bool isReturn = run.IsReturn;
            // У каждого стояка своя подводка: видно её, когда разведана его комната
            List<List<FloorPipe>> groups = new() { house.House.FloorPipes.Where(p => p.Kind == house.Plan.Kind).ToList() };
            Dictionary<Vector2Int, WireSides> underFloor = house.Plan.Under.ToDictionary(u => u.Key, u => u.Value);
            if (_runs.Count > 1) {
                foreach (HouseNode riser in house.Plan.Nodes.Where(n => n.Type == HouseNodeType.Riser && GetHeight(house, n) > 0)) {
                    groups.Add(MoveAside(house, riser, underFloor));
                }
            }

            groups.ForEach(g => AddFloorPipes(view, house, g.Where(p => p.IsReturn == isReturn), g.Where(p => isReturn && !p.IsReturn), GetPipeColor));
            Color GetPipeColor() {
                Color color = GetSet(run, house) == run.Live ? run.Color : _config.Dead;
                color.a *= HiddenAlpha;
                return color;
            }

            foreach ((Vector2Int cell, WireSides sides) in underFloor) {
                // Дальше труба уходит вверх по экрану, и стояк её здесь закрывает
                if (sides == WireSides.Up && house.Plan.Nodes.Any(n => n.Type == HouseNodeType.Riser && n.Position == cell && GetHeight(house, n) > 0 && !IsAside(house, n))) {
                    continue;
                }

                Join(under, house, cell, 0, sides);
            }

            foreach ((Vector2Int cell, WireSides sides) in house.Plan.Lines) {
                // Под дверью труба уходит в пол
                Join(house.House.IsPassage(cell) ? under : lines, house, cell, 0, sides);
            }

            // От трубы у пола до прибора или до потолка
            foreach (HouseNode node in house.Plan.Nodes) {
                if (IsOnDevice(node)) {
                    continue;
                }

                if (IsAside(house, node)) {
                    AddRiserAside(view, lines, run, house, node);
                    continue;
                }

                AddRise(lines, house, node.Position, GetHeight(house, node));
                int tee = GetTee(house, node);
                if (tee > 0) {
                    JoinTee(lines, house, node, tee);
                }

                bool isTurning = tee == 0 && (house.Plan.Lines.GetValueOrDefault(node.Position) & ~WireSides.Up) != WireSides.None;
                if (node.Type == HouseNodeType.Riser && GetHeight(house, node) > 0 && BasementNetworksPlanner.HasMains(house.House)) {
                    // Труба приходит снизу, из подвала
                    Vector2Int foot = house.Position + node.Position;
                    view.AddIcon(_config.Riser, foot + run.Shift, CreatePart(house, foot, GetColor)).flipY = true;
                }

                if (_collar != null && node.Type == HouseNodeType.Riser && GetHeight(house, node) > 0 && !isTurning && house.Plan.Under.ContainsKey(node.Position)) {
                    Vector2Int cell = house.Position + node.Position;
                    AddCollar(view, house, _collar, cell + run.Shift, cell, GetColor);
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
                } else if (GetCornerSide(house, meter) is var side && side != WireSides.None) {
                    bool isRight = side == WireSides.Right;
                    LineCell next = Join(lines, house, meter.Position + (isRight ? Vector2Int.right : Vector2Int.left), 0, WireSides.None);
                    if (isRight) {
                        (line.To, next.From) = (CornerCutTo, NextCut);
                    } else {
                        (line.From, next.To) = (CornerCutFrom, FullCell - NextCut);
                    }
                }
            }
        }

        foreach (HouseNode node in house.Plan.Nodes) {
            AddNode(view, house, node);
        }
    }

    protected static LensTile GetLine(LineTiles set, Vector3Int position, LineCell cell) {
        return cell.IsCut ? set.GetCut(cell) : ((position.x + position.y) % 2 == 0 ? set.Clamped : set.Plain)[(int)cell.Sides];
    }

    // В какую сторону уходит труба от счётчика, который висит у её угла. None — висит не у угла
    private static WireSides GetCornerSide(HouseNetworkStorey house, HouseNode meter) {
        WireSides sides = house.Plan.Lines.GetValueOrDefault(meter.Position);
        return meter.Type != HouseNodeType.GasMeter || meter.Exit != null || GetHeight(house, meter) > 0 ? WireSides.None : sides == (WireSides.Down | WireSides.Right) ? WireSides.Right : sides == (WireSides.Down | WireSides.Left) ? WireSides.Left : WireSides.None;
    }

    // Труба под полом приходит к стояку сверху по экрану, и он её закрывает: снизу у него был бы голый срез. Она идёт рядом, а внизу сворачивает к нему
    private static List<FloorPipe> MoveAside(HouseNetworkStorey house, HouseNode riser, Dictionary<Vector2Int, WireSides> under) {
        List<FloorPipe> pipes = new();
        if (under.GetValueOrDefault(riser.Position) != WireSides.Up) {
            return pipes;
        }

        Vector2Int trunk = riser.Position + Vector2Int.up;
        while (under.GetValueOrDefault(trunk) == (WireSides.Up | WireSides.Down)) {
            trunk += Vector2Int.up;
        }

        WireSides way = under.GetValueOrDefault(trunk) & (WireSides.Left | WireSides.Right);
        if (way == WireSides.None || house.Plan.Nodes.Any(n => n != riser && n.Position.x == riser.Position.x && n.Position.y > riser.Position.y && n.Position.y < trunk.y)) {
            return pipes;
        }

        bool isRight = way == WireSides.Right || way != WireSides.Left && riser.Position.x * 2 >= house.House.Size.x;
        for (Vector2Int cell = riser.Position; cell != trunk; cell += Vector2Int.up) {
            under.Remove(cell);
        }

        under[trunk] &= ~WireSides.Down;
        float aside = (isRight ? UnderAside : -UnderAside) / 32f;
        foreach (bool isReturn in new[] { false, true }) {
            Vector2 shift = isReturn ? PairShift : -PairShift, foot = riser.Position + shift;
            pipes.Add(new FloorPipe { Kind = house.Plan.Kind, IsReturn = isReturn, Start = FloorPipeEnd.Open, Way = new[] { foot, foot + Vector2.right * aside, new Vector2(foot.x + aside, trunk.y + shift.y) } });
        }

        return pipes;
    }

    private static bool IsOnDevice(HouseNode node) => node.Type is HouseNodeType.HeatNode or HouseNodeType.TelecomRack && node.Device != null;

    private bool IsAside(HouseNetworkStorey house, HouseNode node) {
        return _runs.Count == 1 && node.Type == HouseNodeType.Riser && GetHeight(house, node) > 0 && (house.Plan.Lines.GetValueOrDefault(node.Position) & WireSides.Up) != 0 && GetTee(house, node) == 0;
    }

    // Труба у пола идёт от стояка по боковой стене и сворачивает. На экране стояк лежит на ней же, поэтому поворот подключён прямо к нему.
    // На какой высоте. 0 — так нельзя
    private int GetTee(HouseNetworkStorey house, HouseNode riser) {
        if (_runs.Count != 1 || riser.Type != HouseNodeType.Riser || house.Plan.Lines.GetValueOrDefault(riser.Position) != WireSides.Up) {
            return 0;
        }

        for (int i = 1; i <= GetHeight(house, riser); i++) {
            Vector2Int cell = riser.Position + Vector2Int.up * i;
            WireSides sides = house.Plan.Lines.GetValueOrDefault(cell);
            if (house.House.IsPassage(cell) || house.Plan.Nodes.Any(n => n.Position == cell)) {
                return 0;
            }

            if (sides != (WireSides.Up | WireSides.Down)) {
                return (sides & WireSides.Up) == 0 && sides != WireSides.Down ? i : 0;
            }
        }

        return 0;
    }

    private static void JoinTee(CellLayer lines, HouseNetworkStorey house, HouseNode riser, int height) {
        Vector2Int turn = riser.Position + Vector2Int.up * height;
        for (int i = 1; i <= height; i++) {
            lines.Cells.Remove(GetScreenCell(house.Position + riser.Position + Vector2Int.up * i, 0));
        }

        Join(lines, house, riser.Position, height, house.Plan.Lines[turn] & ~WireSides.Down);
    }

    // Стояк ближе к улице, внизу коленом соединён с трубой, которая идёт в дом
    private static void AddRiserAside(StoreyView view, CellLayer lines, Run run, HouseNetworkStorey house, HouseNode node) {
        bool isLeft = GetAside(house, node) < 0f;
        CellLayer riser = view.AddLayer("Riser", LineOrder, run.Shift + Vector2.right * GetAside(house, node), (position, cell) => GetLine(GetSet(run, house), position, (LineCell)cell));
        AddRise(riser, house, node.Position, GetHeight(house, node));
        LineCell foot = Join(riser, house, node.Position, 0, isLeft ? WireSides.Right : WireSides.Left), next = Join(lines, house, node.Position, 0, WireSides.None);
        if (next.Sides == WireSides.Up) {
            next.Sides |= isLeft ? WireSides.Left : WireSides.Right;
            (isLeft ? foot : next).To = KneeTo;
            (isLeft ? next : foot).From = KneeFrom;
        }
    }

    private static float GetAside(HouseNetworkStorey house, HouseNode node) => (node.Position.x * 2 < house.House.Size.x ? -RiserAside : RiserAside) / 32f;

    protected static void AddRise(CellLayer lines, HouseStorey house, Vector2Int position, int height) {
        for (int i = 0; i < height; i++) {
            Join(lines, house, position, i, WireSides.Up);
            Join(lines, house, position, i + 1, WireSides.Down);
        }
    }

    // На боковой стене труба у пола приходит к прибору сверху, а подъём к нему идёт обратно по ней же. Ниже прибора трубы нет
    protected static void CutLoop(CellLayer lines, HouseNetworkStorey house, HouseNode node) {
        int height = GetHeight(house, node);
        if (height == 0 || IsOnDevice(node) || node.Type == HouseNodeType.Riser || node.Exit != null || house.Plan.Lines.GetValueOrDefault(node.Position) != WireSides.Up || house.Plan.Under.ContainsKey(node.Position)) {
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

    protected void AddNode(StoreyView view, HouseNetworkStorey house, HouseNode node) {
        Vector2Int cell = house.Position + node.Position;
        // Котёл висит ровно там, где он в комнате
        Vector2 place = node.Type == HouseNodeType.Boiler ? cell + Vector2.down * WallItemShift : cell + Vector2.up * GetHeight(house, node);
        if (node.Type == HouseNodeType.GasMeter && node.Exit is { } exit) {
            // Счётчик висит между двумя трубами, входит одна и выходит другая
            place += (Vector2)(exit - node.Position) / 2f;
        } else if (GetCornerSide(house, node) is var side && side != WireSides.None) {
            place.x += (side == WireSides.Right ? CornerMeterRight : CornerMeterLeft) / 32f;
        } else if (IsOnDevice(node)) {
            // Прибор подвала при прокладке труб мог сдвинуться. Манометр посередине прибора, трубы приходят к его патрубкам
            cell = house.House.IsBasement ? house.Position + node.Device.Footprint.position : cell;
            float middle = house.House.IsBasement ? (node.Device.Footprint.width - 1) / 2f : 0.5f;
            place = cell + new Vector2(middle, GetHeight(house, node) / 2f);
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
                bool isClosed = node.Type is HouseNodeType.HeatNode or HouseNodeType.TelecomRack && house.IsClosed();
                icon.sprite = isClosed ? _config.Closed : sprite;
                return isClosed || (node.Type == HouseNodeType.Router ? house.IsRouterLive : house.IsLive).Value ? Color.white : _config.Dead;
            }
        }
    }

    // Стояк снизу доходит до потолка, а там, где он кончается, уходит в пол
    protected static int GetHeight(HouseNetworkStorey house, HouseNode node) {
        return node.Type != HouseNodeType.Riser ? Mathf.RoundToInt(node.Height) : IsGoingUp(house, node) ? WiringPlan.RunHeight : 0;
    }

    protected static bool IsGoingUp(HouseNetworkStorey house, HouseNode riser) {
        return house.House.Upper?.Networks.Find(n => n.Kind == house.Plan.Kind)?.Nodes.Any(n => n.Type == HouseNodeType.Riser && n.Position == riser.Position) == true;
    }

    protected static Part CreatePart(HouseStorey house, Vector2Int cell, System.Func<Color> getColor) => new() { Cell = cell, Area = house.Area, GetColor = getColor };

    protected static LineTiles GetSet(Run run, HouseNetworkStorey house) => house.IsLive.Value ? run.Live : run.Dead;

    protected static LineCell Join(CellLayer layer, HouseStorey house, Vector2Int position, int height, WireSides sides) {
        Vector2Int source = house.Position + position;
        Vector3Int cell = GetScreenCell(source, height);
        if (!layer.Cells.TryGetValue(cell, out LensCell line)) {
            layer.Cells[cell] = line = new LineCell { Source = source };
        }

        line.Sides |= sides;
        return (LineCell)line;
    }

    protected Run CreateRun(NetworkStyle style, Color color, Vector2 shift, bool isReturn = false) {
        return new Run { Shift = shift + style.Shift, Color = color, IsReturn = isReturn, Live = CreateSet(color), Dead = CreateSet(_config.Dead) };

        LineTiles CreateSet(Color tint) {
            List<Sprite> plain = GetPlain(style.Lines, style.PlainUp, style.PlainRight);
            return new LineTiles { Clamped = CreateTiles(style.Lines, tint), Plain = CreateTiles(plain, tint), Under = CreateTiles(plain, tint, HiddenAlpha) };
        }
    }
}
