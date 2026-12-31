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

        [Header("Одиночки, что бродят по привычке")]
        public int Loners = 2;
        public int LonersFromDay = 2;

        [Header("Повадки, клетки и секунды")]
        public float WalkSpeed = 2.1f;
        public float ChaseSpeed = 2.6f;
        public float SightInDark = 3.5f;
        public float SightInLight = 11f;
        public float LampRadius = 18f;
        public float FearRadius = 8f;
        public float HitRadius = 1.2f;
        public float ChaseSeconds = 9f;
        public float LingerSeconds = 14f;
        public float IgnoreSeconds = 25f;

        // Схватив кого-то, надолго уходит по своим делам: иначе один гуляка калечит весь дом за день
        public float SatedSeconds = 180f;

        // Пойманного остальные пока не замечают: толпа из семи убивала одного на месте, и спасти его было нельзя
        public float SpareSeconds = 45f;

        [Range(0f, 1f)]
        public float HitWound = 0.22f;

        [Range(0f, 1f)]
        public float DoorBreakChance = 0.2f;

        // Что роняют по дороге
        [Range(0f, 1f)]
        public float DropChance = 0.15f;
        public List<ResourceType> Drops = new() { ResourceType.MetalScraps, ResourceType.EmptyBottle, ResourceType.Cloth };
        public Vector2Int DropAmount = new(1, 2);
    }
}
