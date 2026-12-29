using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LevelGeneration {
    // Вода в доме с подъездами: по одному вводу холодной и горячей, разводка под полом, у каждой вертикали квартир свой стояк в стене
    // санузла, в квартире от него отвод с кранами и счётчиками, а дальше трубы к приборам
    public class ApartmentWaterPlanner {
        private readonly HousePlan _house;
        private readonly List<HousePlan> _storeys;
        private readonly List<StoreyParts> _parts;

        public ApartmentWaterPlanner(HousePlan house) {
            _house = house;
            _storeys = house.AllStoreys.ToList();
            _parts = _storeys.Select(s => new StoreyParts(s)).ToList();
        }

        public void PlanAll() {
            // Верхний этаж всегда жилой: по нему и видно, какие квартиры стоят друг над другом
            List<List<WaterUser>> users = _parts.Select(p => p.Flats.Where(f => f.Flat > 0).Select(f => new WaterUser(p.Plan, f)).ToList()).ToList();
            List<HashSet<Vector2Int>> taken = users.Select(WaterUser.SpreadTaps).ToList();
            List<WaterColumn> columns = new();
            foreach (WaterUser top in users[^1]) {
                List<WaterUser> below = users.Select(u => u.OrderByDescending(o => o.MainCells.Count(top.MainCells.Contains)).FirstOrDefault(o => o.MainCells.Overlaps(top.MainCells))).ToList();
                WaterColumn column = new(_storeys, below);
                column.PlaceRiser(taken);
                columns.Add(column);
            }

            columns.ForEach(c => c.ConnectAll(taken));

            UnderFloorWater.Lay(_house, columns);
        }
    }
}
