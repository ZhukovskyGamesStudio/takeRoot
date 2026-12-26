using System.Collections.Generic;
using UnityEngine;

namespace LevelGeneration {
    // Ставит всё, что снаружи дома: крышу, крыльцо и забор
    public class YardBuilder {
        private const int ChimneyDistance = 2;

        private readonly LevelGenerationConfig _config;
        private readonly Transform _root;

        public YardBuilder(LevelGenerationConfig config, Transform root) {
            _config = config;
            _root = root;
        }

        public void AddRoofs(PlacedHouse house, HouseStyle style) {
            List<RectInt> blocks = house.Plan.GetBlocks();
            foreach (RectInt block in blocks) {
                Roof roof = Object.Instantiate(_config.Roof, _root);
                roof.Init(new RectInt(block.position + house.Position, block.size));
                RoofTiler.Lay(roof.Tilemap, roof.Cells, style.Roof);
                if (block.Equals(blocks[0])) {
                    AddRoofDetails(roof, house.StyleNumber);
                }
            }
        }

        // Труба у конька, антенна на коньке с другой стороны, между ними мансардные окна
        private void AddRoofDetails(Roof roof, int number) {
            RectInt cells = roof.Cells;
            int ridge = RoofTiler.GetRidgeY(cells);
            int left = cells.xMin + cells.width / 5, right = cells.xMax - 1 - cells.width / 5;
            bool isChimneyLeft = number % 2 == 0;
            roof.AddDetail(_config.Chimney, new Vector2Int(isChimneyLeft ? left : right, ridge - ChimneyDistance));
            if (number % 3 != 0) {
                roof.AddDetail(_config.Antenna, new Vector2Int(isChimneyLeft ? right : left, ridge));
            }

            int skylights = number % 4, step = (right - left) / (skylights + 1);
            for (int i = 1; i <= skylights; i++) {
                roof.AddDetail(_config.Skylight, new Vector2Int(left + step * i, (cells.yMin + ridge) / 2));
            }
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

            AddDecor(_config.PorchCanopy, left, style.Canopy);
            AddDecor(_config.PorchLamp, door + Vector2Int.right * entrance.Area.width);
            int number = house.Number / 2;
            if (number < _config.HouseNumbers.Count) {
                AddDecor(_config.HouseNumber, left, _config.HouseNumbers[number]);
            }
        }

        public void AddFence(FencePlan fence, FenceSprites sprites) {
            RectInt area = fence.Area;
            GridObject spawned = Object.Instantiate(_config.Fence, new Vector3(area.xMin, area.yMin), Quaternion.identity, _root);
            spawned.SetFootprint(new RectInt(0, 0, area.width, area.height));
            bool isAlongView = area.height > 1;
            foreach (Vector2Int cell in area.GetCells()) {
                AddPart(spawned.transform, cell, isAlongView ? sprites.Side : sprites.Front);
            }

            AddPart(spawned.transform, area.min, sprites.Post);
            if (area.size != Vector2Int.one) {
                AddPart(spawned.transform, area.max - Vector2Int.one, sprites.Post);
            }
        }

        private void AddPart(Transform parent, Vector2Int cell, Sprite sprite) {
            Object.Instantiate(_config.FencePart, new Vector3(cell.x, cell.y), Quaternion.identity, parent).sprite = sprite;
        }

        private void AddDecor(WallDecor prefab, Vector2Int position, Sprite sprite = null) {
            FurnitureView.SetSprite(Object.Instantiate(prefab, new Vector3(position.x, position.y), Quaternion.identity, _root), sprite);
        }
    }
}
