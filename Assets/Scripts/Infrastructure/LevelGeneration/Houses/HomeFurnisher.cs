using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Обставляет жилые комнаты так, как это делают их хозяева: сначала то, без чего комната не комната, потом остальное, если влезет
    public class HomeFurnisher : RoomFurnisher {
        private const int BigLivingRoom = 66, BigKitchen = 80, BigBathroom = 45;

        private static readonly FurnitureType[] Plants = { FurnitureType.Ficus, FurnitureType.Sansevieria };

        private readonly Household _household;
        // Ковёр в гостиной один на всю квартиру: узорчатый у старших, ромбами у молодых
        private readonly FurnitureType _rug;

        public HomeFurnisher(HousePlan plan, FurniturePlacer placer, Random random) : base(plan, placer, random) {
            _household = plan.Household;
            float classicChance = _household switch { Household.Pensioners => 0.85f, Household.Couple => 0.15f, _ => 0.45f };
            _rug = random.Chance(classicChance) ? FurnitureType.CarpetClassic : FurnitureType.CarpetModern;
        }

        // Спальни нет: спят там же, где смотрят телевизор. В двухэтажном доме спальни наверху
        private bool IsOneRoom => Plan.Upper == null && Plan.Rooms.All(r => r.Type != RoomType.Bedroom);

        public override bool TryFurnish(RoomPlan room) {
            bool isPlaced = room.Type switch {
                RoomType.Hall => TryFurnishHall(room),
                RoomType.LivingRoom => TryFurnishLivingRoom(room),
                RoomType.Kitchen => TryFurnishKitchen(room),
                RoomType.Bedroom => TryFurnishBedroom(room),
                RoomType.Study => TryFurnishStudy(room),
                RoomType.Bathroom => TryFurnishBathroom(room) && TryPlaceBathMat(room),
                RoomType.Toilet => TryFurnishToilet(room),
                RoomType.Pantry => TryFurnishPantry(room),
                _ => TryFurnishLanding(room)
            };
            if (isPlaced && !_household.IsLivedIn()) {
                LeaveJunk(room);
            }

            return isPlaced;
        }

        // Стиралка стоит в ванной, а если там тесно, то на кухне или в кладовке
        public void PlaceWashingMachine() {
            if (_household == Household.Renovation || _household == Household.Vacant && Random.Chance(0.6f)) {
                return;
            }

            // В частных домах и просторных ванных она уже стоит, см. TryFurnishBathroom
            FurnitureGroup machine = FurnitureSets.AtBackWall(FurnitureType.WashingMachine);
            if (Plan.Furniture.Any(f => f.Type == FurnitureType.WashingMachine)) {
                return;
            }

            RoomType[] places = { RoomType.Bathroom, RoomType.Kitchen, RoomType.Pantry };
            places.SelectMany(type => Plan.Rooms.Where(r => r.Type == type)).Any(room => Placer.TryPlace(room, machine));
        }

        // Коробки и ящики вдоль стен: одни ещё не разобрали, другие уже не заберут
        private void LeaveJunk(RoomPlan room) {
            if (room.Type is RoomType.Bathroom or RoomType.Toilet or RoomType.Pantry) {
                return;
            }

            if (_household == Household.Renovation) {
                Chance(HasInFlat(FurnitureType.Stepladder) ? 0f : 0.45f, room, FurnitureSets.AtBackWall(FurnitureType.Stepladder));
            }

            for (int i = Random.Range(_household == Household.Renovation ? 1 : 0, 2); i > 0; i--) {
                TryPlaceAnySide(room, FurnitureSets.InCorner(Random.Chance(0.75f) ? FurnitureType.Boxes : FurnitureType.HumanCrate));
            }
        }

        private bool TryFurnishHall(RoomPlan room) {
            if (!_household.IsLivedIn()) {
                return true;
            }

            PassagePlan entrance = Plan.Passages.First(p => p.IsEntrance && IsNear(room, p));
            Vector2 door = entrance.Area.center;
            float NearDoor(Vector2Int position) => -0.6f * Vector2.Distance(position, door);

            // Куртки висят у самой двери: в шкафу или на вешалке, рядом обувь
            bool hasWardrobe = Random.Chance(_household switch { Household.Tenants or Household.Students => 0.15f, _ => 0.55f }) && TryPlaceAnySide(room, FurnitureSets.SideWardrobe(), NearDoor);
            if (!hasWardrobe && !TryPlaceAnySide(room, FurnitureSets.AtSideWall(FurnitureType.ClothesHanger), NearDoor)) {
                return false;
            }

            // Больше одной вешалки в квартире не держат
            if (hasWardrobe) {
                Chance(0.6f, room, FurnitureSets.AtSideWall(FurnitureType.ClothesHanger), NearDoor);
            }

            // Высокая прихожая встаёт только у наружной стены: у внутренней она закрыла бы комнату за ней
            if (!hasWardrobe && _household is not (Household.Students or Household.Tenants)) {
                Chance(0.8f, room, FurnitureSets.AtBackWall(FurnitureType.Hallway), NearDoor);
            }

            // Куртки уже висят в ней, вешалка рядом только загораживает проход
            bool hasHallway = Has(room, FurnitureType.Hallway);
            if (hasHallway) {
                Placer.Remove(Plan.Furniture.Last(f => f.Type == FurnitureType.ClothesHanger));
            }

            Chance(0.75f, room, FurnitureSets.AtBackWall(FurnitureType.ShoeBench), NearDoor);
            Chance(hasHallway ? 0f : _household == Household.Pensioners ? 0.6f : 0.25f, room, FurnitureSets.AtSideWall(FurnitureType.Drawer), NearDoor);
            Chance(_household is Household.Couple or Household.Family ? 0.5f : 0.25f, room, Commode());
            // Проходной угол в глубине коридора занимают тем, что не влезло в комнаты
            Chance(_household is Household.Pensioners or Household.Tenants ? 0.2f : 0.05f, room, FurnitureSets.AtBackWall(FurnitureType.HumanShelfes));
            Chance(0.08f, room, FurnitureSets.AtBackWall(FurnitureType.Bicycle));
            Chance(_household is Household.Family or Household.Couple ? 0.2f : 0f, room, FurnitureSets.AtBackWall(FurnitureType.Stroller), NearDoor);
            Chance(HasInFlat(FurnitureType.Vacuum) ? 0f : 0.12f, room, FurnitureSets.AtBackWall(FurnitureType.Vacuum));
            FurnitureType matType = Random.Chance(0.6f) ? FurnitureType.BathMat : FurnitureType.Carpet;
            Vector2Int mat = new(entrance.Area.xMin, room.Cells.Contains(entrance.Area.position + Vector2Int.up) ? entrance.Area.y + 1 : entrance.Area.y - FurnitureShapes.Get(matType).Depth);
            if (Random.Chance(0.8f)) {
                Placer.TryPlace(room, FurnitureSets.Flat(matType), p => p == mat ? 0f : float.NegativeInfinity);
            }

            return true;
        }

        private bool TryFurnishLivingRoom(RoomPlan room) {
            if (!_household.IsLivedIn()) {
                // Старый диван новым жильцам
                Chance(_household == Household.Vacant ? 0.45f : 0f, room, SideSofa());
                return true;
            }

            bool hasBed = IsOneRoom && Random.Chance(_household switch { Household.Pensioners => 0.75f, Household.Couple => 0.7f, Household.Students => 1f, _ => 0.4f });
            if (hasBed ? !TryFurnishBedsitter(room) : !TryPlaceSofaAndTv(room)) {
                return false;
            }

            if (_household == Household.Pensioners || IsOneRoom) {
                PlaceStorage(room);
            }

            Chance(_household == Household.Students ? 0.3f : 0.8f, room, FurnitureSets.AtSideWall(FurnitureType.FloorLamp), NearSofaOrBed(room));
            if (!Has(room, FurnitureType.WallUnit) && _household is not (Household.Couple or Household.Students)) {
                TryPlaceAnySide(room, FurnitureSets.AtBackWall(FurnitureType.Bookshelf));
            }

            bool isRoomy = !Has(room, FurnitureSets.SideSofas) && !Has(room, FurnitureType.Bed, FurnitureType.BedDouble);
            if (!isRoomy || !Random.Chance(_household == Household.Family ? 0.5f : 0.25f) || !TryPlaceAnySide(room, SideSofa())) {
                Chance(_household switch { Household.Pensioners => 0.8f, Household.Students => 0.2f, _ => 0.55f }, room, Armchair(), NearSofaOrBed(room));
            }

            // Большой стол для гостей, а у кого нет кабинета, рабочее место у окна
            if (!IsOneRoom && room.Cells.Count >= BigLivingRoom) {
                Chance(_household is Household.Pensioners or Household.Family ? 0.5f : 0.25f, room, FurnitureSets.DiningTable(3).KeepClear(-1, 0).KeepClear(5, 0), CloseToCenter(room, 5, 3));
            }

            bool hasStudy = Plan.Rooms.Any(r => r.Type == RoomType.Study);
            float deskChance = hasStudy ? 0f : _household switch { Household.Pensioners => 0f, Household.Students => 0.9f, _ => IsOneRoom ? 0.7f : 0.35f };
            if (Random.Chance(deskChance)) {
                PlaceDesk(room);
            }

            Chance(_household switch { Household.Students => 0.2f, Household.Pensioners => 0.7f, _ => 0.5f }, room, Commode());
            Chance(_household switch { Household.Pensioners => 0.7f, Household.Students or Household.Tenants => 0.15f, _ => 0.5f }, room, Plant());
            Chance(0.15f, room, FurnitureSets.AtBackWall(FurnitureType.DryingRack));
            if (_household == Household.Family) {
                Chance(IsOneRoom ? 0.8f : 0.25f, room, FurnitureSets.AtBackWall(FurnitureType.ToyShelf));
            }

            return true;
        }

        private bool TryPlaceSofaAndTv(RoomPlan room) {
            bool hasCarpet = Random.Chance(_household switch { Household.Pensioners => 1f, Household.Couple => 0.5f, Household.Tenants => 0.4f, _ => 0.75f });
            FurnitureType? rug = hasCarpet ? _rug : null;
            bool hasTable = Random.Chance(_household switch { Household.Couple => 0.75f, Household.Pensioners => 0.35f, _ => 0.5f });
            // Стенка с посудой и книгами занимает полстены. Телевизор тогда у окна
            float wallUnitChance = _household switch { Household.Pensioners => 0.75f, Household.Family => 0.5f, Household.Tenants => 0.4f, _ => 0.15f };
            if (Random.Chance(wallUnitChance) && TryPlaceAnySide(room, FurnitureSets.SofaByWallUnit(Random, rug, hasTable))) {
                Chance(0.8f, room, new FurnitureGroup().Add(FurnitureType.TvTableBack, 0, 0, Side.South));
                return true;
            }

            FurnitureGroup[] layouts = { FurnitureSets.SofaAndTv(room, rug, hasTable), FurnitureSets.SofaByTv(Random, rug, hasTable) };
            return TryPlaceFirst(room, Random.Chance(0.4f) ? layouts.Reverse().ToArray() : layouts);
        }

        // Кровать в углу, остальное как поместится
        private bool TryFurnishBedsitter(RoomPlan room) {
            bool isDouble = _household == Household.Couple;
            if (!(isDouble && TryPlaceFirst(room, FurnitureSets.DoubleBed(1), FurnitureSets.DoubleBed(0))) && !TryPlaceFirst(room, FurnitureSets.SingleBed(true), FurnitureSets.SingleBed(false))) {
                return false;
            }

            if (_household == Household.Students) {
                TryPlaceAnySide(room, FurnitureSets.SingleBed(false));
            }

            if (!TryPlaceAnySide(room, FurnitureSets.SofaByTv(Random, Random.Chance(0.6f) ? _rug : null, false))) {
                Chance(0.9f, room, FurnitureSets.AtBackWall(FurnitureType.TvTable));
                // Гостям нужно на что-то сесть
                if (!TryPlaceAnySide(room, SideSofa())) {
                    TryPlaceFirst(room, FurnitureSets.SideArmchair(), FurnitureSets.FrontArmchair());
                }
            }

            return true;
        }

        private bool TryFurnishKitchen(RoomPlan room) {
            if (_household is Household.Renovation or Household.Vacant) {
                // Гарнитур остался от прежних хозяев, холодильник увезли
                bool isOld = _household == Household.Vacant || Random.Chance(0.4f);
                return !isOld || TryPlaceAnySide(room, FurnitureSets.KitchenWithoutFridge());
            }

            if (!TryPlaceAnySide(room, FurnitureSets.KitchenLine())) {
                return false;
            }

            int chairs = _household switch { Household.Family => 3, Household.Couple => 2, Household.Tenants => 1, _ => 2 };
            FurnitureGroup middle = FurnitureSets.DiningTable(chairs), atWall = FurnitureSets.DiningTableAtWall(chairs), small = FurnitureSets.SmallTable(chairs);
            // Между спинкой стула и плитой надо открыть духовку. Где на это нет места, стулья стоят только сбоку от стола
            float AwayFromStove(Vector2Int position) => position.y + 6 > room.Bounds.yMax ? float.NegativeInfinity : 0f;
            Func<Vector2Int, float> center = CloseToCenter(room, 5, 3);
            bool isInMiddle = room.Cells.Count >= BigKitchen || Random.Chance(_household switch { Household.Family => 0.6f, Household.Couple => 0.4f, _ => 0.2f });
            bool isTablePlaced = isInMiddle && Placer.TryPlace(room, middle, p => center(p) + AwayFromStove(p))
                || (_household is Household.Students or Household.Tenants || Random.Chance(0.4f) ? new[] { small, atWall } : new[] { atWall, small }).Any(t => TryPlaceAnySide(room, t, AwayFromStove))
                || Placer.TryPlace(room, middle, p => center(p) + AwayFromStove(p))
                || Placer.TryPlace(room, FurnitureSets.DiningTable(2), p => center(p) - 4f * Mathf.Max(0, p.y + 5 - room.Bounds.yMax))
                || TryPlaceFirst(room, FurnitureSets.DiningTableAtWall(1), FurnitureSets.SmallTable(1));
            Chance(_household == Household.Pensioners ? 0.35f : 0.7f, room, FurnitureSets.AtBackWall(FurnitureType.MicrowaveCabinet));
            return isTablePlaced;
        }

        private bool TryFurnishBedroom(RoomPlan room) {
            // Хозяйская спальня самая большая, остальные детские, если в доме есть дети. Единственную спальню часто отдают ребёнку
            List<RoomPlan> bedrooms = Plan.Rooms.Where(r => r.Type == RoomType.Bedroom).OrderByDescending(r => r.Cells.Count).ToList();
            bool isMain = bedrooms[0] == room, isForChild = !isMain || bedrooms.Count == 1 && Random.Chance(0.5f);
            switch (_household) {
                case Household.Renovation:
                    // Хозяева ночуют там же, где красят
                    Chance(isMain ? 0.5f : 0f, room, FurnitureSets.Mattress());
                    return true;
                case Household.Vacant:
                    Chance(0.4f, room, Random.Chance(0.5f) ? FurnitureSets.Mattress() : FurnitureSets.SingleBed(false));
                    return true;
                case Household.Students:
                    return TryFurnishSharedRoom(room);
                case Household.Family when isForChild:
                    return TryFurnishNursery(room);
            }

            bool isDouble = isMain && !(_household == Household.Pensioners && Random.Chance(0.35f)) && !(_household == Household.Tenants && Random.Chance(0.5f));
            FurnitureGroup[] beds = isDouble
                ? new[] { FurnitureSets.DoubleBed(2), FurnitureSets.DoubleBed(1), FurnitureSets.DoubleBed(0), FurnitureSets.SingleBed(true) }
                : new[] { FurnitureSets.SingleBed(true), FurnitureSets.SingleBed(false) };
            bool hasSpareBed = !isDouble && isMain;
            if (!beds.Any(bed => Placer.TryPlaceTogether(() => TryPlaceAnySide(room, bed), () => TryPlaceStorage(room))) && !TryPlaceFirst(room, beds)) {
                return false;
            }

            if (hasSpareBed) {
                TryPlaceAnySide(room, FurnitureSets.SingleBed(false));
            }

            if (_household is Household.Family or Household.Couple) {
                Chance(_household == Household.Family ? 0.4f : 0.15f, room, FurnitureSets.AtBackWall(FurnitureType.Crib), NearSofaOrBed(room));
            }

            PlaceStorage(room);
            Chance(_household == Household.Tenants ? 0.3f : 0.65f, room, FurnitureSets.AtSideWall(FurnitureType.FloorLamp), NearSofaOrBed(room));
            Chance(_household == Household.Tenants ? 0.2f : 0.55f, room, Commode());
            if (Random.Chance(_household switch { Household.Pensioners => 0.1f, Household.Couple => 0.6f, _ => 0.4f })) {
                PlaceDesk(room);
            }

            Chance(_household == Household.Pensioners ? 0.5f : 0.15f, room, Armchair());
            Chance(0.2f, room, Plant());
            Chance(0.15f, room, FurnitureSets.AtBackWall(FurnitureType.IroningBoard));
            Chance(0.12f, room, FurnitureSets.AtBackWall(FurnitureType.DryingRack));
            Chance(_household switch { Household.Pensioners => 0.9f, Household.Tenants => 0.3f, _ => 0.6f }, room, FurnitureSets.Flat(FurnitureType.Carpet), CloseToCenter(room, 2, 3));
            return true;
        }

        // Кровать, стол для уроков, игрушки под окном и место, где играют на полу
        private bool TryFurnishNursery(RoomPlan room) {
            // Двое детей спят друг над другом, если кровать не закроет соседнюю комнату
            if (!Random.Chance(0.45f) || !TryPlaceAnySide(room, FurnitureSets.BunkBed())) {
                if (!TryPlaceFirst(room, FurnitureSets.SingleBed(true), FurnitureSets.SingleBed(false))) {
                    return false;
                }

                Chance(0.35f, room, FurnitureSets.SingleBed(false));
            }

            PlaceDesk(room);
            Chance(0.85f, room, FurnitureSets.AtBackWall(FurnitureType.ToyShelf));
            Chance(0.8f, room, FurnitureSets.Flat(FurnitureType.Carpet), CloseToCenter(room, 2, 3));
            PlaceStorage(room);
            return true;
        }

        // Две кровати, стол и общий шкаф
        private bool TryFurnishSharedRoom(RoomPlan room) {
            if (!TryPlaceFirst(room, FurnitureSets.SingleBed(true), FurnitureSets.SingleBed(false))) {
                return false;
            }

            Chance(0.8f, room, FurnitureSets.SingleBed(false));
            TryPlaceFirst(room, FurnitureSets.SideDesk(Random), FurnitureSets.FrontDesk(Random));
            PlaceStorage(room);
            return true;
        }

        private bool TryFurnishStudy(RoomPlan room) {
            if (!_household.IsLivedIn()) {
                return true;
            }

            if (_household == Household.Family) {
                return TryFurnishNursery(room);
            }

            if (_household == Household.Students) {
                return TryFurnishSharedRoom(room);
            }

            if (!TryPlaceFirst(room, FurnitureSets.SideDesk(Random), FurnitureSets.FrontDesk(Random))) {
                return false;
            }

            foreach (FurnitureType shelf in new[] { FurnitureType.OfficeBookshelf1, FurnitureType.OfficeBookshelf2 }.OrderBy(_ => Random.Next())) {
                TryPlaceAnySide(room, FurnitureSets.AtBackWall(shelf));
            }

            // Гостевое место
            Chance(0.7f, room, Random.Chance(0.5f) ? SideSofa() : Random.Chance(0.5f) ? Armchair() : FurnitureSets.SingleBed(false));
            Chance(0.7f, room, FurnitureSets.AtSideWall(FurnitureType.FloorLamp));
            Chance(0.3f, room, FurnitureSets.FrontDesk(Random));
            Chance(0.4f, room, FurnitureSets.AtSideWall(FurnitureType.Drawer));
            Chance(0.6f, room, FurnitureSets.Flat(FurnitureType.Carpet), CloseToCenter(room, 2, 3));
            Chance(0.4f, room, Plant());
            return true;
        }

        private bool TryFurnishBathroom(RoomPlan room) {
            FurnitureGroup bath = FurnitureSets.AtBackWall(FurnitureType.Bath), shower = FurnitureSets.AtBackWall(FurnitureType.Shower);
            FurnitureGroup bathByDoor = new FurnitureGroup().Add(FurnitureType.Bath, 0, 0, Side.South).KeepClear(0, 2, 3);
            float showerChance = _household switch { Household.Couple => 0.6f, Household.Pensioners => 0.05f, _ => 0.25f };
            // В большой ванной всё у дальней стены оставило бы полкомнаты пустой
            FurnitureGroup[] baths = room.Cells.Count >= BigBathroom ? new[] { bathByDoor, bath } : new[] { bath, bathByDoor };
            bool isWashPlaced = Random.Chance(showerChance) && Placer.TryPlace(room, shower) || TryPlaceFirst(room, baths);
            // Место под стиралку занимают раньше раковины: иначе она оказалась бы в коридоре
            if (isWashPlaced && _household != Household.Renovation && Random.Chance(_household == Household.Vacant ? 0.4f : 0.9f)) {
                FurnitureGroup machine = FurnitureSets.AtBackWall(FurnitureType.WashingMachine);
                bool isComplete = Placer.TryPlaceTogether(() => Placer.TryPlace(room, machine), () => TryPlaceSinkAndToilet(room));
                if (isComplete) {
                    return true;
                }
            }

            return isWashPlaced && TryPlaceSinkAndToilet(room);
        }

        // Коврик перед ванной, без него тоже можно
        private bool TryPlaceBathMat(RoomPlan room) {
            FurniturePlan bath = Plan.Furniture.FirstOrDefault(f => f.Type is FurnitureType.Bath or FurnitureType.Shower && room.Cells.Contains(f.Footprint.position));
            if (bath != null && _household.IsLivedIn() && Random.Chance(0.75f)) {
                // У ванны возле ближней стены коврик с другой стороны
                int matY = Plan.Walls.Contains(bath.Footprint.position + Vector2Int.down) ? bath.Footprint.yMax : bath.Footprint.yMin - 1;
                Placer.TryPlace(room, FurnitureSets.Flat(FurnitureType.BathMat), p => p.x >= bath.Footprint.xMin && p.x < bath.Footprint.xMax && p.y == matY ? 0f : float.NegativeInfinity);
            }

            return true;
        }

        // Руки моют в ванной, своя раковина у туалета бывает редко
        private bool TryFurnishToilet(RoomPlan room) {
            if (!TryPlaceAnySide(room, Toilet())) {
                return false;
            }

            if (Random.Chance(_household.IsLivedIn() ? 0.25f : 0.1f)) {
                TryPlaceFirst(room, Sinks());
            }

            return true;
        }

        private bool TryPlaceSinkAndToilet(RoomPlan room) {
            // В раздельном санузле унитаз за другой дверью
            bool isSeparate = Plan.Rooms.Any(r => r.Type == RoomType.Toilet);
            return (isSeparate || TryPlaceAnySide(room, Toilet())) && TryPlaceFirst(room, Sinks());
        }

        private bool TryFurnishPantry(RoomPlan room) {
            if (!_household.IsLivedIn()) {
                Chance(0.5f, room, FurnitureSets.AtBackWall(FurnitureType.HumanShelfes));
                return true;
            }

            bool isShelfPlaced = Placer.TryPlace(room, new FurnitureGroup().Add(FurnitureType.HumanShelfes, 0, 0, Side.North));
            Chance(HasInFlat(FurnitureType.Vacuum) ? 0f : 0.4f, room, FurnitureSets.InCorner(FurnitureType.Vacuum));
            return isShelfPlaced || TryPlaceAnySide(room, FurnitureSets.InCorner(FurnitureType.Boxes)) || TryPlaceAnySide(room, FurnitureSets.InCorner(FurnitureType.HumanCrate));
        }

        // Холл у лестницы: уголок для чтения и место, куда складывают то, что не влезло в спальни
        private bool TryFurnishLanding(RoomPlan room) {
            TryPlaceAnySide(room, SideSofa());
            Chance(0.9f, room, FurnitureSets.AtSideWall(FurnitureType.FloorLamp), NearSofaOrBed(room));
            Chance(0.7f, room, FurnitureSets.Flat(FurnitureType.Carpet), CloseToCenter(room, 2, 3));
            Chance(0.6f, room, FurnitureSets.AtSideWall(FurnitureType.Drawer));
            Chance(0.5f, room, FurnitureSets.SideDesk(Random));
            Chance(0.7f, room, Plant());
            return true;
        }

        private void PlaceStorage(RoomPlan room) {
            if (!Has(room, FurnitureType.Wardrobe, FurnitureType.WardrobeSide) && !TryPlaceStorage(room)) {
                TryPlaceAnySide(room, Commode());
            }
        }

        private bool TryPlaceStorage(RoomPlan room) => GetStorages().Any(s => TryPlaceAnySide(room, s));

        // Во что убирают одежду, от лучшего к тому, что хоть как-то влезет
        private FurnitureGroup[] GetStorages() {
            FurnitureGroup front = FurnitureSets.AtBackWall(FurnitureType.Wardrobe), side = FurnitureSets.SideWardrobe();
            return Random.Chance(0.4f) ? new[] { front, side } : new[] { side, front };
        }

        // Рабочее место с компьютером под окном или письменный стол у боковой стены
        private void PlaceDesk(RoomPlan room) {
            FurnitureGroup side = FurnitureSets.SideDesk(Random), computer = FurnitureSets.ComputerDesk();
            TryPlaceFirst(room, Random.Chance(0.6f) ? new[] { computer, side } : new[] { side, computer });
        }

        // Лицом к нам у дальней стены или боком у боковой
        private FurnitureGroup Armchair() {
            return Random.Chance(0.3f) ? FurnitureSets.FrontArmchair() : FurnitureSets.SideArmchair();
        }

        private FurnitureGroup Commode() {
            return Random.Chance(0.5f) ? FurnitureSets.AtBackWall(FurnitureType.Commode) : FurnitureSets.AtSideWall(FurnitureType.CommodeSide);
        }

        private FurnitureGroup Plant() => FurnitureSets.AtBackWall(Random.Pick(Plants));

        private FurnitureGroup SideSofa() {
            return new FurnitureGroup().Add(Random.Pick(FurnitureSets.SideSofas), 1, 0, Side.East).KeepClear(0, 0, 1, 4);
        }

        // В тесной ванной раковина стоит вплотную к двери или в щели между ванной и стеной: подойти к ней можно только с одной стороны
        private static FurnitureGroup[] Sinks() => new[] { Sink().KeepClear(1, 0).KeepClear(0, 1), Sink().KeepClear(1, 0), Sink().KeepClear(0, 1), Sink().KeepClear(0, -1) };

        private static FurnitureGroup Sink() => new FurnitureGroup().Add(FurnitureType.Sink, 0, 0, Side.West);

        private static FurnitureGroup Toilet() => new FurnitureGroup().Add(FurnitureType.Toilet, 0, 0, Side.West).KeepClear(2, 0);

        private static bool IsNear(RoomPlan room, PassagePlan passage) {
            return room.Cells.Contains(passage.Area.position + Vector2Int.up) || room.Cells.Contains(passage.Area.position + Vector2Int.down);
        }
    }
}
