using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

// Линза связи: оптика рисуется как любая труба, а витая пара тоньше, и у каждой квартиры своя дорожка
public class TelecomLens : NetworkLens {
    // Ближняя дорожка вплотную к оптике посередине стены, дальняя через просвет от ближней
    private const int NearLane = 6, LaneStep = 5;

    // Толщина витой пары и сколько от её края до середины
    private const int PairThickness = 3, PairHalf = 2;

    private readonly NetworksLensConfig _config;
    private readonly Run _pair;

    public TelecomLens(NetworksLensConfig config, IFogOfWarService fog, RectInt map, IEnumerable<HouseNetworkStorey> houses, DistrictUtilities utilities) : base("TelecomLens", config, fog, map, houses, utilities, NetworkKind.Telecom) {
        _config = config;
        _pair = CreateRun(config.Pair, config.Pair.Color, Vector2.zero);
    }

    protected override int OuterLane => 2;

    protected override void AddStorey(StoreyView view, HouseStorey storey) {
        HouseNetworkStorey house = (HouseNetworkStorey)storey;
        if (house.Plan.Part is TelecomPart.Line or TelecomPart.Rooms) {
            AddPair(view, house);
        } else {
            base.AddStorey(view, storey);
        }
    }

    private void AddPair(StoreyView view, HouseNetworkStorey house) {
        float lane = GetLane(house.Lane) / 32f;
        Vector2 shift = Vector2.one * lane;
        CellLayer under = view.AddLayer("PairUnder", LineOrder, shift, (_, cell) => GetSet(_pair, house).Under[(int)cell.Sides]);
        CellLayer lines = view.AddLayer("Pair", LineOrder, shift, (position, cell) => GetLine(GetSet(_pair, house), position, (LineCell)cell));
        foreach ((Vector2Int cell, WireSides sides) in house.Plan.Lines) {
            // Под дверью кабель уходит в порог
            Join(house.House.IsPassage(cell) ? under : lines, house, cell, 0, sides);
        }

        List<HouseNode> ends = house.Plan.Nodes.Union(new[] { house.Plan.Source }).ToList();
        ends.ForEach(n => AddRise(lines, house, n.Position, GetHeight(house, n)));
        ends.ForEach(n => CutLoop(lines, house, n));
        Color GetColor() => house.IsLive.Value ? _pair.Color : _config.Dead;
        foreach (HouseNode node in ends) {
            Vector2Int cell = house.Position + node.Position;
            Part part = CreatePart(house, cell, GetColor);
            Vector2 place = cell + Vector2.up * GetHeight(house, node);
            if (node.Type == HouseNodeType.Riser) {
                view.AddIcon(_config.Riser, place + shift, part).flipY = !IsGoingUp(house, node);
                continue;
            }

            if (Mathf.Abs(house.Lane) > 1) {
                AddEnd(view, place, shift, part);
            }

            if (node != house.Plan.Source) {
                AddNode(view, house, node);
            }
        }
    }

    private static int GetLane(int lane) => lane == 0 ? 0 : Math.Sign(lane) * (NearLane + LaneStep * (Mathf.Abs(lane) - 1));

    // Кабель с дальней дорожки до значка не достаёт: он сворачивает к его середине
    private static void AddEnd(StoreyView view, Vector2 place, Vector2 shift, Part part) {
        Vector2 half = Vector2.one * PairHalf / 32f, turn = new(place.x + shift.x, place.y);
        PixelLine line = new();
        line.Add(place + shift - half, turn - half, 0f, Color.white, PairThickness);
        line.Add(turn - half, place - half, 0f, Color.white, PairThickness);
        view.AddLine(line, "PairEnd", LineOrder, part);
    }
}
