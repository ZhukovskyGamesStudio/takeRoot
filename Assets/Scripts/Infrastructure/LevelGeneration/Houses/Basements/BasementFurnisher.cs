using System;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Оборудование узла ввода и щитовой, а в кладовых то, что жалко выбросить. Проходы пустые
    public class BasementFurnisher : RoomFurnisher {
        private const float CageShelfChance = 0.75f, PotatoChance = 0.45f, JunkChance = 0.55f, EmptyCageChance = 0.08f;

        // Кладовая жильца не шире этого, остальное — общий склад
        private const int MaxCageWidth = 7;

        // Столько клеток у наружной стены узла ввода занимают трубы с улицы
        private const int InletsDepth = 2;

        // Важнее того, насколько плотно предмет встаёт к соседним
        private const float PlaceWeight = 10f;

        private static readonly FurnitureType[] Small = { FurnitureType.Boxes, FurnitureType.Boxes, FurnitureType.Bicycle, FurnitureType.Stepladder, FurnitureType.HumanCrate, FurnitureType.Stroller };
        private static readonly FurnitureType[] Common = { FurnitureType.BasementJunk, FurnitureType.Boxes, FurnitureType.Stepladder, FurnitureType.Barrel, FurnitureType.HumanCrate, FurnitureType.Boards };
        private static readonly FurnitureType[] SchoolThings = { FurnitureType.SchoolDesk, FurnitureType.SchoolDesk, FurnitureType.GymBench, FurnitureType.OfficeBookshelf1, FurnitureType.Boxes, FurnitureType.BasementJunk };
        private static readonly FurnitureType[] KidsThings = { FurnitureType.KidsLockers, FurnitureType.ToyShelf, FurnitureType.Boxes, FurnitureType.HumanCrate, FurnitureType.BasementJunk };

        private readonly HousePlan _house;

        public BasementFurnisher(HousePlan plan, FurniturePlacer placer, Random random, HousePlan house) : base(plan, placer, random) {
            _house = house;
        }

        public void FurnishAll() {
            foreach (RoomPlan room in Plan.Rooms) {
                TryFurnish(room);
            }
        }

        public override bool TryFurnish(RoomPlan room) {
            switch (room.Type) {
                case RoomType.BasementUtility:
                    PlaceEquipment(room);
                    break;
                case RoomType.BasementSwitchroom:
                    PlaceRack(room);
                    break;
                case RoomType.BasementStorage when room.Bounds.width <= MaxCageWidth && _house.IsApartments:
                    FurnishCage(room);
                    break;
                case RoomType.BasementStorage:
                    FurnishStore(room);
                    break;
            }

            return true;
        }

        // Шкаф провайдера в углу, у двери остаётся стена под щит. Он выше всего, что ставят перед чужой комнатой, но больше ему стоять негде
        private void PlaceRack(RoomPlan room) {
            const FurnitureType rack = FurnitureType.TelecomRack;
            int left = room.Bounds.xMin, right = room.Bounds.xMax - FurnitureShapes.Get(rack).Width, y = room.Bounds.yMax - 1;
            Func<Vector2Int, float> far = FarFromDoor(room);
            Vector2Int[] corners = { new(left, y), new(right, y) };
            Plan.Furniture.Add(new FurniturePlan { Type = rack, Position = corners.OrderByDescending(far).First(), Wall = Side.North });
        }

        // Вдоль дальней стены: вода у глухого угла, тепло ближе к двери. Приямок в дальнем от двери углу
        private void PlaceEquipment(RoomPlan room) {
            PlaceAwayFromInlets(room, FurnitureSets.AtBackWall(FurnitureType.WaterMeterNode));
            if (_house.IsTall) {
                PlaceAwayFromInlets(room, FurnitureSets.AtBackWall(FurnitureType.WaterPump));
            }

            PlaceAwayFromInlets(room, FurnitureSets.AtBackWall(FurnitureType.HeatSubstation));
            PlaceAwayFromInlets(room, new FurnitureGroup().Add(FurnitureType.SumpPit), p => -PlaceWeight * PlaceWeight * p.y);
        }

        private void PlaceAwayFromInlets(RoomPlan room, FurnitureGroup group, Func<Vector2Int, float> preference = null) {
            RectInt bounds = room.Bounds;
            int width = group.Items[0].Footprint.width;
            Func<Vector2Int, float> far = FarFromDoor(room);
            Placer.TryPlace(room, group, p => {
                bool isAtInlets = _house.Entrances switch {
                    Side.West => p.x < bounds.xMin + InletsDepth,
                    Side.East => p.x + width > bounds.xMax - InletsDepth,
                    _ => p.y < bounds.yMin + InletsDepth
                };
                return isAtInlets ? float.NegativeInfinity : far(p) + (preference?.Invoke(p) ?? 0f);
            });
        }

        private Func<Vector2Int, float> FarFromDoor(RoomPlan room) {
            float door = Plan.Passages.First(p => p.HasDoor && HousePart.IsBeside(p, room)).Area.center.x;
            return position => PlaceWeight * Mathf.Abs(position.x - door);
        }

        private void FurnishCage(RoomPlan room) {
            if (Random.Chance(EmptyCageChance)) {
                return;
            }

            Chance(CageShelfChance, room, FurnitureSets.AtBackWall(FurnitureType.BasementShelf));
            Chance(PotatoChance, room, FurnitureSets.AtSideWall(FurnitureType.PotatoBin));
            Chance(JunkChance, room, FurnitureSets.AtBackWall(FurnitureType.BasementJunk));
            for (int i = Random.Range(1, 2); i > 0; i--) {
                TryPlaceFirst(room, FurnitureSets.AtBackWall(Random.Pick(Small)), FurnitureSets.AtSideWall(FurnitureType.Boxes));
            }
        }

        // Стеллажи вдоль дальней стены, остальное как поставили
        private void FurnishStore(RoomPlan room) {
            FurnitureType[] things = _house.IsSchool ? SchoolThings : _house.IsPublic ? KidsThings : Common;
            int width = room.Bounds.width;
            for (int i = Random.Range(1, Mathf.Max(1, width / 6)); i > 0; i--) {
                Placer.TryPlace(room, FurnitureSets.AtBackWall(FurnitureType.BasementShelf));
            }

            for (int i = Random.Range(2, 2 + width / 5); i > 0; i--) {
                FurnitureType type = Random.Pick(things);
                TryPlaceFirst(room, FurnitureSets.AtBackWall(type), FurnitureSets.AtSideWall(type));
            }
        }
    }
}