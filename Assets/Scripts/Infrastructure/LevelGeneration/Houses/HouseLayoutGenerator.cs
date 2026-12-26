using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Планировка дома: какие комнаты есть, какого они размера и как соединены. Обычные дома строят по нескольким
    // проверенным схемам, поэтому случайны только схема, размеры и отражение, а не сами стены.
    // Внутри класса улица всегда снизу, а для другой стороны улицы готовый план отражается
    public class HouseLayoutGenerator {
        // Полтора метра: в коридоре можно разойтись
        private const int CorridorDepth = 3;
        private const int DoorWidth = 2;
        private const int ArchWidth = 3;
        private const float StudyChance = 0.35f;
        private const float WorkshopChance = 0.3f;
        private const float PantryChance = 0.6f;
        private const int MaxSizeAttempts = 100;

        // Кухонный гарнитур стоит у северной стены. Если там же и вход из гостиной, кухня шире на дверь
        private const int WideKitchen = 10;

        private readonly Random _random;
        private readonly List<(RoomType type, RectInt[] parts)> _rooms = new();
        private readonly List<PassagePlan> _passages = new();

        public HouseLayoutGenerator(Random random) {
            _random = random;
        }

        public HousePlan Generate(HouseScheme scheme, bool isStreetOnNorth) {
            _rooms.Clear();
            _passages.Clear();
            if (scheme == HouseScheme.TwoStoreys) {
                return BuildTwoStoreys();
            }

            switch (scheme) {
                case HouseScheme.OneBedroom:
                    BuildOneBedroom(isStreetOnNorth);
                    break;
                case HouseScheme.TwoBedrooms:
                    BuildTwoBedrooms(isStreetOnNorth);
                    break;
                default:
                    BuildCentralCorridor();
                    break;
            }

            if (scheme != HouseScheme.CentralCorridor && _random.Chance(WorkshopChance)) {
                AddWorkshop();
            }

            return CreatePlan(_random.Chance(0.5f), isStreetOnNorth);
        }

        // Гостиная с кухней слева, прихожая с санузлом справа, спальня в глубине
        private void BuildOneBedroom(bool isKitchenEnteredFromNorth) {
            const int hall = 4, bathDepth = 5;
            int living = _random.Range(isKitchenEnteredFromNorth ? WideKitchen : 9, 11);
            int bath = _random.Range(5, 6);
            int north = _random.Range(7, 8);
            int south = bathDepth + 1 + CorridorDepth;
            int hallX = living + 2;
            int bathX = hallX + hall + 1;
            int corridorY = bathDepth + 2;
            int right = hall + 1 + bath;

            AddRoom(RoomType.LivingRoom, new RectInt(1, 1, living, south));
            AddRoom(RoomType.Hall, new RectInt(hallX, 1, hall, south), new RectInt(hallX, corridorY, right, CorridorDepth));
            AddRoom(RoomType.Bathroom, new RectInt(bathX, 1, bath, bathDepth));
            AddRoom(RoomType.Kitchen, new RectInt(1, south + 2, living, north));
            AddRoom(RoomType.Bedroom, new RectInt(hallX, south + 2, right, north));

            AddDoor(hallX + _random.Range(0, hall - DoorWidth), 0, true);
            AddSideArch(living + 1, corridorY);
            AddDoor(bathX + _random.Range(0, 1), bathDepth + 1);
            AddDoor(hallX + right - DoorWidth - _random.Range(0, 1), south + 1);
            AddKitchenPassage(living, south + 1, isKitchenEnteredFromNorth);
        }

        // Большая гостиная на всю южную часть и коридор от прихожей к санузлу и двум спальням
        private void BuildTwoBedrooms(bool isKitchenEnteredFromNorth) {
            int living = 0, hall = 0, second = 0, kitchen = 0, bath = 0, first = 0;
            for (int i = 0; i < MaxSizeAttempts; i++) {
                living = _random.Range(9, 11);
                hall = _random.Range(4, 5);
                second = _random.Range(8, 9);
                kitchen = isKitchenEnteredFromNorth ? WideKitchen : _random.Range(8, 9);
                bath = _random.Range(5, 6);
                first = living + hall + second - kitchen - bath;
                bool isBathNearCorridor = kitchen + bath >= living + 2;
                if (isBathNearCorridor && first >= 8 && first <= 10) {
                    break;
                }
            }

            int south = _random.Range(7, 8), north = _random.Range(7, 8);
            int corridorY = south + 2, northY = corridorY + CorridorDepth + 1;
            int hallX = living + 2, secondX = hallX + hall + 1;
            int bathX = kitchen + 2, firstX = bathX + bath + 1;

            AddRoom(RoomType.LivingRoom, new RectInt(1, 1, living, south + 1 + CorridorDepth));
            AddRoom(RoomType.Hall, new RectInt(hallX, 1, hall, south + 1 + CorridorDepth),
                new RectInt(hallX, corridorY, hall + 1 + second, CorridorDepth));
            AddRoom(PickSecondBedroom(), new RectInt(secondX, 1, second, south));
            AddRoom(RoomType.Kitchen, new RectInt(1, northY, kitchen, north));
            AddRoom(RoomType.Bathroom, new RectInt(bathX, northY, bath, north));
            AddRoom(RoomType.Bedroom, new RectInt(firstX, northY, first, north));

            AddDoor(hallX + _random.Range(0, hall - DoorWidth), 0, true);
            AddSideArch(living + 1, corridorY);
            AddDoor(secondX + _random.Range(0, 1), south + 1);
            AddDoor(Mathf.Max(bathX, hallX), northY - 1);
            AddDoor(firstX + _random.Range(0, 1), northY - 1);
            AddKitchenPassage(Mathf.Min(kitchen, living), northY - 1, isKitchenEnteredFromNorth);
        }

        // Прихожая посередине, по бокам гостиная и кухня, за поперечным коридором спальни и санузел
        private void BuildCentralCorridor() {
            int living = 0, hall = 0, kitchen = 0, bath = 0, first = 0, second = 0;
            for (int i = 0; i < MaxSizeAttempts; i++) {
                living = _random.Range(9, 11);
                hall = _random.Range(4, 5);
                kitchen = _random.Range(8, 9);
                bath = _random.Range(5, 6);
                first = _random.Range(8, 9);
                second = living + hall + kitchen - bath - first;
                if (second >= 7 && second <= 9) {
                    break;
                }
            }

            const int pantry = 3;
            int width = living + hall + kitchen + 2;
            int south = 8, north = _random.Range(7, 8);
            int corridorY = south + 2, northY = corridorY + CorridorDepth + 1;
            int hallX = living + 2, kitchenX = hallX + hall + 1;
            int bathX = first + 2, secondX = bathX + bath + 1;
            bool hasPantry = _random.Chance(PantryChance);
            int corridorX = hasPantry ? pantry + 2 : 1;

            AddRoom(RoomType.LivingRoom, new RectInt(1, 1, living, south));
            AddRoom(RoomType.Hall, new RectInt(hallX, 1, hall, south + 1 + CorridorDepth),
                new RectInt(corridorX, corridorY, width - corridorX + 1, CorridorDepth));
            AddRoom(RoomType.Kitchen, new RectInt(kitchenX, 1, kitchen, south));
            AddRoom(RoomType.Bedroom, new RectInt(1, northY, first, north));
            AddRoom(RoomType.Bathroom, new RectInt(bathX, northY, bath, north));
            AddRoom(PickSecondBedroom(), new RectInt(secondX, northY, second, north));
            if (hasPantry) {
                AddRoom(RoomType.Pantry, new RectInt(1, corridorY, pantry, CorridorDepth));
                AddArch(new RectInt(pantry + 1, corridorY, 1, 2));
            }

            AddDoor(hallX + _random.Range(0, hall - DoorWidth), 0, true);
            AddSideArch(living + 1, _random.Range(3, 5));
            AddSideArch(kitchenX - 1, _random.Range(3, 4));
            AddDoor(first - 1 - _random.Range(0, 1), northY - 1);
            AddDoor(_random.Chance(0.5f) ? bathX : bathX + bath - DoorWidth, northY - 1);
            AddDoor(secondX + _random.Range(0, 1), northY - 1);
        }

        // Внизу гостиная, кухня и прихожая с лестницей у дальней стены, наверху холл и две спальни, у хозяйской своя ванная.
        // Такие дома стоят только на той стороне улицы, что смотрит на нас: иначе они закрыли бы свой двор и дорожку
        private HousePlan BuildTwoStoreys() {
            const int south = 7, hall = StairsPlan.Width + 3;
            bool isMirrored = _random.Chance(0.5f);
            int living = _random.Range(9, 10), north = _random.Range(7, 8), bath = _random.Range(5, 6);
            int width = living + 1 + hall, hallX = living + 2, northY = south + 2;
            int kitchen = width - bath - 1;
            const int pantry = 3;
            bool hasPantry = _random.Chance(PantryChance);

            AddRoom(RoomType.LivingRoom, new RectInt(1, 1, living, south));
            AddRoom(RoomType.Hall, new RectInt(hallX, 1, hall, south));
            AddRoom(RoomType.Kitchen, new RectInt(1, northY, hasPantry ? kitchen - pantry - 1 : kitchen, north));
            AddRoom(RoomType.Bathroom, new RectInt(width - bath + 1, northY, bath, north));
            if (hasPantry) {
                AddRoom(RoomType.Pantry, new RectInt(kitchen - pantry + 1, northY, pantry, north));
                AddArch(new RectInt(kitchen - pantry, northY + _random.Range(1, 2), 1, 2));
            }

            AddDoor(hallX + _random.Range(1, hall - DoorWidth - 1), 0, true);
            AddSideArch(living + 1, 1);
            // Дверь — в том конце стены, который лестница оставила свободным
            AddDoor(width - DoorWidth + 1, northY - 1);
            AddKitchenPassage(living, northY - 1, false);
            RectInt stairs = new(hallX, south + 1 - StairsPlan.Depth, StairsPlan.Width, StairsPlan.Depth);
            HousePlan plan = CreatePlan(isMirrored, false, stairs);

            _rooms.Clear();
            _passages.Clear();
            const int ensuite = 6, landingX = ensuite + 2;
            int main = _random.Range(10, 11);
            AddRoom(RoomType.Bathroom, new RectInt(1, 1, ensuite, south));
            AddRoom(RoomType.Landing, new RectInt(landingX, 1, width - landingX + 1, south));
            AddRoom(RoomType.Bedroom, new RectInt(1, northY, main, north));
            AddRoom(PickSecondBedroom(), new RectInt(main + 2, northY, width - main - 1, north));
            AddDoor(_random.Range(1, ensuite - DoorWidth), northY - 1);
            AddDoor(landingX, northY - 1);
            AddDoor(width - DoorWidth + 1, northY - 1);
            plan.Upper = CreatePlan(isMirrored, false, stairs);
            return plan;
        }

        // Пристройка со своим входом с улицы
        private void AddWorkshop() {
            int x = _rooms.SelectMany(r => r.parts).Max(p => p.xMax) + 1;
            int width = _random.Range(7, 8);
            AddRoom(RoomType.Workshop, new RectInt(x, 1, width, _random.Range(8, 9)));
            AddDoor(x + (width - DoorWidth) / 2, 0, true);
        }

        private RoomType PickSecondBedroom() => _random.Chance(StudyChance) ? RoomType.Study : RoomType.Bedroom;

        private void AddRoom(RoomType type, params RectInt[] parts) => _rooms.Add((type, parts));

        private void AddArch(RectInt area) => _passages.Add(new PassagePlan { Area = area });

        private void AddSideArch(int x, int y) => AddArch(new RectInt(x, y, 1, ArchWidth));

        private void AddKitchenPassage(int width, int y, bool isKitchenEnteredFromNorth) {
            if (isKitchenEnteredFromNorth) {
                AddDoor(1, y);
            } else if (_random.Chance(0.5f)) {
                AddDoor(_random.Range(1, width - DoorWidth + 1), y);
            } else {
                AddArch(new RectInt(_random.Range(1, width - ArchWidth + 1), y, ArchWidth, 1));
            }
        }

        private void AddDoor(int x, int y, bool isEntrance = false) {
            _passages.Add(new PassagePlan { Area = new RectInt(x, y, DoorWidth, 1), HasDoor = true, IsEntrance = isEntrance });
        }

        private HousePlan CreatePlan(bool isMirrored, bool isStreetOnNorth, RectInt? stairs = null) {
            Vector2Int size = new(_rooms.SelectMany(r => r.parts).Max(p => p.xMax) + 1, _rooms.SelectMany(r => r.parts).Max(p => p.yMax) + 1);
            RectInt Reflect(RectInt rect) => new(isMirrored ? size.x - rect.xMax : rect.x, isStreetOnNorth ? size.y - rect.yMax : rect.y,
                rect.width, rect.height);

            HousePlan plan = new() { Size = size };
            plan.Rooms.AddRange(_rooms.Select(r => new RoomPlan(r.type, r.parts.Select(Reflect).ToArray())));
            foreach (PassagePlan passage in _passages) {
                passage.Area = Reflect(passage.Area);
                plan.Passages.Add(passage);
            }

            if (stairs != null) {
                // Внизу заходят с того конца, где дверь
                plan.Stairs = new StairsPlan { Area = Reflect(stairs.Value), IsRisingRight = isMirrored };
            }

            // Стены — всё, что вплотную окружает комнаты
            foreach (Vector2Int cell in plan.Rooms.SelectMany(r => r.Cells).ToList()) {
                for (int x = -1; x <= 1; x++) {
                    for (int y = -1; y <= 1; y++) {
                        Vector2Int neighbour = cell + new Vector2Int(x, y);
                        if (!plan.IsFloor(neighbour)) {
                            plan.Walls.Add(neighbour);
                        }
                    }
                }
            }

            return plan;
        }
    }

    public enum HouseScheme {
        OneBedroom,
        TwoBedrooms,
        CentralCorridor,
        TwoStoreys
    }
}
