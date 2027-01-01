using System;
using System.Collections.Generic;

namespace Survival {
    // Один окрас: все кадры существа
    [Serializable]
    public class CreatureCoat {
        public List<CreatureAnimation> Animations = new();
    }
}
