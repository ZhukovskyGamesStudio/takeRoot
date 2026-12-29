using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Подвал детского сада: дальний пролёт целиком и середина до передней стены. Под игровыми его нет
    public class KindergartenBasement : BasementLayout {
        private const int FrontDepth = 12, FrontWall = FrontDepth + 1, BackWall = 25, Middle = 27, MiddleWidth = 28, WingWidth = 25;
        private const int Passage = 20, PassageDepth = BackWall - Passage, StoreY = FrontWall + 1, StoreDepth = Passage - StoreY - 1;
        private const int UtilityWidth = 18;

        public KindergartenBasement(HousePlan house, Random random) : base(house, random) { }

        public override void Build() {
            Plan.Mains = new RectInt(1, Passage, House.Size.x - 2, PassageDepth);
            AddRoom(RoomType.BasementPassage, new RectInt(Middle, StoreY, MiddleWidth, BackWall - StoreY));
            Plan.Stairs.Add(ApartmentSection.CreateFlight(new Vector2Int(Middle + 11, BackWall - 2 * StairsPlan.Depth), -1));
            AddWing(1, Middle - 1);
            AddWing(Middle + MiddleWidth + 1, Middle + MiddleWidth);
            AddRoom(RoomType.BasementUtility, new RectInt(Middle, 1, UtilityWidth, FrontDepth));
            AddDoor(new RectInt(Middle + UtilityWidth - DoorWidth, FrontWall, DoorWidth, 1));
            AddRoom(RoomType.BasementSwitchroom, new RectInt(Middle + UtilityWidth + 1, 1, MiddleWidth - UtilityWidth - 1, FrontDepth));
            AddDoor(new RectInt(Middle + UtilityWidth + 1, FrontWall, DoorWidth, 1));
        }

        // Склады спиной к игровым, двери в проход
        private void AddWing(int x, int archX) {
            AddRoom(RoomType.BasementPassage, new RectInt(x, Passage, WingWidth, PassageDepth));
            AddArch(new RectInt(archX, Passage, 1, ArchWidth));
            const int width = (WingWidth - 1) / 2;
            foreach (int store in new[] { x, x + width + 1 }) {
                AddRoom(RoomType.BasementStorage, new RectInt(store, StoreY, width, StoreDepth));
                AddDoor(new RectInt(store + Random.Range(0, width - DoorWidth), Passage - 1, DoorWidth, 1));
            }
        }
    }
}