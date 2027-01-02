using System;
using UnityEngine;

namespace LevelGeneration {
    [Serializable]
    public class StairwellPaint {
        [field: SerializeField]
        public StairwellKind Kind { get; private set; }

        [field: SerializeField]
        public Color Rail { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Полосы краски по краям ступеней")]
        public Color Side { get; private set; }
    }
}
