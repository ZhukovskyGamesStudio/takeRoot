using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Под домом длинной стороной к нам. Стены стоят под несущими: передний пролёт с лестницей, средний под санузлами и дальний с магистралями
    public class FrontBasement : BasementLayout {
        private const int Length = ApartmentSection.Length, Middle = 12, Passage = 21, PassageDepth = 7;

        private readonly bool _hasStorages;

        public FrontBasement(HousePlan house, Random random, bool hasStorages) : base(house, random) {
            _hasStorages = hasStorages;
        }

        public override void Build() {
            Plan.Mains = new RectInt(1, Passage, House.Size.x - 2, PassageDepth);
            for (int section = 0; section < Sections; section++) {
                Vector2Int origin = new(section * Length, 0);
                BasementFrame left = new(origin, Length + 1, false), right = new(origin, Length + 1, true);
                AddCommon(left, section);
                if (section == MainSection) {
                    AddInlets(left, right);
                    continue;
                }

                foreach (BasementFrame frame in new[] { left, right }) {
                    AddFront(frame);
                    AddMiddle(frame, _hasStorages);
                }
            }
        }

        private void AddCommon(BasementFrame frame, int section) {
            Plan.Stairs.Add(ApartmentSection.CreateStairs(FrontApartmentSection.GetStairs(section), false));
            const int liftWall = FrontApartmentSection.LiftWall;
            if (House.IsTall) {
                // Рядом с лестницей приямок лифта
                AddRoom(RoomType.Stairwell, frame.At(20, 1, 7, 10), frame.At(27, 1, 4, liftWall - 1));
                AddRoom(RoomType.LiftShaft, frame.At(28, liftWall + 1, 3, 10 - liftWall));
            } else {
                AddRoom(RoomType.Stairwell, frame.At(20, 1, 11, 10));
            }

            AddDoor(frame.At(House.IsTall ? 25 : 29, 11, DoorWidth, 1));
            AddRoom(RoomType.BasementPassage, frame.At(17, Middle, 17, 8));

            AddArch(frame.At(24, Passage - 1, ArchWidth, 1));
            AddRoom(RoomType.BasementPassage, frame.At(1, Passage, Length - 1, PassageDepth));
            if (section > 0) {
                AddArch(frame.At(0, Passage, 1, ArchWidth));
            }
        }

        // Узел ввода у стены с подъездами, позади него пустое помещение для труб. Щитовая с другой стороны, под жилой комнатой: над ней сухо
        private void AddInlets(BasementFrame left, BasementFrame right) {
            AddRoom(RoomType.BasementUtility, left.At(1, 1, 18, 10));
            AddDoor(left.At(17, 11, DoorWidth, 1));
            AddMiddle(left, false);
            AddRoom(RoomType.BasementSwitchroom, right.At(1, 1, 8, 10));
            AddDoor(right.At(1, 11, DoorWidth, 1));
            AddRoom(RoomType.BasementStorage, right.At(10, 1, 9, 10));
            AddDoor(right.At(17, 11, DoorWidth, 1));
            AddMiddle(right, false);
        }

        private void AddFront(BasementFrame frame) {
            AddArch(frame.At(19, 1, 1, ArchWidth));
            if (_hasStorages) {
                AddRoom(RoomType.BasementPassage, frame.At(1, 1, 18, 4));
                AddCages(frame, 1, 6, 18, 5, 5);
            } else {
                AddRoom(PickOpenRoom(), frame.At(1, 1, 18, 10));
            }
        }

        private void AddMiddle(BasementFrame frame, bool hasCages) {
            AddArch(frame.At(16, Middle, 1, ArchWidth));
            AddRoom(RoomType.BasementPassage, frame.At(1, Middle, 15, hasCages ? 3 : 8));
            if (hasCages) {
                AddCages(frame, 1, Middle + 4, 15, 4, Middle + 3);
            }
        }
    }
}