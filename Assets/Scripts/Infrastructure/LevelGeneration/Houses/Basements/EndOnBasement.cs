using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Под домом торцом к нам. Магистрали идут в глубину экрана вдоль длинной стены напротив подъездов,
    // между ней и лестницами — поперечные ряды кладовых или техпомещения
    public class EndOnBasement : BasementLayout {
        private const int Length = ApartmentSection.Length, Width = 18, Passage = 20, PassageWidth = 8;

        private readonly bool _hasStorages;

        public EndOnBasement(HousePlan house, Random random, bool hasStorages) : base(house, random) {
            _hasStorages = hasStorages;
        }

        // Входных тамбуров подвал не касается: под ними земля
        public override void Build() {
            bool isOnRight = House.Entrances == Side.East;
            Vector2Int origin = new(isOnRight ? 0 : EndOnApartmentSection.PorchDepth, 0);
            Plan.Mains = new BasementFrame(origin, ApartmentSection.Depth, isOnRight).At(Passage, 1, PassageWidth, House.Size.y - 2);
            for (int section = 0; section < Sections; section++) {
                BasementFrame frame = new(origin + Vector2Int.up * (section * Length), ApartmentSection.Depth, isOnRight);
                AddCommon(frame, section);
                AddRow(frame, 1, 8);
                if (section == MainSection) {
                    AddInlets(frame);
                } else {
                    AddRow(frame, 10, 9);
                    AddRow(frame, 32, 8);
                }

                AddRow(frame, 41, 9);
            }
        }

        private void AddCommon(BasementFrame frame, int section) {
            AddRoom(RoomType.Stairwell, frame.At(1, 20, 11, 11));
            Plan.Stairs.Add(ApartmentSection.CreateStairs(frame.At(1, EndOnApartmentSection.StairsY, House.IsLowRise ? StairsPlan.WideWidth : StairsPlan.NarrowWidth, StairsPlan.DoubleDepth), House.Entrances == Side.East));
            // Перед лестницей, но не вплотную к узлу ввода: оборудование закрыло бы проём
            AddArch(frame.At(12, 22, 1, ArchWidth));
            AddRoom(RoomType.BasementPassage, frame.At(13, 20, 6, 11));
            AddArch(frame.At(Passage - 1, 20, 1, ArchWidth));
            AddRoom(RoomType.BasementPassage, frame.At(Passage, 1, PassageWidth, Length - 1));
            // Проём в стороне от труб
            if (section > 0) {
                AddArch(frame.At(Passage, 0, ArchWidth, 1));
            }
        }

        // Узел ввода у стены с подъездами перед лестницей, щитовая и склад за ней
        private void AddInlets(BasementFrame frame) {
            AddRoom(RoomType.BasementUtility, frame.At(1, 10, Width, 9));
            AddDoor(frame.At(17, 19, DoorWidth, 1));
            // Дверь склада — в углу, который не занят лестницей
            int storage = House.IsLowRise ? 9 : 8;
            AddRoom(RoomType.BasementSwitchroom, frame.At(storage + 2, 32, Width - storage - 1, 8));
            AddDoor(frame.At(13, 31, DoorWidth, 1));
            AddRoom(RoomType.BasementStorage, frame.At(1, 32, storage, 8));
            AddDoor(frame.At(storage - 1, 31, DoorWidth, 1));
        }

        // Поперечный ряд: коридорчик от прохода и кладовые за ним либо одно помещение
        private void AddRow(BasementFrame frame, int y, int depth) {
            AddArch(frame.At(Passage - 1, y, 1, ArchWidth));
            if (_hasStorages) {
                AddRoom(RoomType.BasementPassage, frame.At(1, y, Width, 3));
                AddCages(frame, 1, y + 4, Width, depth - 4, y + 3);
            } else {
                AddRoom(PickOpenRoom(), frame.At(1, y, Width, depth));
            }
        }
    }
}