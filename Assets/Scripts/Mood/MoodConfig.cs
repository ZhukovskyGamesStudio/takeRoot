using System;
using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "MoodConfig", menuName = "Scriptable Objects/Survival/MoodConfig")]
    public class MoodConfig : ScriptableObject {
        [Header("Настроение")]
        public float Base = 50f;

        // Настроение тянется к сумме мыслей не сразу: пунктов в игровой час
        public float MoodPerHour = 12f;

        [Header("Радость пробуждения и ожидания")]
        public float AwakeningJoy = 20f;
        public float AwakeningDays = 7f;
        public int ModestColony = 6;
        public float ExpectationsPerSettler = 0.4f, MaxCrowdExpectations = 8f;
        public float ExpectationsPerBuilding = 0.4f, MaxWealthExpectations = 8f;

        [Header("Ступени настроения")]
        public float Sad = 35f;
        public float Broken = 15f;
        public float Happy = 75f;
        public float SadSpeed = 0.8f, BrokenSpeed = 0.6f, HappySpeed = 1.1f, InspiredSpeed = 1.4f;

        [Header("Срыв и вдохновение: часы и шанс в час")]
        public float HoursBeforeBreakdown = 1f;
        public float BreakdownChance = 0.35f, BreakdownHours = 3f, CalmHours = 24f, CalmMood = 25f;

        // После срыва столько часов нового не будет: игрок успевает помочь
        public float BreakdownPause = 12f;
        public float HoursBeforeInspiration = 3f;
        public float InspirationChance = 0.08f, InspirationHours = 5f, InspirationPause = 24f;

        [Header("Горе по погибшему, чужой расе вполовину")]
        public float Grief = 10f;
        public float GriefHours = 48f;

        [Header("Вред: доля шкалы в игровой час на градус или процент за пределом")]
        public float ColdPerDegree = 0.006f;
        public float ColdBase = 0.03f;
        public float HeatPerDegree = 0.006f, HeatBase = 0.03f;
        public float RustInRain = 0.07f, RustInDamp = 0.03f;
        public float RecoveryPerHour = 0.2f, RustRecoveryPerHour = 0.04f;

        // Во влажном, но не сыром воздухе ржавчина сходит медленнее во столько раз
        [Range(0f, 1f)]
        public float HumidRecovery = 0.5f;

        // Предупреждение, замедление и потеря здоровья
        public float Warning = 0.25f, Severe = 0.6f;
        public float HpLossPerHour = 5f;
        public float WarningSpeed = 0.9f, SevereSpeed = 0.6f;
        public float ThirstHpLossPerHour = 8f, NeglectHpLossPerHour = 2f, HpRecoveryPerHour = 2f;

        // В самой грязной комнате раны затягиваются медленнее во столько раз
        [Range(0f, 1f)]
        public float DirtyHpRecovery = 0.5f;

        // Без ухода слабеют, но сам по себе он не убивает: добивают холод, жажда и раны
        [Range(0f, 1f)]
        public float NeglectHpFloor = 0.4f;

        // На жаре растение сохнет, на морозе у робота садится батарея
        public float ExtremeThirst = 1.6f;

        [Header("Сон: сил в секунду и часы, когда растения ложатся")]
        public float SleepOnBed = 0.5f;
        public float SleepOnGround = 0.36f;
        public float BedtimeFrom = 21.5f, BedtimeTo = 4.5f, BedtimeEnergy = 75f;

        [Header("Приоритеты работ по умолчанию")]
        public List<WorkDefault> Works = new() {
            new WorkDefault(WorkType.Orders, 4, 4),
            new WorkDefault(WorkType.Repair, 1, 3),
            new WorkDefault(WorkType.Utilities, 2, 3),
            new WorkDefault(WorkType.Research, 2, 2),
            new WorkDefault(WorkType.Craft, 2, 2),
            new WorkDefault(WorkType.Farm, 3, 1),
            new WorkDefault(WorkType.Build, 3, 3),
            new WorkDefault(WorkType.Haul, 2, 2),
            new WorkDefault(WorkType.Care, 3, 3),
            new WorkDefault(WorkType.Clean, 1, 1)
        };

        [Tooltip("Один строитель на столько поселенцев каждой расы: стройка у него важнее приказов")]
        [Min(1)]
        public int SettlersPerBuilder = 3;

        public int GetPriority(Race race, WorkType work) {
            WorkDefault found = Works.Find(w => w.Work == work);
            return found == null ? 2 : race == Race.Plants ? found.Plants : found.Robots;
        }
    }

    [Serializable]
    public class WorkDefault {
        public WorkType Work;
        [Range(0, 4)]
        public int Plants, Robots;

        public WorkDefault(WorkType work, int plants, int robots) {
            Work = work;
            Plants = plants;
            Robots = robots;
        }
    }
}
