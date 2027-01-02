using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "LootConfig", menuName = "Scriptable Objects/Survival/LootConfig")]
    public class LootConfig : ScriptableObject {
        public List<SearchTable> Search = LootDefaults.GetSearch();
        public List<DismantleTable> Dismantle = LootDefaults.GetDismantle();
        public List<DoorTable> Doors = LootDefaults.GetDoors();

        [Tooltip("Этот хлам мешает порядку в комнате")]
        public List<FurnitureType> Junk = new() { FurnitureType.Boxes, FurnitureType.BasementJunk, FurnitureType.Mattress, FurnitureType.Stroller };

        [Tooltip("Обыск длится столько раз по полторы секунды")]
        public int SearchPoints = 3;

        [Tooltip("Точно лежит в стартовой квартире сверх обычной добычи, каждая строка — в одном предмете")]
        public List<ResourceData> StartHome = new() {
            new ResourceData { ResourceType = ResourceType.Seeds, Amount = 2 },
            new ResourceData { ResourceType = ResourceType.Seeds, Amount = 1 },
            new ResourceData { ResourceType = ResourceType.Wire, Amount = 2 },
            new ResourceData { ResourceType = ResourceType.Microchip, Amount = 1 },
            new ResourceData { ResourceType = ResourceType.Cloth, Amount = 2 },
            new ResourceData { ResourceType = ResourceType.MetalScraps, Amount = 3 },
            new ResourceData { ResourceType = ResourceType.MetalScraps, Amount = 3 },
            new ResourceData { ResourceType = ResourceType.Screwdriver, Amount = 1 }
        };

        [Header("Двери: какая доля выломана ещё до нас")]
        [Range(0f, 1f)]
        public float OpenEntrances = 0.7f;

        [Range(0f, 1f)]
        public float OpenFlats = 0.15f, OpenRooms = 0.5f, OpenBasements = 0.5f, OpenStorages = 0.15f, OpenGarages = 0.35f, OpenShops = 1f;

        [Tooltip("У обычной двери наличник стоит и при целом полотне, поэтому её здесь нет")]
        public List<DoorFrame> Frames = new();

        [Tooltip("Трещины поверх двери: чем дальше, тем ближе она к тому, чтобы вылететь")]
        public List<Sprite> Cracks = new();

        [Tooltip("Значок инструмента «убрать»")]
        public Sprite CleanIcon;

        // Темнота за проёмом в две клетки. Воротам гаража она мала
        public Sprite DoorwayShade;

        public Sprite GetShade(FurnitureType door) => door == FurnitureType.GarageGate ? null : DoorwayShade;

        public Sprite GetFrame(FurnitureType door) => Frames.Find(f => f.Door == door)?.Sprite;

        public DoorFrame GetEdgeOn(FurnitureType door) => Frames.Find(f => f.Door == door && f.LowFrame != null);

        [Header("Шум: за сколько клеток слышно")]
        public float SearchNoise = 8f;

        public float HitNoise = 14f, DismantleNoise = 16f, DoorHitNoise = 20f, DoorNoise = 30f, CraftNoise = 12f;
    }
}
