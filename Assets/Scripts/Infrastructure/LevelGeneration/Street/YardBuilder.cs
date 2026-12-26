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

        private readonly LevelGenerationConfig _config;
        private readonly Transform _root;
        private readonly Random _random = new(0);

        public YardBuilder(LevelGenerationConfig config, Transform root) {
            _config = config;
            _root = root;
        }

        // Первая крыша — над самим домом
        public List<Roof> AddRoofs(PlacedHouse house, HouseStyle style) {
            List<Roof> roofs = new();
            List<RectInt> blocks = house.Plan.GetBlocks();
            foreach (RectInt block in blocks) {
                Roof roof = Object.Instantiate(_config.Roof, _root);
                roofs.Add(roof);
                roof.Init(new RectInt(block.position + house.Position, block.size), house.Lift);
                RoofTiler.Lay(roof.Tilemap, roof.Cells, style.Roof);
                if (block.Equals(blocks[0])) {
                    AddRoofDetails(roof, house);
                }
            }

            return roofs;
        }

        public void AddUpperRoof(Roof seenFromStreet) {
            Roof roof = Object.Instantiate(_config.Roof, _root);
            RectInt house = seenFromStreet.House;
            roof.Init(new RectInt(house.position + Vector2Int.up * Storeys.MapOffset, house.size));
            roof.CopyLookOf(seenFromStreet);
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
        public void SetOnGround(PlacedHouse house) {
            foreach (RectInt block in house.Plan.GetBlocks()) {
                RectInt area = new(block.position + house.Position, block.size);
                AddShadow(_config.SideShadow, new Vector2(area.xMax - 0.5f, area.yMin - 0.5f), new Vector2(0f, area.height));
                AddShadow(_config.FrontShadow, new Vector2(area.xMin - 0.5f, area.yMin - 0.5f), new Vector2(area.width, 0f));
                float density = house.Yard == YardCharacter.Neglected ? 0.8f : 0.3f;
                for (int x = area.xMin; x < area.xMax; x++) {
                    bool isDoor = house.Plan.Passages.Any(p => p.IsEntrance && x >= house.Position.x + p.Area.xMin - 1 && x <= house.Position.x + p.Area.xMax);
                    if (!isDoor && _random.Chance(density)) {
                        AddPlant(_config.GrassTufts[_random.Next(_config.GrassTufts.Count)], new Vector2(x + _random.Range(-12, 12) / PixelsPerCell, area.yMin - 0.6f), _root);
                    }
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

        public void AddPorch(PlacedHouse house, PassagePlan entrance, HouseStyle style) {
            Vector2Int door = entrance.Area.position + house.Position;
            bool isFacingUs = !house.IsStreetOnNorth;
            if (house.Plan.IsWorkshopEntrance(entrance)) {
                if (isFacingUs) {
                    AddDecor(_config.PorchLamp, door + Vector2Int.right * entrance.Area.width);
                }

                return;
            }

            Vector2Int left = door + Vector2Int.left;
            SpriteRenderer porch = isFacingUs ? _config.Porch : _config.BackPorch;
            Object.Instantiate(porch, new Vector3(left.x - 0.5f, isFacingUs ? left.y - 0.5f : left.y + 0.5f), Quaternion.identity, _root);
            if (!isFacingUs) {
                return;
            }

            if (house.HasCanopy) {
                AddDecor(_config.PorchCanopy, left, style.Canopy);
            }

            AddDecor(_config.PorchLamp, door + Vector2Int.right * entrance.Area.width);
            int number = house.Number / 2;
            if (number < _config.HouseNumbers.Count) {
                // Рядом с крыльцом, а если там окно — между столбом и дверью
                int beside = entrance.Area.xMin - 2;
                bool isWindow = house.Plan.Windows.Any(w => w.IsSeenFromOutside && beside >= w.Position.x - 1 && beside <= w.Position.x + WindowPlan.Width);
                AddDecor(_config.HouseNumber, isWindow ? left : left + Vector2Int.left, _config.HouseNumbers[number]);
            }
        }

        public void AddFence(FencePlan fence, FenceSprites sprites) {
            RectInt area = fence.Area;
            GridObject spawned = Object.Instantiate(_config.Fence, new Vector3(area.xMin, area.yMin), Quaternion.identity, _root);
            spawned.SetFootprint(new RectInt(0, 0, area.width, area.height));
            foreach (Vector2Int cell in area.GetCells()) {
                AddPart(spawned.transform, cell, GetRepeated(sprites.Front, cell.x));
            }

            AddPart(spawned.transform, area.min, sprites.Post);
            if (area.size != Vector2Int.one) {
                AddPart(spawned.transform, area.max - Vector2Int.one, sprites.Post);
            }
        }

        // Участки уходят и ниже нуля, поэтому обычного остатка мало
        private static Sprite GetRepeated(List<Sprite> sprites, int cell) {
            return sprites[(cell % sprites.Count + sprites.Count) % sprites.Count];
        }

        private void AddPart(Transform parent, Vector2Int cell, Sprite sprite) {
            Object.Instantiate(_config.FencePart, new Vector3(cell.x, cell.y), Quaternion.identity, parent).sprite = sprite;
        }

        private void AddDecor(WallDecor prefab, Vector2Int position, Sprite sprite = null) {
            FurnitureView.SetSprite(Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root), sprite);
        }
    }
}
