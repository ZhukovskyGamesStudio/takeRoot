using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Под малоэтажкой длинной стороной к нам: сарайчики по сторонам от лестницы и вдоль прохода
    public class LowRiseBasement : BasementLayout {
        private const int Length = LowRiseSection.Length, Middle = 12, MiddleDepth = 6, Passage = 19, PassageDepth = 7, Width = 10;

        public LowRiseBasement(HousePlan house, Random random) : base(house, random) { }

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
                    AddRoom(RoomType.BasementPassage, frame.At(1, 1, Width, 4));
                    AddArch(frame.At(11, 1, 1, ArchWidth));
                    AddCages(frame, 1, 6, Width, 5, 5);
                    AddCages(frame, 1, Middle, Width, MiddleDepth, Passage - 1);
                }
            }
        }

        private void AddCommon(BasementFrame frame, int section) {
            AddRoom(RoomType.Stairwell, frame.At(12, 1, 11, 10));
            Plan.Stairs.Add(ApartmentSection.CreateStairs(LowRiseSection.GetStairs(section), false));
            AddDoor(frame.At(21, 11, DoorWidth, 1));
            AddRoom(RoomType.BasementPassage, frame.At(12, Middle, 11, MiddleDepth));
            AddArch(frame.At(16, Passage - 1, ArchWidth, 1));
            AddRoom(RoomType.BasementPassage, frame.At(1, Passage, Length - 1, PassageDepth));
            if (section > 0) {
                AddArch(frame.At(0, Passage, 1, ArchWidth));
            }
        }

        // Узел ввода и щитовая по разные стороны от лестницы, рядом остаётся место на несколько кладовых
        private void AddInlets(BasementFrame left, BasementFrame right) {
            AddRoom(RoomType.BasementUtility, left.At(1, 1, Width, 10));
            AddDoor(left.At(9, 11, DoorWidth, 1));
            AddRoom(RoomType.BasementPassage, left.At(6, Middle, 5, MiddleDepth));
            AddArch(left.At(11, Middle, 1, ArchWidth));
            AddCages(left, 1, Middle, 4, MiddleDepth, Passage - 1);

            AddRoom(RoomType.BasementSwitchroom, right.At(1, 1, 6, 10));
            AddDoor(right.At(1, 11, DoorWidth, 1));
            AddRoom(RoomType.BasementPassage, right.At(1, Middle, Width, MiddleDepth));
            AddArch(right.At(11, Middle, 1, ArchWidth));
            AddRoom(RoomType.BasementPassage, right.At(8, 1, 3, 4));
            AddArch(right.At(11, 1, 1, ArchWidth));
            AddCages(right, 8, 6, 3, 5, 5);
        }
    }
}