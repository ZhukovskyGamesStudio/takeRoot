using Survival;

namespace AI {
    // Кто, что и в какую топку несёт
    public class Settler_Refuel {
        public Burner Burner;
        public IResourceSource Source;
        public ResourceType Type;
        public int Amount;
        public bool IsInHands;
    }
}
