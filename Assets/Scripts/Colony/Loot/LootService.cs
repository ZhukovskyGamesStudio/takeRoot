using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Random = System.Random;

namespace Survival {
    // Добычу решает хост: по сети расходятся уже выпавшие ресурсы
    public class LootService : ILootService {
        private const int SearchSalt = 1, DismantleSalt = 2;
        private const string EmptyKey = "nothing found";

        private readonly LootConfig _config;
        private readonly IRoomService _rooms;
        private readonly IResourceManager _resources;
        private readonly INoiseService _noise;
        private readonly ISharingService _sharing;
        private readonly Dictionary<FurnitureType, DismantleTable> _dismantle;

        // plan == null на нарисованной карте: там мебель обыскивается по-старому
        public LootService(LootConfig config, IRoomService rooms, IResourceManager resources, INoiseService noise, ISharingService sharing, DistrictPlan plan) {
            _config = config;
            _rooms = rooms;
            _resources = resources;
            _noise = noise;
            _sharing = sharing;
            _sharing.Listen(EmptyKey, r => ShowEmpty(r.ReadPosition()));
            BreakableDoor.ListenToBroken(_sharing);
            _dismantle = config.Dismantle.SelectMany(t => t.Furniture.Select(f => (f, t))).ToDictionary(p => p.f, p => p.t);
            if (plan != null) {
                FillStartHome(plan.StartHouse);
            }
        }

        public bool CanSearch(GridObject target) => target.TryGetComponent(out LootContainer container) && container.CanSearch;

        public void Search(GridObject target, AI.Settler settler) {
            Vector2Int feet = Vector2Int.RoundToInt(settler.transform.position);
            if (!target.TryGetComponent(out LootContainer container)) {
                _resources.SpawnSearchLoot(settler.transform.position);
                return;
            }

            // Роняем под ноги поселенцу: оттуда находки точно можно забрать
            Dictionary<ResourceType, int> found = RollSearch(container);
            Spill(feet, found);
            if (found.Count == 0) {
                ShowEmpty(target.GetObjectCenter());
                _sharing.Tell(EmptyKey, w => w.Write((Vector2)target.GetObjectCenter()));
            }

            _noise.Make(container.Cell, _config.SearchNoise, settler);
        }

        private static void ShowEmpty(Vector3 at) => LootPopup.Show(at, "пусто");

        public void Dismantle(GridObject target, AI.Settler settler) {
            if (!target.TryGetComponent(out LootContainer container)) {
                return;
            }

            Dictionary<ResourceType, int> found = container.TakeHidden();
            Add(found, RollDismantle(container));
            Spill(container.Type == FurnitureType.Curtains ? GetPlaceUnderCurtains(target, container.Cell) : container.Cell, found);
            _noise.Make(container.Cell, _config.DismantleNoise, settler);
        }

        // Под окном может стоять диван, и ближайшая к шторам свободная клетка оказалась бы по другую сторону стены
        private Vector2Int GetPlaceUnderCurtains(GridObject curtains, Vector2Int cell) {
            Room room = _rooms.Get(cell);
            List<Vector2Int> places = curtains.GetFreeNeighbors().Select(p => Vector2Int.RoundToInt(p)).Where(p => _rooms.Get(p) == room).ToList();
            return places.Count > 0 ? places[0] : cell;
        }

        public void Enrich(Room room, ResourceType type, int amount) {
            List<LootContainer> containers = ActiveObjects<LootContainer>.All.Where(c => c.CanSearch && room.Cells.Contains(c.Cell)).ToList();
            if (containers.Count == 0) {
                Debug.LogWarning($"No furniture to hide {type} in room {room.Id}");
                return;
            }

            Random random = GetRandom(containers[0].Cell, (int)type + DismantleSalt + 1);
            for (int i = 0; i < amount; i++) {
                containers[random.Next(containers.Count)].Hide(type, 1);
            }
        }

        // Содержимое решает место, а не случай в момент обыска: перезагрузкой находку не выбить
        public Dictionary<ResourceType, int> RollSearch(LootContainer container) {
            Dictionary<ResourceType, int> found = container.TakeHidden();
            RoomType? room = _rooms.Get(container.Cell).Type;
            SearchTable table = _config.Search.Find(t => t.Furniture.Contains(container.Type) && (t.Rooms.Count == 0 || room is { } type && t.Rooms.Contains(type)));
            if (table != null) {
                Add(found, Roll(table.Loot, GetRandom(container.Cell, SearchSalt)));
            }

            return found;
        }

        public Dictionary<ResourceType, int> RollDismantle(LootContainer container) {
            return _dismantle.TryGetValue(container.Type, out DismantleTable table)
                ? Roll(table.Loot, GetRandom(container.Cell, DismantleSalt))
                : new Dictionary<ResourceType, int>();
        }

        public static Dictionary<ResourceType, int> Roll(IEnumerable<LootChance> loot, Random random) {
            Dictionary<ResourceType, int> found = new();
            foreach (LootChance chance in loot) {
                if (random.NextDouble() < chance.Chance) {
                    found[chance.Type] = found.GetValueOrDefault(chance.Type) + random.Next(chance.Min, chance.Max + 1);
                }
            }

            return found;
        }

        private void Spill(Vector2Int cell, Dictionary<ResourceType, int> found) {
            foreach ((ResourceType type, int amount) in found) {
                _resources.SpawnResource(new Vector3(cell.x, cell.y), type, amount);
            }
        }

        // В первый день обеим расам должно хватить на первые постройки и первого новичка,
        // а раскладывает припасы по открытой квартире, чтобы до них не пришлось ломать двери
        private void FillStartHome(PlacedHouse house) {
            int flat = house.GetStartRoom().Flat;
            List<LootContainer> containers = ActiveObjects<LootContainer>.All.Where(c => {
                Room room = _rooms.Get(c.Cell);
                return c.CanSearch && room.House == house && room.Storey == 0 && room.Plan.Flat == flat;
            }).ToList();
            if (containers.Count == 0) {
                return;
            }

            Random random = GetRandom(house.Position, SearchSalt);
            foreach (ResourceData extra in _config.StartHome) {
                containers[random.Next(containers.Count)].Hide(extra.ResourceType, extra.Amount);
            }
        }

        // У System.Random близкие зёрна дают похожие первые числа
        private static Random GetRandom(Vector2Int cell, int salt) => new((int)(CellHash.Get(cell, salt) & int.MaxValue));

        private static void Add(Dictionary<ResourceType, int> to, Dictionary<ResourceType, int> from) {
            foreach ((ResourceType type, int amount) in from) {
                to[type] = to.GetValueOrDefault(type) + amount;
            }
        }
    }
}
