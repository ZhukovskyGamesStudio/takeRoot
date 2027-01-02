using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace LevelGeneration {
    // Ставит всё, что снаружи дома: крышу, крыльцо и забор
    public class YardBuilder {
        private const int ChimneyDistance = 2;

        private const int MinSkylightDistance = 4;
        private const float PixelsPerCell = 32f;

        // Торец плиты плоской крыши ниже середины клетки
        private const float FasciaHeight = 14f / PixelsPerCell;

        private readonly LevelGenerationConfig _config;
        private readonly Transform _root;
        // Штакетник: столько рисунков секций в списке, сначала целые, потом повреждённые и концевые клетки целых
        private const int SectionWidth = 4, WholeSections = 4, DamagedSections = 2;

        private readonly Random _random = new(0);
        private readonly FlatRoofFurnisher _roofs;
        private readonly FeltRoofs _felt;
        private readonly Dictionary<(Sprite sprite, int width), Sprite> _cuts = new();
        private int _sign;

        // Вывеска и фриз последнего магазина: в одноэтажном они заходят на край крыши
        private readonly List<SpriteRenderer> _shopFront = new();

        public YardBuilder(LevelGenerationConfig config, Transform root) {
            _config = config;
            _root = root;
            _roofs = new FlatRoofFurnisher(config);
            _felt = new FeltRoofs(config.FeltRoofs);
        }

        // Первая крыша — над самим домом
        public List<Roof> AddRoofs(PlacedHouse house, HouseStyle style) {
            List<Roof> roofs = new();
            List<RectInt> blocks = house.Plan.GetBlocks();
            foreach (RectInt block in blocks) {
                Roof roof = Object.Instantiate(_config.Roof, _root);
                roofs.Add(roof);
                bool isMain = block.Equals(blocks[0]);
                roof.Init(new RectInt(block.position + house.Position, block.size), isMain || house.Plan.IsPrivate ? house.Lift : 0);
                if (!house.Plan.IsPrivate && !style.HasPitchedRoof) {
                    Texture2D sheet = style.FlatRoof;
                    bool isHip = isMain && PitchedRoofs.Has(house, style);
                    if (isHip) {
                        RoofTiler.LayHip(roof.Tilemap, roof.Cells, style.HipRoof, house.Plan.IsEndOn);
                    } else if (isMain && style.FlatRoof != null) {
                        RoofTiler.LaySheet(roof.Tilemap, roof.Cells, style.FlatRoof);
                    } else {
                        sheet = _felt.Lay(roof, house, isMain ? Side.None : IsOnLeft(roof, roofs[0]) ? Side.East : Side.West);
                    }

                    roof.LowerShadow(FasciaHeight);
                    if (isMain) {
                        if (isHip) {
                            AddHipDetails(roof, house, style.HipRoof);
                            _roofs.AddRust(roof, style.HipRoof.Rust);
                        } else if (house.Plan.IsApartments) {
                            _roofs.Furnish(roof, house, sheet);
                        } else if (house.Plan.IsPublic) {
                            _roofs.FurnishPublic(roof, house, sheet);
                        } else if (house.Plan.IsSupermarket) {
                            // Посередине между створками
                            RectInt door = house.Plan.Passages.First(p => p.IsEntrance).Area;
                            roof.AddShadow(_config.SupermarketSign, new Vector2(house.Position.x + door.xMax - 0.5f, roof.Cells.yMin));
                            _roofs.FurnishMarket(roof, sheet);
                        } else {
                            _roofs.FurnishFelt(roof, sheet);
                            if (house.Plan.IsShop) {
                                HangOverEdge(roof);
                            }
                        }
                    } else {
                        JoinToHouse(roof, roofs[0]);
                        if (style.FlatRoof != null && !PitchedRoofs.Has(house, style)) {
                            CoverWithEdge(roof, roofs[0]);
                        }
                    }

                    continue;
                }

                RoofTiler.Lay(roof.Tilemap, roof.Cells, style.Roof);
                if (isMain && house.Plan.IsPrivate) {
                    AddRoofDetails(roof, house);
                }
            }

            return roofs;
        }

        // Крыша одноэтажного магазина ниже верха вывески. Вывеска прибита поверх её края, поэтому повторяется вместе с крышей
        private void HangOverEdge(Roof roof) {
            foreach (SpriteRenderer part in _shopFront) {
                roof.AddShadow(part.sprite, part.transform.position);
            }
        }

        // Чтобы заглянуть на этаж, убирают крышу вместе со всеми этажами над ним
        public Roof AddUpperRoof(Roof seenFromStreet, int storey, int lastStorey) {
            Roof roof = Object.Instantiate(_config.Roof, _root);
            RectInt house = seenFromStreet.House;
            roof.Init(new RectInt(house.position + Vector2Int.up * (storey * Storeys.MapOffset), house.size), (lastStorey - storey) * Storeys.Height);
            roof.CopyLookOf(seenFromStreet, storey);
            return roof;
        }

        // Слуховое окно над каждым подъездом, трубы у конька
        private void AddHipDetails(Roof roof, PlacedHouse house, HipRoof style) {
            Sprite dormer = style.Dormer, chimney = style.Chimney != null ? style.Chimney : _config.WideChimney;
            const int dormerHeight = 6, ridgeFromTop = 8, ridgeEnd = 17, nearRidge = 2, betweenChimneys = 12;
            RectInt cells = roof.Cells;
            if (house.Plan.IsEndOn) {
                // Труба нарисована спереди и ровно стоит только на скате, обращённом к нам
                const int chimneyHeight = 17;
                int middle = (cells.xMin + cells.xMax) / 2;
                AddWithStreak(dormer, new Vector2Int(middle, cells.yMin + dormerHeight));
                AddWithStreak(chimney, new Vector2Int(middle, cells.yMin + chimneyHeight));
                return;
            }

            int ridge = cells.yMax - ridgeFromTop;
            for (int x = house.Area.xMin + house.Plan.SectionLength / 2; x < house.Area.xMax; x += house.Plan.SectionLength) {
                AddWithStreak(dormer, new Vector2Int(x, cells.yMin + dormerHeight));
            }

            // Толстые трубы у самого конька, над кухнями
            int first = cells.xMin + ridgeEnd + 2, last = cells.xMax - ridgeEnd - 2, previous = int.MinValue / 2;
            foreach (int x in RoofRiser.Find(house, roof).Where(r => r.IsKitchen).Select(r => r.Position.x).Where(x => x >= first && x <= last)) {
                if (x - previous >= betweenChimneys) {
                    AddWithStreak(chimney, new Vector2Int(x, ridge - nearRidge));
                    previous = x;
                }
            }

            if (_random.Chance(0.7f)) {
                roof.AddDetail(_config.Antenna, new Vector2Int((cells.xMin + cells.xMax) / 2 + _random.Range(-1, 1), ridge));
            }

            void AddWithStreak(Sprite sprite, Vector2Int place) {
                Sprite streak = sprite == dormer ? style.DormerStreak : style.ChimneyStreak;
                roof.AddDetail(sprite, place);
                if (streak != null) {
                    roof.AddPart(streak, new Vector3(place.x, place.y - streak.rect.height / PixelsPerCell / 2f), 1, Color.white, int.MaxValue - 1);
                }
            }
        }

        // Крыша тамбура упирается в стену дома, без свеса. Без тени тамбур из того же кирпича сливался бы со стеной
        private void JoinToHouse(Roof porch, Roof main) {
            RectInt house = main.House;
            bool isOnLeft = IsOnLeft(porch, main);
            if (!isOnLeft && porch.CellsWithWalls.height * PixelsPerCell > _config.PorchCastShadow.rect.height) {
                CastShadow(porch, house, main);
                return;
            }

            Sprite shadow = isOnLeft ? _config.PorchCornerShadow : _config.PorchCastShadow;
            porch.AddShadow(shadow, new Vector2((isOnLeft ? house.xMin : house.xMax) - 0.5f, porch.House.yMin - 0.5f));
        }

        // Крыша дома свешивается за стену на полклетки и лежит выше пристройки, а пристройка стоит ближе к нам и закрывала бы её край
        private static void CoverWithEdge(Roof annex, Roof main) {
            const int overAnnex = 2;
            RectInt cells = main.Cells, low = annex.Cells;
            int x = IsOnLeft(annex, main) ? cells.xMin : cells.xMax - 1;
            for (int y = Mathf.Max(cells.yMin, low.yMin); y < Mathf.Min(cells.yMax, low.yMax); y++) {
                Vector3Int cell = new(x, y);
                Sprite tile = main.Tilemap.GetSprite(cell);
                if (tile != null) {
                    Sprite edge = Sprite.Create(tile.texture, tile.rect, Vector2.one / 2f, PixelsPerCell, 0, SpriteMeshType.FullRect);
                    edge.name = FeltRoofs.EdgeName;
                    annex.AddPart(edge, main.Tilemap.GetCellCenterWorld(cell), overAnnex, Color.white, int.MaxValue - 1);
                }
            }
        }

        private static bool IsOnLeft(Roof annex, Roof main) => annex.House.xMin < main.House.xMin;

        // Пристройка глубже тамбура: до свеса дома тень падает от его стены, дальше от края его крыши
        private void CastShadow(Roof annex, RectInt house, Roof main) {
            float x = house.xMax - 0.5f, bottom = annex.House.yMin - 0.5f, eaves = main.Cells.yMin, top = annex.Cells.yMax - 0.5f - (float)FeltRoofs.Far / PixelsPerCell;
            AddColumn(x, bottom, eaves);
            AddColumn(x + 0.5f, eaves, top);

            void AddColumn(float left, float from, float to) {
                Sprite shadow = _config.PorchCastShadow;
                float longest = shadow.rect.height / PixelsPerCell;
                for (float y = from; y < to; y += longest) {
                    Rect part = new(shadow.rect.position, new Vector2(shadow.rect.width, Mathf.Min(longest, to - y) * PixelsPerCell));
                    annex.AddShadow(Sprite.Create(shadow.texture, part, Vector2.zero, PixelsPerCell, 0, SpriteMeshType.FullRect), new Vector2(left, y));
                }
            }
        }

        // Труба у конька, антенна на коньке с другой стороны, мансардные окна — над окнами фасада
        private void AddRoofDetails(Roof roof, PlacedHouse house) {
            RectInt cells = roof.Cells;
            int ridge = RoofTiler.GetRidgeY(cells);
            int left = cells.xMin + cells.width / 5, right = cells.xMax - 1 - cells.width / 5;
            bool isChimneyLeft = _random.Chance(0.5f);
            int chimney = (isChimneyLeft ? left : right) + _random.Range(-2, 2);
            roof.AddDetail(_config.Chimney, new Vector2Int(chimney, ridge - ChimneyDistance - _random.Range(0, 2)));
            if (_random.Chance(0.6f)) {
                roof.AddDetail(_config.Antenna, new Vector2Int((isChimneyLeft ? right : left) + _random.Range(-2, 2), ridge));
            }

            if (_random.Chance(0.35f)) {
                return;
            }

            List<int> windows = house.Plan.Windows.Where(w => w.IsSeenFromOutside).Select(w => w.Position.x + house.Position.x + 1)
                .Where(x => x > cells.xMin + 2 && x < cells.xMax - 3 && Mathf.Abs(x - chimney) >= MinSkylightDistance)
                .Take(2).ToList();
            foreach (int x in windows) {
                roof.AddDetail(_config.Skylight, new Vector2Int(x, (cells.yMin + ridge) / 2));
            }
        }

        // Тень на земле и трава у цоколя: без них дом похож на наклейку
        public void SetOnGround(PlacedHouse house, bool hasApron) {
            AddSideShadows(house);
            foreach (RectInt block in house.Plan.GetBlocks()) {
                RectInt area = new(block.position + house.Position, block.size);
                AddShadow(_config.FrontShadow, new Vector2(area.xMin - 0.5f, area.yMin - 0.5f), new Vector2(area.width, 0f));
                float density = house.Yard == YardCharacter.Neglected ? 0.8f : 0.3f;
                // Из шва у цоколя пробивается редко
                density *= hasApron ? 0.2f : 1f;
                for (int x = area.xMin; x < area.xMax; x++) {
                    bool isDoor = house.Plan.Passages.Any(p => p.IsEntrance && p.Outside == Side.South && x >= house.Position.x + p.Area.xMin - 1 && x <= house.Position.x + p.Area.xMax);
                    // Дверцы щита открываются до самой земли
                    bool isBoard = YardPlanner.GetFacadeBoards(house.Plan).Any(b => x >= house.Position.x + b.Position.x - 1 && x <= house.Position.x + b.Position.x + WallItemShapes.Get(b.Type).Width);
                    if (!isDoor && _random.Chance(density) && !isBoard) {
                        AddPlant(_config.GrassTufts[_random.Next(_config.GrassTufts.Count)], new Vector2(x + _random.Range(-12, 12) / PixelsPerCell, area.yMin - 0.6f), _root);
                    }
                }
            }
        }

        // На соседние части дома тень не заходит и дважды в одном месте не ложится
        private void AddSideShadows(PlacedHouse house) {
            List<RectInt> blocks = house.Plan.GetBlocks().Select(b => new RectInt(b.position + house.Position, b.size)).ToList();
            foreach (IGrouping<int, RectInt> group in blocks.GroupBy(b => b.xMax)) {
                int x = group.Key, end = group.Max(b => b.yMax), start = group.Min(b => b.yMin);
                for (int y = start; y <= end; y++) {
                    Vector2Int cell = new(x, y);
                    if (y < end && group.Any(b => y >= b.yMin && y < b.yMax) && !blocks.Any(b => b.Contains(cell))) {
                        continue;
                    }

                    if (y > start) {
                        AddShadow(_config.SideShadow, new Vector2(x - 0.5f, start - 0.5f), new Vector2(0f, y - start));
                    }

                    start = y + 1;
                }
            }
        }

        private void AddShadow(SpriteRenderer prefab, Vector2 position, Vector2 length) {
            SpriteRenderer shadow = Object.Instantiate(prefab, position, Quaternion.identity, _root);
            shadow.size = new Vector2(length.x > 0f ? length.x : shadow.size.x, length.y > 0f ? length.y : shadow.size.y);
        }

        private void AddPlant(Sprite sprite, Vector2 position, Transform parent) {
            SpriteRenderer plant = Object.Instantiate(_config.FencePart, position, Quaternion.identity, parent);
            plant.sprite = sprite;
            plant.flipX = _random.Chance(0.5f);
        }

        public void AddPorch(PlacedHouse house, PassagePlan entrance, HouseStyle style, IObservable<bool> power) {
            Vector2Int door = entrance.Area.position + house.Position;
            if (house.Plan.IsSupermarket) {
                if (!entrance.IsMirrored) {
                    AddSupermarketEntrance(house, door);
                }

                return;
            }

            if (entrance.Outside is Side.West or Side.East) {
                AddSidePorch(house, entrance, door, power);
                AddFacadeNumber(house, entrance);
                return;
            }

            if (entrance.Outside == Side.North && house.Plan.IsApartments) {
                AddPorchBehind(entrance, door, power);
                AddFacadeNumber(house, entrance);
                return;
            }

            if (entrance.IsToShop) {
                Object.Instantiate(_config.ApartmentPorch, new Vector3(door.x - 1.5f, door.y - 0.5f), Quaternion.identity, _root);
                AddShopLamp(house, entrance);
                _shopFront.Clear();
                AddShopBand(house, entrance, _config.ShopBands[_sign % _config.ShopBands.Count]);
                _shopFront.Add(AddDecor(_config.ShopSign, door, _config.ShopSigns[_sign++ % _config.ShopSigns.Count]).GetComponentInChildren<SpriteRenderer>());
                return;
            }

            if (house.Plan.IsPublic) {
                Object.Instantiate(_config.ApartmentPorch, new Vector3(door.x - 1.5f, door.y - 0.5f), Quaternion.identity, _root);
                AddDecor(_config.PorchLamp, door + Vector2Int.right * entrance.Area.width);
                AddDecor(house.Plan.IsSchool ? _config.SchoolSign : _config.KindergartenSign, door);
                return;
            }

            if (house.Plan.IsUtility) {
                return;
            }

            bool isFacingUs = !house.IsStreetOnNorth;
            if (house.Plan.IsWorkshopEntrance(entrance)) {
                if (isFacingUs) {
                    AddPorchLamp(door + Vector2Int.right * entrance.Area.width, power);
                }

                return;
            }

            Vector2Int left = door + Vector2Int.left;
            SpriteRenderer porch = house.Plan.IsApartments ? _config.ApartmentPorch : isFacingUs ? _config.Porch : _config.BackPorch;
            Object.Instantiate(porch, new Vector3(left.x - 0.5f, isFacingUs ? left.y - 0.5f : left.y + 0.5f), Quaternion.identity, _root);
            if (!isFacingUs) {
                return;
            }

            if (house.HasCanopy || house.Plan.IsApartments) {
                AddDecor(_config.PorchCanopy, left, style.Canopy);
            }

            AddPorchLamp(door + Vector2Int.right * entrance.Area.width, power);
            int number = house.Number / 2;
            bool isFirst = entrance == house.Plan.Passages.Find(p => p.IsEntrance && !p.IsToShop);
            if (isFirst && number < _config.HouseNumbers.Count) {
                // Рядом с крыльцом, а если там окно — между столбом и дверью
                int beside = entrance.Area.xMin - 2;
                bool isWindow = house.Plan.Windows.Any(w => w.IsSeenFromOutside && beside >= w.Position.x - 1 && beside <= w.Position.x + WindowPlan.Width);
                // Бетонный козырёк шире деревянного
                int aside = house.Plan.IsApartments ? 2 : isWindow ? 0 : 1;
                AddDecor(_config.HouseNumber, left + Vector2Int.left * aside, _config.HouseNumbers[number]);
            }
        }

        // Крыльцо сходит вбок от стены, козырёк над ним виден сверху. Фонарь под козырьком, у ближнего к нам косяка
        private void AddSidePorch(PlacedHouse house, PassagePlan entrance, Vector2Int door, IObservable<bool> power) {
            const float halfCell = 0.5f, toPorch = 22f / PixelsPerCell, toCanopy = 34f / PixelsPerCell, toAwning = 43f / PixelsPerCell, lampHeight = 76f / PixelsPerCell;
            bool isWest = entrance.Outside == Side.West;
            SideEntranceSprites sprites = isWest ? _config.WestEntrance : _config.EastEntrance;
            float wall = door.x + (isWest ? -halfCell : halfCell), bottom = door.y - halfCell;
            SpriteRenderer porch = Object.Instantiate(_config.ApartmentPorch, _root);
            porch.sprite = sprites.Porch;
            porch.transform.position = new Vector3(GetLeft(sprites.Porch), bottom - toPorch);

            int shop = _sign % sprites.Awnings.Count;
            WallDecor canopy = Hang(entrance.IsToShop ? sprites.Awnings[shop] : sprites.Canopy, bottom - (entrance.IsToShop ? toAwning : toCanopy));
            // Просвечивает, пока под ним кто-то есть
            RectInt under = new PassagePlan { Area = new RectInt(door, entrance.Area.size), Outside = entrance.Outside }.GetApproach(3, 1);
            canopy.CellsBehind = new RectInt(under.position, under.size + Vector2Int.up * 3);
            if (entrance.IsToShop) {
                // Вывеска выше маркизы и на экране не заходит на неё
                const float bladeHeight = 227f / PixelsPerCell;
                Hang(sprites.Blades[shop], bottom + bladeHeight);
                _sign++;
                AddSideShowcases(house, entrance, y => Hang(sprites.Showcase, y - halfCell));
            }

            WallDecor lamp = AddPorchLamp(door + Vector2Int.down, power);
            // Стекло светится там же, где оно нарисовано
            const float toBody = 4f / PixelsPerCell;
            Transform view = lamp.transform.Find("View");
            Vector3 hung = new(GetLeft(sprites.Lamp), bottom - 1f + lampHeight), shift = hung + new Vector3(isWest ? 0f : toBody, 0f) - view.position - view.GetComponentInChildren<SpriteRenderer>().sprite.bounds.min;
            lamp.CellsBehind = default(RectInt);

            foreach (Transform part in lamp.transform) {
                part.position += shift;
            }

            FurnitureView.SetSprite(lamp, sprites.Lamp);
            view.position = hung;

            float GetLeft(Sprite sprite) => isWest ? wall - sprite.bounds.size.x : wall;

            WallDecor Hang(Sprite sprite, float y) {
                WallDecor decor = AddDecor(_config.PorchCanopy, door, sprite);
                decor.transform.Find("View").position = new Vector3(GetLeft(sprite), y);
                decor.CellsBehind = default(RectInt);
                return decor;
            }
        }

        // По витрине с каждой стороны от двери, пока хватает стены магазина
        private static void AddSideShowcases(PlacedHouse house, PassagePlan entrance, Action<float> add) {
            const float length = 3.6f, toDoor = 2f;
            RectInt area = entrance.Area;
            Vector2Int inside = area.position - entrance.Outside.GetDirection();
            RoomPlan shop = house.Plan.Rooms.Find(r => r.Type == RoomType.Shop && r.Bounds.Contains(inside));
            if (shop == null) {
                return;
            }

            foreach (float y in new[] { area.yMin - toDoor - length, area.yMax + toDoor }) {
                if (y >= shop.Bounds.yMin && y + length <= shop.Bounds.yMax) {
                    add(house.Position.y + y);
                }
            }
        }

        // Крыльцо сходит от нас, его загораживает дальняя стена. Над ней виден только край козырька
        private void AddPorchBehind(PassagePlan entrance, Vector2Int door, IObservable<bool> power) {
            const float halfCell = 0.5f, belowGround = 4f / PixelsPerCell;
            const int toPorch = 3;
            float middle = door.x - halfCell + entrance.Area.width / 2f, wall = door.y + halfCell;
            SpriteRenderer porch = Object.Instantiate(_config.ApartmentPorch, GetPosition(_config.PorchBehind), Quaternion.identity, _root);
            porch.sprite = _config.PorchBehind;
            // У магазина козырька нет: там служебный вход
            if (!entrance.IsToShop) {
                WallDecor canopy = AddDecor(_config.PorchCanopy, door, _config.CanopyBehind);
                canopy.transform.Find("View").position = GetPosition(_config.CanopyBehind);
                canopy.CellsBehind = new PassagePlan { Area = new RectInt(door, entrance.Area.size), Outside = Side.North }.GetApproach(toPorch, 1);
            }

            // Сам фонарь висит на той стороне стены, видно только его свет на крыльце
            WallDecor lamp = AddPorchLamp(door + new Vector2Int(entrance.Area.width, toPorch), power);
            foreach (SpriteRenderer view in lamp.transform.Find("View").GetComponentsInChildren<SpriteRenderer>(true)) {
                view.forceRenderingOff = true;
            }

            Vector3 GetPosition(Sprite sprite) => new(middle - sprite.bounds.size.x / 2f, wall - belowGround);
        }

        // Табличка на стене, которую видно с улицы: между окнами, ближе к середине дома
        private void AddFacadeNumber(PlacedHouse house, PassagePlan entrance) {
            const int toDoor = 3;
            int number = house.Number / 2, middle = house.Plan.Size.x / 2;
            if (number >= _config.HouseNumbers.Count || entrance != house.Plan.Passages.Find(p => p.IsEntrance && !p.IsToShop)) {
                return;
            }

            List<RectInt> doors = house.Plan.Passages.Where(p => p.IsEntrance && p.Outside == Side.South).Select(p => p.Area).ToList();
            foreach (int x in Enumerable.Range(1, house.Plan.Size.x - 2).OrderBy(x => Mathf.Abs(x - middle))) {
                bool isWindow = house.Plan.Windows.Any(w => w.IsSeenFromOutside && x >= w.Position.x - 1 && x <= w.Position.x + WindowPlan.Width);
                if (!isWindow && !doors.Any(d => x >= d.xMin - toDoor && x < d.xMax + toDoor)) {
                    AddDecor(_config.HouseNumber, house.Position + Vector2Int.right * x, _config.HouseNumbers[number]);
                    return;
                }
            }
        }

        // Справа от двери, а если там окно — слева. Между двумя окнами фонаря нет
        private void AddShopLamp(PlacedHouse house, PassagePlan entrance) {
            foreach (int x in new[] { entrance.Area.xMax, entrance.Area.xMin - 1 }) {
                if (!house.Plan.Windows.Any(w => w.IsSeenFromOutside && x >= w.Position.x && x < w.Position.x + WindowPlan.Width)) {
                    AddDecor(_config.PorchLamp, house.Position + new Vector2Int(x, entrance.Area.yMin));
                    return;
                }
            }
        }

        // Фриз той же краски, что и вывеска, идёт от стены до стены магазина
        private void AddShopBand(PlacedHouse house, PassagePlan entrance, Sprite sprite) {
            // Чуть дальше вывески, поэтому рисуется за ней
            const float behind = 0.02f;
            RoomPlan shop = house.Plan.Rooms.Find(r => r.Type == RoomType.Shop && entrance.Area.xMin >= r.Bounds.xMin && entrance.Area.xMin < r.Bounds.xMax);
            if (shop == null) {
                return;
            }

            // Балкон второго этажа закрывает фриз, поэтому между ним и краем фриза остаётся просвет
            const float gap = 1f;
            float length = sprite.rect.width / sprite.pixelsPerUnit, from = shop.Bounds.xMin, to = shop.Bounds.xMax;
            foreach (BalconyPlan balcony in (house.Plan.Upper ?? house.Plan).Balconies.Where(b => b.Position.y == entrance.Area.yMin)) {
                if (balcony.Position.x < entrance.Area.xMin) {
                    from = Mathf.Max(from, balcony.Position.x + BalconyPlan.Width + gap);
                } else {
                    to = Mathf.Min(to, balcony.Position.x - gap);
                }
            }

            for (float x = from; x < to; x += length) {
                Rect piece = sprite.rect;
                piece.width = Mathf.Min(length, to - x) * sprite.pixelsPerUnit;
                WallDecor band = Object.Instantiate(_config.ShopSign, new Vector3(house.Position.x + x, house.Position.y + entrance.Area.yMin), Quaternion.identity, _root);
                SpriteRenderer view = band.GetComponentInChildren<SpriteRenderer>();
                view.sprite = Sprite.Create(sprite.texture, piece, new Vector2(0f, sprite.pivot.y / piece.height), sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                view.sprite.name = sprite.name;
                view.transform.localPosition += new Vector3(-1f, behind);
                _shopFront.Add(view);
            }
        }

        public void AddFence(FencePlan fence, FenceSprites sprites) {
            RectInt area = fence.Area;
            GridObject spawned = Object.Instantiate(_config.Fence, new Vector3(area.xMin, area.yMin), Quaternion.identity, _root);
            spawned.SetFootprint(new RectInt(0, 0, area.width, area.height));
            // Карта проходимости обходит клетки по размеру объекта: без него непроходимой была только первая
            spawned.MultiplyGridOffset = area.size - Vector2Int.one;
            List<Sprite> front = GetFenceFront(area, sprites.Front);
            const float pixel = 1f / 32f;
            bool isSectioned = IsSectioned(sprites.Front);
            foreach (Vector2Int cell in area.GetCells()) {
                if (isSectioned && cell.x == area.xMin) {
                    AddLeftEnd(spawned.transform, cell, front[0]);
                } else {
                    AddPart(spawned.transform, cell, front[cell.x - area.xMin]);
                }
            }

            // Столб на самом краю, поверх досок: он закрывает срез последней
            AddPart(spawned.transform, area.min + (isSectioned ? new Vector2(-10f, -1f) * pixel : Vector2.zero), sprites.Post);
            if (area.size != Vector2Int.one) {
                AddPart(spawned.transform, area.max - Vector2.one + (isSectioned ? new Vector2(11f, -1f) * pixel : Vector2.zero), sprites.Post);
            }
        }

        // Штакетник собран из секций вразнобой, одинаковых подряд нет. Дыра или обломок встречается изредка и не в каждом заборе.
        // У решётки секций нет, она вся одинаковая
        private static List<Sprite> GetFenceFront(RectInt area, List<Sprite> sprites) {
            const int minIntact = 3;
            const float damageChance = 0.2f;
            if (!IsSectioned(sprites)) {
                return Enumerable.Range(area.xMin, area.width).Select(x => GetRepeated(sprites, x)).ToList();
            }

            Random random = new(area.xMin * 397 ^ area.yMin);
            List<Sprite> front = new();
            int previous = -1, intact = random.Next(minIntact);
            while (front.Count < area.width) {
                bool isDamaged = intact >= minIntact && random.Chance(damageChance);
                int view = isDamaged ? WholeSections + random.Next(DamagedSections) : random.Pick(Enumerable.Range(0, WholeSections).Where(v => v != previous).ToList());
                intact = isDamaged ? 0 : intact + 1;
                previous = view;
                // Последняя клетка без доски, которую разрезал бы столб
                int left = area.width - front.Count;
                if (left <= SectionWidth) {
                    view = isDamaged ? (view - WholeSections + 1) % WholeSections : view;
                    front.AddRange(sprites.GetRange(view * SectionWidth, left - 1));
                    front.Add(sprites[(WholeSections + DamagedSections + view) * SectionWidth + left - 1]);
                    break;
                }

                front.AddRange(sprites.GetRange(view * SectionWidth, SectionWidth));
            }

            return front;
        }

        // Первую доску столб закрывает не целиком: вместо неё между столбом и второй доской видны только прожилины
        private void AddLeftEnd(Transform parent, Vector2Int cell, Sprite sprite) {
            // Столбец, где у всех секций просвет, и столбцы до него, которые столб не закрывает
            const int gap = 13, open = 2;
            const float pixel = 1f / 32f;
            AddPart(parent, cell, Cut(sprite, gap, Mathf.RoundToInt(sprite.rect.width) - gap));
            for (int i = 1; i <= open; i++) {
                AddPart(parent, cell + Vector2.left * (i * pixel), Cut(sprite, gap, 1));
            }
        }

        // Часть рисунка на своём месте
        private Sprite Cut(Sprite sprite, int from, int width) {
            if (!_cuts.TryGetValue((sprite, width), out Sprite cut)) {
                Rect rect = new(sprite.rect.x + from, sprite.rect.y, width, sprite.rect.height);
                cut = Sprite.Create(sprite.texture, rect, new Vector2((sprite.pivot.x - from) / width, sprite.pivot.y / sprite.rect.height), sprite.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                _cuts[(sprite, width)] = cut;
            }

            return cut;
        }

        // Участки уходят и ниже нуля, поэтому обычного остатка мало
        private static Sprite GetRepeated(List<Sprite> sprites, int cell) {
            return sprites[(cell % sprites.Count + sprites.Count) % sprites.Count];
        }

        private static bool IsSectioned(List<Sprite> front) => front.Count == SectionWidth * (2 * WholeSections + DamagedSections);

        private void AddPart(Transform parent, Vector2 cell, Sprite sprite) {
            Object.Instantiate(_config.FencePart, new Vector3(cell.x, cell.y), Quaternion.identity, parent).sprite = sprite;
        }

        // Широкое крыльцо и козырёк у двойных дверей, витрины в обе стороны от них
        private void AddSupermarketEntrance(PlacedHouse house, Vector2Int door) {
            const int width = 6, gap = 3, edge = 2, doors = 4;
            Object.Instantiate(_config.ApartmentPorch, new Vector3(door.x - 1.5f, door.y - 0.5f), Quaternion.identity, _root).sprite = _config.SupermarketPorch;
            AddDecor(_config.PorchLamp, door + Vector2Int.right * doors);
            AddDecor(_config.PorchCanopy, door, _config.SupermarketCanopy);
            int kind = _random.Next(_config.SupermarketWindows.Count);
            for (int left = door.x - gap + 1 - width; left >= house.Area.xMin + edge; left -= width) {
                AddDecor(_config.Showcase, new Vector2Int(left, door.y), _config.SupermarketWindows[kind++ % _config.SupermarketWindows.Count]);
            }

            for (int left = door.x + doors + gap - 2; left + width <= house.Area.xMax - edge; left += width) {
                AddDecor(_config.Showcase, new Vector2Int(left, door.y), _config.SupermarketWindows[kind++ % _config.SupermarketWindows.Count]);
            }
        }

        // Без щитка фонарь от автоматов не зависит, а со щитком всегда исправен: игрок видит в линзе, что ток до него доходит
        private WallDecor AddPorchLamp(Vector2Int position, IObservable<bool> power) {
            WallDecor lamp = AddDecor(_config.PorchLamp, position);
            if (power != null) {
                lamp.GetComponent<AutoLamp>().Connect(power, true);
            }

            return lamp;
        }

        private WallDecor AddDecor(WallDecor prefab, Vector2Int position, Sprite sprite = null) {
            WallDecor decor = Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root);
            FurnitureView.SetSprite(decor, sprite);
            return decor;
        }
    }
}
