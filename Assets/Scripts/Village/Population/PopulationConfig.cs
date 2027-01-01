using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "PopulationConfig", menuName = "Scriptable Objects/Survival/PopulationConfig")]
    public class PopulationConfig : ScriptableObject {
        [field: SerializeField]
        public List<SpeciesConfig> Species { get; private set; } = new();

        [field: SerializeField]
        public int MaxOfRace { get; private set; } = 25;

        [field: Header("Старт"), SerializeField]
        public List<Subrace> StartSettlers { get; private set; } = new() { Subrace.Chamomile, Subrace.Succulent, Subrace.Chamomile, Subrace.Toster, Subrace.Lamp, Subrace.Toster };

        [field: SerializeField]
        public List<ResourceData> PlantsKit { get; private set; } = new() {
            new ResourceData { ResourceType = ResourceType.Planks, Amount = 12 },
            new ResourceData { ResourceType = ResourceType.Dirt, Amount = 20 },
            new ResourceData { ResourceType = ResourceType.Cloth, Amount = 2 },
            new ResourceData { ResourceType = ResourceType.Seeds, Amount = 1 }
        };

        [field: SerializeField]
        public List<ResourceData> RobotsKit { get; private set; } = new() {
            new ResourceData { ResourceType = ResourceType.MetalScraps, Amount = 16 },
            new ResourceData { ResourceType = ResourceType.Planks, Amount = 4 },
            new ResourceData { ResourceType = ResourceType.Wire, Amount = 2 }
        };

        // Спящие на клетке. Первый всегда в стартовом доме
        [field: Header("Спящие"), SerializeField]
        public Vector2Int SleepingRobots { get; private set; } = new(8, 14);

        [field: SerializeField]
        public Vector2Int SleepingPlants { get; private set; } = new(2, 3);

        // Кадры «спит» и искорка находки
        [field: SerializeField]
        public List<Sprite> SleepIcons { get; private set; } = new();

        [field: SerializeField]
        [field: Tooltip("Мерцает над роботами, которых можно починить")]
        public List<Sprite> SparkIcons { get; private set; } = new();

        [field: SerializeField]
        public MainInfoData SleepingRobotInfo { get; private set; }

        [field: SerializeField]
        public MainInfoData SleepingPlantInfo { get; private set; }

        // Холоднее растение не проснётся, сколько его ни поливай
        [field: SerializeField]
        public float WakingTemperature { get; private set; } = 10f;

        [field: Header("Проращиватель"), SerializeField]
        public List<ResourceData> SproutCost { get; private set; } = new() {
            new ResourceData { ResourceType = ResourceType.Seeds, Amount = 3 },
            new ResourceData { ResourceType = ResourceType.Dirt, Amount = 4 }
        };

        // Светлый день длится часов четырнадцать, поэтому росток растёт около трёх суток
        [field: SerializeField]
        public PlantNeeds SproutNeeds { get; private set; } = new() {
            GrowHours = 42f, DryHours = 24f, WitherHours = 16f, ThirstyWater = 0.4f, FullLight = 0.35f, Temperatures = new Vector4(8f, 18f, 28f, 36f), Bearable = new Vector2(8f, 36f), SevereDegrees = 5f
        };

        [field: Header("Ремонтный стенд"), SerializeField]
        public List<ResourceData> RepairCost { get; private set; } = new() {
            new ResourceData { ResourceType = ResourceType.MetalScraps, Amount = 4 },
            new ResourceData { ResourceType = ResourceType.Wire, Amount = 3 },
            new ResourceData { ResourceType = ResourceType.Microchip, Amount = 1 }
        };

        [field: SerializeField]
        public List<ResourceData> AssembleCost { get; private set; } = new() {
            new ResourceData { ResourceType = ResourceType.MetalScraps, Amount = 14 },
            new ResourceData { ResourceType = ResourceType.Wire, Amount = 8 },
            new ResourceData { ResourceType = ResourceType.Microchip, Amount = 3 }
        };

        // Один удар мастера — две секунды
        [field: SerializeField]
        public int RepairPoints { get; private set; } = 30;

        [field: SerializeField]
        public int AssemblePoints { get; private set; } = 90;

        // Заряд, чтобы проснуться, и докуда дотягивается провод
        [field: SerializeField]
        public float WakingCharge { get; private set; } = 60f;

        [field: SerializeField]
        public float WireLength { get; private set; } = 8f;

        [field: Header("Гости"), SerializeField]
        public int FirstGuestDay { get; private set; } = 5;

        [field: SerializeField]
        public Vector2Int DaysBetweenGuests { get; private set; } = new(3, 5);

        // Столько игровых часов гость ждёт ответа, потом уходит
        [field: SerializeField]
        public float GuestWaitHours { get; private set; } = 24f;

        public SpeciesConfig Get(Subrace subrace) => Species.Find(s => s.Subrace == subrace);
    }
}
