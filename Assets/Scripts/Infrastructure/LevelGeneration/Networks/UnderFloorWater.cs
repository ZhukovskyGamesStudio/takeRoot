using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Вводы воды в дом и трубы от них под полом ко всем стоякам. Горячая рядом с холодной
    public static class UnderFloorWater {
        public static void Lay(HousePlan house, IReadOnlyCollection<WaterColumn> columns) {
            house.Plumbing ??= new PlumbingPlan();
            house.Plumbing.Feeds.AddRange(columns.Select(c => (c.Bottom, c.HasHot)));
            List<Vector2Int> cold = columns.Select(c => c.Bottom).ToList(), hot = columns.Where(c => c.HasHot).Select(c => c.Bottom).ToList();
            int trunk = UnderFloor.GetTrunk(house.IsEndOn, cold);
            // Ввод ближе к середине дома: до крайних стояков одинаково далеко
            int middle = (int)cold.Average(c => StoreyParts.GetAlong(house, c));
            LayOne(house, NetworkKind.ColdWater, middle, trunk, cold);
            if (hot.Count > 0) {
                LayOne(house, NetworkKind.HotWater, middle, trunk + 1, hot);
            }
        }

        private static void LayOne(HousePlan house, NetworkKind kind, int near, int trunk, List<Vector2Int> ends) {
            bool isHot = kind == NetworkKind.HotWater;
            HouseInlet inlet = Inlets.Add(house, kind, Inlets.GetSide(house), near);
            house.Plumbing.Points.Add(new PipePoint { Type = PipePointType.Inlet, Position = inlet.Position, HasCold = !isHot, HasHot = isHot });
            UnderFloor.LayComb(isHot ? house.Plumbing.HotUnder : house.Plumbing.ColdUnder, house.IsEndOn, trunk, ends.Append(inlet.Position).ToList());
        }
    }
}
