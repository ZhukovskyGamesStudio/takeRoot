using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = System.Random;

namespace LevelGeneration {
    // Развешивает по стенам то, что обычно висит в такой комнате
    public class WallItemsPlacer {
        // Заполненная сильнее стена выглядит как витрина
        private const float MaxFilledPart = 0.6f;
        private const float HouseWithConditionersChance = 0.5f, ConditionerChance = 0.65f;
        private const float CabinetsChance = 0.75f;
        private const float RadiatorWidth = 1.5f;

        // Наружный блок по возможности не вплотную к окну
        private const float OutdoorGap = 1f;
        private const float MinOutdoorGap = 0.7f;

        // Ковёр на стене держат только пенсионеры и сдают вместе с квартирой
        private static readonly WallItemType[] Pictures = { WallItemType.PictureLandscape, WallItemType.Photos };
        private static readonly WallItemType[] OldPictures = { WallItemType.WallRug, WallItemType.PictureLandscape, WallItemType.Photos };
        private static readonly WallItemType[] SmallPictures = { WallItemType.PictureFlowers, WallItemType.Photos, WallItemType.PictureLandscape };
        private static readonly WallItemType[] Shelves = { WallItemType.ShelfBooks, WallItemType.ShelfPlants };
        private static readonly WallItemType[] KitchenShelves = { WallItemType.ShelfDishes, WallItemType.ShelfJars };
        private static readonly FurnitureType[] Beds = { FurnitureType.Bed, FurnitureType.BedDouble };
        private static readonly FurnitureType[] FrontDesks = { FurnitureType.OfficeTable1, FurnitureType.OfficeTable2, FurnitureType.OfficeTable3 };

        private readonly HousePlan _plan;
        private readonly Random _random;
        private readonly WallSpace _space;

        public WallItemsPlacer(HousePlan plan, Random random) {
            _plan = plan;
            _random = random;
            _space = new WallSpace(plan);
        }

        public void HangAll() => HangAll(_random.Chance(HouseWithConditionersChance) ? ConditionerChance : 0f);

        public void HangAll(float conditionerChance) {
            foreach (RoomPlan room in _plan.Rooms) {
                HangRadiators(room);
                // Пока идёт ремонт, на стенах ничего нет, а уезжая, забрали всё, кроме кухонных шкафчиков
                if (room.Household.IsLivedIn() || room.Type == RoomType.Kitchen) {
                    HangInRoom(room);
                }

                if (room.Household.IsLivedIn() && _random.Chance(room.Household == Household.Pensioners ? conditionerChance * 0.3f : conditionerChance)) {
                    HangConditioner(room);
                }
            }
        }

        // Батарея под каждым окном, если из-за мебели видно хотя бы половину: иначе из-за кухни торчал бы обрезок
        private void HangRadiators(RoomPlan room) {
            foreach (WindowPlan window in _plan.Windows) {
                if (!window.IsSeenFromOutside && room.Cells.Contains(window.Position + Vector2Int.down) && !IsCovered(room, window)) {
                    Add(WallItemType.Radiator, window.Position);
                }
            }
        }

        private bool IsCovered(RoomPlan room, WindowPlan window) {
            Rect radiator = new(window.Position.x + (WindowPlan.Width - RadiatorWidth) / 2f, 0f, RadiatorWidth, WallItemShapes.Get(WallItemType.Radiator).Height);
            float hidden = _plan.Furniture.Where(f => room.Cells.Contains(f.Footprint.position)).Sum(f => {
                float width = Mathf.Min(radiator.xMax, f.Footprint.xMax) - Mathf.Max(radiator.xMin, f.Footprint.xMin);
                float height = Mathf.Min(radiator.yMax, f.Position.y + FurnitureShapes.Get(f.Type).Height - window.Position.y);
                return Mathf.Max(0f, width) * Mathf.Max(0f, height);
            });
            return hidden > radiator.width * radiator.height / 2f;
        }

        private static WallItemType[] GetPictures(RoomPlan room) => room.Household is Household.Pensioners or Household.Tenants ? OldPictures : Pictures;

        private void HangInRoom(RoomPlan room) {
            // Любители фотографий и полок и те, у кого стены голые
            float taste = room.Household switch { Household.Pensioners => 1.2f, Household.Family => 1f, Household.Couple => 0.7f, _ => 0.55f };
            switch (room.Type) {
                case RoomType.Kitchen:
                    HangKitchenSet(room);
                    if (!room.Household.IsLivedIn()) {
                        break;
                    }

                    Chance(0.6f * taste, room, WallItemType.Clock);
                    Chance(0.4f * taste, room, Shelves[1]);
                    Chance(0.4f * taste, room, WallItemType.PictureFlowers);
                    break;
                case RoomType.LivingRoom:
                    HangOver(0.9f * taste, room, GetPictures(room), FurnitureType.SofaFront, FurnitureType.TvTable);
                    Chance(0.7f * taste, room, PickNew(room, GetPictures(room)));
                    Chance(0.6f * taste, room, _random.Pick(Shelves));
                    Chance(0.5f * taste, room, WallItemType.Clock);
                    break;
                case RoomType.Bedroom:
                    HangOver(0.8f * taste, room, GetPictures(room).Append(WallItemType.ShelfBooks).ToArray(), Beds);
                    Chance(0.5f * taste, room, _random.Pick(Shelves));
                    Chance(0.5f * taste, room, PickNew(room, SmallPictures));
                    break;
                case RoomType.Study:
                    HangOver(0.85f, room, new[] { WallItemType.ShelfBooks, WallItemType.Map }, FrontDesks);
                    Chance(0.6f, room, WallItemType.Map);
                    Chance(0.5f, room, WallItemType.Clock);
                    Chance(0.4f, room, PickNew(room, Pictures));
                    break;
                case RoomType.Bathroom:
                    TryHang(room, WallItemType.Mirror, NearSink(room));
                    Chance(0.75f, room, WallItemType.BathroomShelf);
                    break;
                case RoomType.Toilet:
                    Chance(0.35f, room, WallItemType.ShelfJars);
                    Chance(0.25f, room, WallItemType.PictureFlowers);
                    break;
                case RoomType.Tambour:
                    // Ящики на первом этаже, по секции на подъезд
                    if (_plan.Passages.Any(p => p.IsEntrance)) {
                        TryHang(room, WallItemType.Mailboxes);
                    }

                    break;
                case RoomType.Hall:
                case RoomType.Landing:
                    HangOver(0.9f, room, new[] { WallItemType.CoatWall }, FurnitureType.ShoeBench);
                    Chance(0.6f, room, WallItemType.Mirror);
                    Chance(0.8f, room, PickNew(room, SmallPictures));
                    Chance(0.4f, room, PickNew(room, Pictures));
                    Chance(0.3f, room, WallItemType.Clock);
                    break;
                case RoomType.Pantry:
                    Chance(0.8f, room, WallItemType.ShelfJars);
                    break;
                case RoomType.StaffRoom:
                    Chance(0.7f, room, WallItemType.Clock);
                    Chance(0.5f, room, PickNew(room, SmallPictures));
                    break;
                case RoomType.Garage:
                    Chance(0.35f, room, WallItemType.ToolBoard);
                    break;
                case RoomType.CanteenKitchen:
                    HangKitchenSet(room);
                    break;
                case RoomType.Classroom:
                    Chance(0.7f, room, WallItemType.Clock);
                    Chance(0.6f, room, PickNew(room, SmallPictures));
                    break;
                case RoomType.Corridor:
                case RoomType.Vestibule:
                    // Стенды, портреты и цветы между окнами
                    TryHang(room, WallItemType.Clock);
                    foreach (WallItemType type in new[] { WallItemType.Photos, WallItemType.Map, WallItemType.PictureLandscape, WallItemType.ShelfPlants, WallItemType.Photos, WallItemType.PictureFlowers }) {
                        Chance(0.8f, room, type);
                    }

                    break;
                case RoomType.Canteen:
                case RoomType.Library:
                case RoomType.MusicHall:
                    TryHang(room, WallItemType.Clock);
                    Chance(0.8f, room, WallItemType.PictureLandscape);
                    Chance(0.6f, room, WallItemType.ShelfPlants);
                    Chance(0.6f, room, WallItemType.PictureFlowers);
                    break;
                case RoomType.Playroom:
                    Chance(0.8f, room, WallItemType.PictureFlowers);
                    Chance(0.7f, room, WallItemType.ShelfPlants);
                    Chance(0.7f, room, WallItemType.Clock);
                    break;
                case RoomType.MedicalRoom:
                    Chance(0.8f, room, WallItemType.Clock);
                    break;
                case RoomType.Workshop:
                    Chance(0.9f, room, WallItemType.ToolBoard);
                    break;
            }
        }

        // Вытяжка над плитой, над столешницей шкафчики в ряд, сколько влезет вокруг окна
        private void HangKitchenSet(RoomPlan room) {
            FurniturePlan stove = Find(room, FurnitureType.KitchenStove).FirstOrDefault(), counter = Find(room, FurnitureType.Kitchen).FirstOrDefault();
            if (stove == null || counter == null) {
                return;
            }

            Vector2Int overStove = new(stove.Footprint.xMin, stove.Footprint.yMax);
            if (_space.IsFree(room, WallItemType.KitchenHood, overStove, 0, 0f)) {
                Add(WallItemType.KitchenHood, overStove);
            }

            bool hasCabinets = _random.Chance(CabinetsChance);
            for (int x = counter.Footprint.xMin; x < counter.Footprint.xMax; x++) {
                Vector2Int place = new(x, counter.Footprint.yMax);
                WallItemType wide = hasCabinets ? WallItemType.KitchenCabinet : _random.Pick(KitchenShelves);
                bool isWideFit = x + 1 < counter.Footprint.xMax && _space.IsFree(room, wide, place, 0, 0f);
                if (isWideFit) {
                    Add(wide, place);
                } else if (_space.IsFree(room, WallItemType.KitchenCabinetNarrow, place, 0, 0f)) {
                    Add(WallItemType.KitchenCabinetNarrow, place);
                }
            }
        }

        // Внутренний блок под потолком, а если рядом фасад, то и наружный возле окна
        private void HangConditioner(RoomPlan room) {
            bool isLiving = room.Type is RoomType.LivingRoom or RoomType.Bedroom or RoomType.Study;
            if (!isLiving || !TryHang(room, WallItemType.Conditioner)) {
                return;
            }

            int width = WallItemShapes.Get(WallItemType.ConditionerOutdoor).Width;
            List<Vector2Int> places = Enumerable.Range(room.Bounds.xMin, room.Bounds.width - width + 1)
                .Select(x => new Vector2Int(x, room.Bounds.yMin - 1))
                .Where(p => _space.IsFreeOutside(WallItemType.ConditionerOutdoor, p, MinOutdoorGap))
                .ToList();
            if (places.Count > 0) {
                List<int> windows = _plan.Windows.Where(w => w.IsSeenFromOutside).Select(w => w.Position.x).ToList();
                float GetDistance(Vector2Int place) => windows.Count == 0 ? 0f : windows.Min(x => Mathf.Abs(x + WindowPlan.Width * 0.5f - place.x - width * 0.5f));
                Add(WallItemType.ConditionerOutdoor, places.OrderByDescending(p => _space.IsFreeOutside(WallItemType.ConditionerOutdoor, p, OutdoorGap)).ThenBy(GetDistance).First());
            }
        }

        // Картина или полка точно над серединой дивана, кровати или стола
        private void HangOver(float probability, RoomPlan room, WallItemType[] types, params FurnitureType[] furniture) {
            if (!_random.Chance(probability)) {
                return;
            }

            WallItemType type = PickNew(room, types);
            float half = WallItemShapes.Get(type).Width * 0.5f;
            foreach (FurniturePlan item in Find(room, furniture)) {
                Vector2Int place = new(Mathf.RoundToInt(item.Footprint.center.x - half), item.Footprint.yMax);
                if (_space.IsFree(room, type, place)) {
                    Add(type, place);
                    return;
                }
            }
        }

        private void Chance(float probability, RoomPlan room, WallItemType type) {
            if (_random.Chance(probability)) {
                TryHang(room, type);
            }
        }

        private bool TryHang(RoomPlan room, WallItemType type, Func<Vector2Int, float> preference = null) {
            List<Vector2Int> walls = _space.GetVisibleWalls(room).ToList();
            // Кондиционер под потолком и батарея под окном стену не загромождают
            int filled = _plan.WallItems.Where(i => i.Type is not (WallItemType.Conditioner or WallItemType.Radiator) && walls.Contains(i.Position)).Sum(i => WallItemShapes.Get(i.Type).Width);
            bool isRoomLeft = room.Type == RoomType.Kitchen || type == WallItemType.Conditioner || filled + WallItemShapes.Get(type).Width <= walls.Count * MaxFilledPart;
            List<Vector2Int> places = walls.Where(w => _space.IsFree(room, type, w)).ToList();
            // В узкой комнате приходится вешать в самый угол
            if (places.Count == 0) {
                places = walls.Where(w => _space.IsFree(room, type, w, 0)).ToList();
            }

            if (!isRoomLeft || places.Count == 0) {
                return false;
            }

            preference ??= position => GetFreeDistance(places, position);
            // При равных местах порядок из множества стен не должен ничего решать
            Vector2Int best = places.OrderByDescending(preference).ThenBy(p => p.y).ThenBy(p => p.x).First();
            Add(type, best);
            return true;
        }

        // Посередине свободного куска стены
        private static float GetFreeDistance(List<Vector2Int> places, Vector2Int position) {
            int distance = 0;
            while (places.Contains(position + Vector2Int.left * (distance + 1)) && places.Contains(position + Vector2Int.right * (distance + 1))) {
                distance++;
            }

            return distance;
        }

        private Func<Vector2Int, float> NearSink(RoomPlan room) {
            FurniturePlan sink = Find(room, FurnitureType.Sink).FirstOrDefault();
            return sink == null ? null : position => -Mathf.Abs(position.x - sink.Footprint.xMin);
        }

        // Одинаковые картины в одном доме, а в многоквартирном в одной комнате, не повторяются, пока есть другие
        private WallItemType PickNew(RoomPlan room, WallItemType[] types) {
            IEnumerable<WallItemPlan> seen = _plan.WallItems.Where(i => _plan.IsPrivate || room.Cells.Contains(i.Position + Vector2Int.down));
            WallItemType[] unused = types.Where(t => seen.All(i => i.Type != t)).ToArray();
            return _random.Pick(unused.Length > 0 ? unused : types);
        }

        private IEnumerable<FurniturePlan> Find(RoomPlan room, params FurnitureType[] types) {
            return _plan.Furniture.Where(f => types.Contains(f.Type) && room.Cells.Contains(f.Footprint.position));
        }

        private void Add(WallItemType type, Vector2Int position) {
            _plan.WallItems.Add(new WallItemPlan { Type = type, Position = position });
        }
    }
}
