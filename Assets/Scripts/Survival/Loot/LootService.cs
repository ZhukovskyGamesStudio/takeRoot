namespace Survival {
    // Каркас: обыск по-старому идёт через IResourceManager.SpawnSearchLoot
    public class LootService : ILootService {
        public bool CanSearch(GridObject target) => false;

        public void Search(GridObject target, AI.Settler settler) {
        }

        public void Dismantle(GridObject target, AI.Settler settler) {
        }

        public void Enrich(Room room, ResourceType type, int amount) {
        }
    }
}
