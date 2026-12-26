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
        [field: Tooltip("Стена над проёмом: внутри дома и со стороны улицы")]
        public TileBase InnerLintel { get; private set; }

        [field: SerializeField]
        public TileBase StreetLintel { get; private set; }

        [field: SerializeField]
        public WallDecor DoorFrame { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Окно, каким его видно из комнаты и с улицы")]
        public WallDecor InnerWindow { get; private set; }

        [field: SerializeField]
        public WallDecor StreetWindow { get; private set; }

        [field: SerializeField]
        public WallDecor OpenCurtains { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Закрывают окно целиком и не пропускают свет")]
        public WallDecor ClosedCurtains { get; private set; }

        [field: SerializeField]
        [field: Tooltip("Всё, что висит на стенах")]
        public AYellowpaper.SerializedCollections.SerializedDictionary<WallItemType, WallDecor> WallItems { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Дома на улице берут стили по очереди, поэтому соседние не похожи")]
        public List<HouseStyle> Styles { get; private set; }

        [field: SerializeField]
        public Material TileMaterial { get; private set; }
    }
}
