using UnityEngine;

namespace LevelGeneration {
    // Балкон из слоёв, между которыми стоят люди
    public class Balcony : MonoBehaviour {
        [field: SerializeField]
        [field: Tooltip("Плита и вещи у стены")]
        public SpriteRenderer Back { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Перила, а у застеклённого ещё рама и крыша. Просвечивают вместе со стеной, иначе за ними не видно людей")]
        public WallDecor Front { get; private set; }
    }
}
