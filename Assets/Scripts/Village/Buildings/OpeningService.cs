using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    public class OpeningService : IOpeningService {
        // Окно нарисовано выше своей стены, и целятся обычно в стекло
        private const int WindowHeight = 3;

        private readonly Dictionary<Vector2Int, RectInt> _passages = new(), _windows = new();
        private readonly HashSet<Vector2Int> _covered = new();
        private readonly IClimateService _climate;
        private readonly IFogOfWarService _fog;

        // plan == null на нарисованной карте: проёмов там никто не считал
        public OpeningService(DistrictPlan plan, IClimateService climate, IFogOfWarService fog) {
            _climate = climate;
            _fog = fog;
            if (plan == null) {
                return;
            }

            foreach (PlacedHouse house in plan.Houses) {
                int storey = 0;
                foreach (HousePlan part in house.Plan.AllStoreys) {
                    AddStorey(part, house.Position + Vector2Int.up * (storey++ * Storeys.MapOffset));
                }

                if (house.Plan.Basement != null) {
                    AddStorey(house.Plan.Basement, house.Position + Vector2Int.up * (Storeys.Basement * Storeys.MapOffset));
                }
            }
        }

        public bool TryFind(Vector2Int cell, bool isWindow, out RectInt area) {
            Dictionary<Vector2Int, RectInt> places = isWindow ? _windows : _passages;
            for (int down = 0; down <= (isWindow ? WindowHeight : 0); down++) {
                if (places.TryGetValue(cell + Vector2Int.down * down, out area)) {
                    return true;
                }
            }

            area = default;
            return false;
        }

        public bool IsCovered(RectInt area) => _covered.Contains(area.position);

        public void Cover(RectInt area, float insulation) {
            _covered.Add(area.position);
            _climate.SetInsulation(area.position, insulation);
            _fog.RefreshDecors();
        }

        public void Uncover(RectInt area) {
            _covered.Remove(area.position);
            _climate.SetInsulation(area.position, 0f);
            _fog.RefreshDecors();
        }

        private void AddStorey(HousePlan plan, Vector2Int shift) {
            // Балконная дверь нарисована вместе с окном, занавеске там не на чем висеть
            foreach (RectInt area in plan.Passages.Where(p => !p.IsToBalcony && p.Area.width <= 3).Select(p => p.Area)) {
                Add(_passages, new RectInt(area.position + shift, area.size));
            }

            foreach (WindowPlan window in plan.Windows) {
                Add(_windows, new RectInt(window.Position + shift, new Vector2Int(WindowPlan.Width, 1)));
            }
        }

        private static void Add(Dictionary<Vector2Int, RectInt> places, RectInt area) {
            foreach (Vector2Int cell in area.GetCells()) {
                places[cell] = area;
            }
        }
    }
}
