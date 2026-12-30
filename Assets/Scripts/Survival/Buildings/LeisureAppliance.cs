using UnityEngine;

namespace Survival {
    // Телевизор и патефон: рядом с ними отдыхают
    public class LeisureAppliance : Appliance, ILeisurePlace {
        [field: Header("Отдых")]
        [field: SerializeField]
        public RaceFlags Races { get; private set; }

        [field: SerializeField]
        public float Radius { get; private set; } = 6f;

        [field: SerializeField]
        public string ThoughtKey { get; private set; }

        [field: SerializeField]
        public float ThoughtValue { get; private set; } = 6f;

        protected override void OnEnable() {
            base.OnEnable();
            ActiveObjects<ILeisurePlace>.Add(this);
        }

        protected override void OnDisable() {
            base.OnDisable();
            ActiveObjects<ILeisurePlace>.Remove(this);
        }
    }
}
