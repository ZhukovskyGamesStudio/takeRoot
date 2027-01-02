using System;
using System.Collections.Generic;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Что может лежать в мебели. Каждая находка выпадает сама по себе, поэтому шкаф бывает и пустым
    [Serializable]
    public class SearchTable {
        public List<FurnitureType> Furniture = new();

        [Tooltip("Пусто — в любой комнате. Подходит первая таблица из списка")]
        public List<RoomType> Rooms = new();

        public List<LootChance> Loot = new();

        public SearchTable() {
        }

        public SearchTable(IEnumerable<FurnitureType> furniture, IEnumerable<RoomType> rooms, params LootChance[] loot) {
            Furniture.AddRange(furniture);
            Rooms.AddRange(rooms);
            Loot.AddRange(loot);
        }
    }

    [Serializable]
    public class LootChance {
        public ResourceType Type;

        [Range(0f, 1f)]
        public float Chance;

        public int Min = 1, Max = 1;

        public LootChance() {
        }

        public LootChance(ResourceType type, float chance, int min = 1, int max = 1) {
            Type = type;
            Chance = chance;
            Min = min;
            Max = max;
        }
    }

    // Что остаётся от разобранного предмета и сколько его ломать
    [Serializable]
    public class DismantleTable {
        public List<FurnitureType> Furniture = new();
        public float Health;
        public List<LootChance> Loot = new();

        public DismantleTable() {
        }

        public DismantleTable(IEnumerable<FurnitureType> furniture, float health, params LootChance[] loot) {
            Furniture.AddRange(furniture);
            Health = health;
            Loot.AddRange(loot);
        }
    }

    [Serializable]
    public class DoorTable {
        public FurnitureType Door;
        public float Health;
        public bool IsMetal;

        public List<LootChance> Loot = new();
    }

    // Пустой косяк на месте выломанной двери
    [Serializable]
    public class DoorFrame {
        public FurnitureType Door;
        public Sprite Sprite;

        [Tooltip("Обломки на полу у боковой двери: отдельно от косяка, чтобы лежали под ногами")]
        public Sprite Debris;

        [Tooltip("Боковая дверь и её косяк, когда стена вокруг опущена")]
        public Sprite LowDoor, LowFrame;
    }
}
