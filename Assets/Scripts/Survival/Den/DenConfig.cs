using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "DenConfig", menuName = "Scriptable Objects/Survival/DenConfig")]
    public class DenConfig : ScriptableObject {
        [Header("Распорядок, игровые часы")]
        public float WakeHour = 7f;
        public float SleepHour = 21f;
        public float MealHours = 0.8f;
        public float BaitMealHours = 3f;
        public float TrapHours = 5f;

        [Header("Ходьба, клеток в секунду")]
        public float WalkSpeed = 1.5f;
        public float ChaseSpeed = 2.35f;

        [Header("Чутьё, клетки")]
        public float NoticeRadius = 9f;
        public float RoarRadius = 7f;
        public float ChaseRadius = 9f;
        public float LoseRadius = 17f;

        // Докуда достаёт лапой: вбок от середины и вверх-вниз. Ближе морда прошла бы сквозь поселенца
        public float HitRadius = 4.2f;
        public Vector2 HitHeight = new(-1.3f, 2f);
        public float SwingSeconds = 0.22f;
        public float StrikeSeconds = 0.9f;
        public float SniffSeconds = 3f;
        public float RoarSeconds = 2.5f;
        public float ChaseSeconds = 16f;
        public float CalmSeconds = 5f;

        // После погони столько не обращает внимания на поселенцев
        public float IgnoreSeconds = 40f;

        // Спящий слышит во столько раз хуже
        public float SleepDeafness = 2.5f;

        [Range(0f, 1f)]
        public float HitWound = 0.4f;

        [Header("Где бродит, клетки от берлоги")]
        public float RoamRadius = 70f;
        public float HungryRoamRadius = 130f;

        // Первые дни к дому поселенцев не подходит
        public int ShyDays = 4;
        public float ShyDistance = 45f;
        public float BaitRadius = 90f;

        [Header("Чем отваживают от берлоги")]
        public float FarBait = 25f;
        public float FarBaitDistance = 35f;
        public float ColdPerHour = 3f;
        public float LightPerHour = 3f;
        public float NoiseAtNight = 4f;
        public float RecoverPerDay = 4f;

        [Header("Добыча внутри")]
        public List<DenLoot> Loot = new() {
            new DenLoot { Type = ResourceType.CleanedPlank, Amount = 30 },
            new DenLoot { Type = ResourceType.CleanedMetal, Amount = 25 },
            new DenLoot { Type = ResourceType.Cloth, Amount = 20 },
            new DenLoot { Type = ResourceType.Wire, Amount = 20 },
            new DenLoot { Type = ResourceType.Microchip, Amount = 12 },
            new DenLoot { Type = ResourceType.Seeds, Amount = 15 },
            new DenLoot { Type = ResourceType.Coal, Amount = 25 }
        };

        // Холодильники кладовой
        public float StoreroomCold = -14f;

        [Header("Рисунки")]
        public Material Material;

        // Метка светится и ночью
        public Material MarkMaterial;
        public Sprite[] Walk, Run, Swipe, Idle, Sniff, Roar, Sit, Sleep, Snore;
        public Sprite Track, SideTrack, Mark, Claw;
    }

    [Serializable]
    public class DenLoot {
        public ResourceType Type;
        public int Amount;
    }
}
