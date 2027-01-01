using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "CrowdConfig", menuName = "Scriptable Objects/Survival/CrowdConfig")]
    public class CrowdConfig : ScriptableObject {
        [Header("Толпа: дни и игровые часы")]
        public int FirstDay = 3;
        public Vector2Int DaysBetween = new(3, 4);
        public Vector2 ArrivalHours = new(12f, 22f);
        public float WarningHours = 6f;
        public Vector2Int Size = new(8, 13);

        // С каждым приходом толпа больше
        public int GrowthPerPass = 1;

        // Идёт быстрее, чем бродят одиночки
        public float WalkSpeed = 2.1f;

        // Что роняют по дороге
        [Range(0f, 1f)]
        public float DropChance = 0.15f;
        public List<ResourceType> Drops = new() { ResourceType.MetalScraps, ResourceType.EmptyBottle, ResourceType.Cloth };
        public Vector2Int DropAmount = new(1, 2);
    }
}
