using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    [System.Serializable]
    public struct AnomalyLight {
        public Color Color;
        public float Radius;
    }

    [CreateAssetMenu(fileName = "AnomalyConfig", menuName = "Scriptable Objects/Survival/AnomalyConfig")]
    public class AnomalyConfig : ScriptableObject {
        [Header("Размещение, клетки")]
        public Vector2Int Count = new(5, 7);
        public Vector2 Radius = new(2f, 3f);
        public float StartDistance = 22f;
        public float Gap = 22f;
        public float NoticeRadius = 9f;

        [Header("Жарка")]
        public float ScorcherHeat = 14f;
        public float ScorcherLight = 0.5f;
        [Range(0f, 1f)]
        public float ScorcherWound = 0.06f;

        [Header("Студень")]
        public float JellyHeat = -14f;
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
        public float EmberHeat = 7f, EmberMoisture = -8f;
        public float FrostHeat = -7f, FrostMoisture = 8f;
        public float GlowLight = 0.6f;

        [Header("Вид")]
        public Material Material;
        public Material WarpMaterial;

        // Доски из материала общего пола: сквозь жарку видны их стыки
        public Texture2D CommonFloor;

        // Зыбь не светится, а электра светит только вспышкой
        public AnomalyLight ScorcherGlow = new() { Color = new Color(0.62f, 0.3f, 0.12f), Radius = 6f };
        public AnomalyLight JellyGlow = new() { Color = new Color(0.16f, 0.42f, 0.36f), Radius = 5f };

        public AnomalyLight GetLight(AnomalyType type) => type switch {
            AnomalyType.Scorcher => ScorcherGlow,
            AnomalyType.Jelly => JellyGlow,
            _ => default
        };

        public static ResourceType GetArtifact(AnomalyType type) => type switch {
            AnomalyType.Scorcher => ResourceType.ArtifactEmber,
            AnomalyType.Jelly => ResourceType.ArtifactFrost,
            AnomalyType.Electra => ResourceType.ArtifactGlow,
            _ => ResourceType.ArtifactCalm
        };
    }
}
