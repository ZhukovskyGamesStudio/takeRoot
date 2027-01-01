using UnityEngine;

namespace AI {
    // Кто, что и куда несёт жечь. Сама топка — дело построек, поэтому здесь она просто объект
    public class Settler_Refuel {
        public Component Target;
        public IResourceSource Source;
        public ResourceType Type;
        public int Amount;
        public bool IsInHands;
    }
}
