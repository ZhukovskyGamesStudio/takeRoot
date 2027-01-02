using System;
using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Рисунки одной лестницы. Слои по порядку: бетон, крашеные края ступеней, перила и перила на площадке. Два последних и края серые, их красят
    [Serializable]
    public class StairwellView {
        [field: SerializeField]
        public StairwellKind Kind { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Первый марш стоит не у стены, и у него перила с обеих сторон")]
        public bool IsOpen { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Тень на полу под ступенями. Над проёмом её нет")]
        public Sprite Shade { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Ступени наверх")]
        public List<Sprite> Up { get; private set; }

        [field: SerializeField]
        [field: Tooltip("То же, если марш у стены, а площадка выходит за её конец: перила у неё с обеих сторон")]
        public List<Sprite> UpCorner { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Проём в полу, под которым видна лестница снизу")]
        public List<Sprite> Down { get; private set; }

        [field: SerializeField]
        [field: Tooltip("То же на последнем этаже: над первым маршем ограждение")]
        public List<Sprite> DownLast { get; private set; }

        [field: SerializeField]
        [field: Tooltip("То же, если и за проёмом проход: ограждение и с дальней стороны")]
        public List<Sprite> DownFree { get; private set; }
    }
}
