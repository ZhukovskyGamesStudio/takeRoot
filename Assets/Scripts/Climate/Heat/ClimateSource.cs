using UnityEngine;

namespace Survival {
    // Готовый источник тепла, влаги и света для префаба. Пока объект включён, комната его чувствует
    public class ClimateSource : MonoBehaviour, INamedClimateSource {
        [SerializeField]
        [Tooltip("Как назвать причину в карточке помещения")]
        private string _nameKey = "приборы";

        [field: SerializeField]
        public float Heat { get; private set; }

        [field: SerializeField]
        public float Moisture { get; private set; }

        [field: SerializeField]
        [field: Range(0f, 1f)]
        public float Light { get; private set; }

        public string NameKey => _nameKey;
        public Vector2Int Cell => Vector2Int.RoundToInt(transform.position);

        public void Set(float heat, float moisture = 0f, float light = 0f) {
            Heat = heat;
            Moisture = moisture;
            Light = light;
        }

        public void SetName(string nameKey) {
            _nameKey = nameKey;
        }

        private void OnEnable() {
            ActiveObjects<IClimateSource>.Add(this);
        }

        private void OnDisable() {
            ActiveObjects<IClimateSource>.Remove(this);
        }
    }
}
