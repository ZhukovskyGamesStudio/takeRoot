using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using LensTile = UnityEngine.Tilemaps.Tile;

// Линза отопления, стоков, газа или связи: линии в стенах и под полом, приборы на них и сеть под улицей
public class NetworkLens : HouseLens {
    // Подача и обратка отопления, каждая в свою сторону от середины
    private static readonly Vector2 PairShift = new(5f / 32f, -5f / 32f);

    private class LineTiles {
        public List<LensTile> Clamped, Plain, Under;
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
            CellLayer lines = view.AddLayer("Lines", LineOrder, run.Shift, (position, cell) => ((position.x + position.y) % 2 == 0 ? GetSet(run, house).Clamped : GetSet(run, house).Plain)[(int)cell.Sides]);
            foreach ((Vector2Int cell, WireSides sides) in house.Plan.Under) {
                Join(under, house, cell, 0, sides);
            }

            foreach ((Vector2Int cell, WireSides sides) in house.Plan.Lines) {
                // Под дверью труба уходит в пол
                Join(house.House.IsPassage(cell) ? under : lines, house, cell, 0, sides);
            }

            // От трубы у пола до прибора или до потолка
            foreach (HouseNode node in house.Plan.Nodes) {
                for (int i = 0; i < GetHeight(house, node); i++) {
                    Join(lines, house, node.Position, i, WireSides.Up);
                    Join(lines, house, node.Position, i + 1, WireSides.Down);
                }
            }
        }

        foreach (HouseNode node in house.Plan.Nodes) {
            AddNode(view, house, node);
        }
    }

    private void AddNode(StoreyView view, HouseNetworkStorey house, HouseNode node) {
        Vector2Int cell = house.Position + node.Position;
        // Котёл висит ровно там, где он в комнате
        Vector2 place = node.Type == HouseNodeType.Boiler ? cell + Vector2.down * WallItemShift : cell + Vector2.up * GetHeight(house, node);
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

    private static void Join(CellLayer layer, HouseStorey house, Vector2Int position, int height, WireSides sides) {
        Vector2Int source = house.Position + position;
        Vector3Int cell = GetScreenCell(source, height);
        if (!layer.Cells.TryGetValue(cell, out LensCell line)) {
            layer.Cells[cell] = line = new LensCell { Source = source };
        }

        line.Sides |= sides;
    }

    private Run CreateRun(NetworkStyle style, Color color, Vector2 shift) {
        return new Run { Shift = shift + style.Shift, Color = color, Live = CreateSet(color), Dead = CreateSet(_config.Dead) };

        LineTiles CreateSet(Color tint) {
            List<Sprite> plain = GetPlain(style.Lines, style.PlainUp, style.PlainRight);
            return new LineTiles { Clamped = CreateTiles(style.Lines, tint), Plain = CreateTiles(plain, tint), Under = CreateTiles(plain, tint, HiddenAlpha) };
        }
    }
}
