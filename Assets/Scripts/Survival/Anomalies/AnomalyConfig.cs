using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "AnomalyConfig", menuName = "Scriptable Objects/Survival/AnomalyConfig")]
    public class AnomalyConfig : ScriptableObject {
        [Header("Размещение, клетки")]
        public Vector2Int Count = new(5, 7);
        public Vector2 Radius = new(2f, 3f);
        public float StartDistance = 22f;
        public float Gap = 22f;
        public float NoticeRadius = 9f;

        [Header("Жарка")]
        public float ScorcherHeat = 32f;
        public float ScorcherLight = 0.5f;
        [Range(0f, 1f)]
        public float ScorcherWound = 0.06f;

        [Header("Студень")]
        public float JellyHeat = -30f;
        public float JellyMoisture = 25f;
        public float JellySpeed = 0.4f;
        [Range(0f, 1f)]
        public float JellyWound = 0.02f;

        [Header("Электра")]
        public float ElectraPeriod = 7f;
        public float ElectraLight = 0.3f;
        [Range(0f, 1f)]
        public float ElectraPlantWound = 0.15f;
        [Range(0f, 1f)]
        public float ElectraRobotWound = 0.05f;
        public float ElectraCharge = 30f;

        // Заряд роботу рядом, в секунду: вдвое быстрее розетки
        public float ElectraChargeSpeed = 20f;

        [Header("Зыбь")]
        public float RippleRate = 0.3f;

        [Header("Артефакты")]
        public float ArtifactEveryDays = 2.5f;
        public int MaxLying = 3;

        // На полу артефакт действует слабее, чем на витрине
        [Range(0f, 1f)]
        public float OnFloor = 0.5f;
        public float EmberHeat = 14f, EmberMoisture = -10f;
        public float FrostHeat = -14f, FrostMoisture = 10f;
        public float GlowLight = 0.6f;

        [Header("Вид")]
        public Material Material;
        public Color ScorcherColor = new(1f, 0.45f, 0.1f), JellyColor = new(0.2f, 0.85f, 0.6f), ElectraColor = new(0.55f, 0.8f, 1f), RippleColor = new(0.75f, 0.55f, 1f);

        public Color GetColor(AnomalyType type) => type switch {
            AnomalyType.Scorcher => ScorcherColor,
            AnomalyType.Jelly => JellyColor,
            AnomalyType.Electra => ElectraColor,
            _ => RippleColor
        };

        public static ResourceType GetArtifact(AnomalyType type) => type switch {
            AnomalyType.Scorcher => ResourceType.ArtifactEmber,
            AnomalyType.Jelly => ResourceType.ArtifactFrost,
            AnomalyType.Electra => ResourceType.ArtifactGlow,
            _ => ResourceType.ArtifactCalm
        };
    }
}
