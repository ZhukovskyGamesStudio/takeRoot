using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace LevelGeneration {
    // Из чего собираются сгенерированные дома и улица: только готовые префабы и тайлы
    [CreateAssetMenu(fileName = "LevelGenerationConfig", menuName = "Scriptable Objects/LevelGenerationConfig", order = 0)]
    public class LevelGenerationConfig : ScriptableObject {
        [field: SerializeField]
        public AYellowpaper.SerializedCollections.SerializedDictionary<FurnitureType, GridObject> Prefabs { get; private set; } = new();

        [field: SerializeField]
        public TileBase Grass { get; private set; }

        [field: SerializeField]
        public TileBase Sidewalk { get; private set; }

        [field: SerializeField]
        public TileBase Road { get; private set; }

        [field: SerializeField]
        public TileBase RoadMarking { get; private set; }

        [field: SerializeField]
        public TileBase Crossing { get; private set; }

        [field: SerializeField]
        public TileBase Floor { get; private set; }

        [field: SerializeField]
        public TileBase InnerWall { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Стена, видимая с улицы: кирпич вместо обоев")]
        public TileBase StreetWall { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Плитка в санузле: два тайла чётного ряда, затем два нечётного")]
        public List<TileBase> BathroomTiles { get; private set; }

        [field: SerializeField]
        public Material TileMaterial { get; private set; }
    }
}
