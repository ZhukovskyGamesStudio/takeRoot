using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    [CreateAssetMenu(fileName = "FilthConfig", menuName = "Scriptable Objects/Survival/FilthConfig")]
    public class FilthConfig : ScriptableObject {
        [Header("Рисунки: строки — виды и ступени, столбцы — варианты")]
        public Texture2D Sheet;
        public Material Material;

        [Tooltip("Отметки приказа не зависят от света")]
        public Material MarkMaterial;
        public Color MarkColor = new(1f, 0.96f, 0.8f, 1f);

        [Header("Сколько земли набирается на ноги, 1 — с сухого газона")]
        public float FromSoil = 1f;
        public float FromPavement = 0.3f;

        [Tooltip("Прибавка на мокрой земле и в слякоть, во сколько раз")]
        public float WetBonus = 1.5f;
        public float SlushBonus = 0.7f;

        [Header("Сколько её остаётся на полу")]
        [Tooltip("Шанс испачкать клетку при единице земли на ногах")]
        [Range(0f, 1f)]
        public float DropChance = 0.1f;

        [Range(0f, 1f)]
        public float LeftAfterDrop = 0.6f, LeftAfterStep = 0.94f;

        [Tooltip("Животные пачкают и с чистыми лапами")]
        [Range(0f, 1f)]
        public float AnimalMess = 0.03f;

        [Header("Чистота комнаты")]
        [Tooltip("Средняя ступень грязи на клетку, при которой чистота — ноль")]
        public float FilthyAverage = 1.2f;

        [Range(0f, 1f)]
        public float Dirty = 0.7f, Filthy = 0.4f, Tidy = 0.9f;

        [Header("Уборка")]
        [Tooltip("Секунд на одну ступень одной клетки")]
        public float CleanTime = 1f;

        [Tooltip("Без приказа комнату начинают убирать ниже этой чистоты и тогда домывают до конца")]
        [Range(0f, 1f)]
        public float StartCleaning = 0.94f;

        [Header("Чужие дома к началу игры: доля грязных клеток")]
        [Range(0f, 1f)]
        public float Abandoned = 0.13f;

        [Range(0f, 1f)]
        public float StartHome = 0.07f;

        [Tooltip("Общие места и хозяйственные помещения грязнее комнат во столько раз")]
        public float CommonPlaces = 1.6f;
        public List<RoomType> CommonRooms = new() {
            RoomType.Hall, RoomType.Stairwell, RoomType.Landing, RoomType.Tambour, RoomType.Vestibule, RoomType.Garage, RoomType.Workshop, RoomType.Shed, RoomType.Storeroom, RoomType.Transformer,
            RoomType.HeatPoint, RoomType.BasementPassage, RoomType.BasementUtility, RoomType.BasementStorage, RoomType.BasementSwitchroom
        };

        [Tooltip("Пол здесь земляной, пачкать нечего")]
        public List<RoomType> EarthRooms = new() { RoomType.Cellar };
    }
}
