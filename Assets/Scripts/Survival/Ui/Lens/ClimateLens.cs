using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Линза температуры или влажности: комнаты залиты цветом ступени и подписаны. Улица красит затемнение вокруг
    public class ClimateLens : ILens {
        // Туман рисуется на тысячном слое
        private const int DimmingOrder = 1010, RoomOrder = 1011, LabelOrder = 1013;
        private const float RoomAlpha = 0.42f, OutdoorTint = 0.3f;
        private static readonly Color Dimming = new(0.04f, 0.07f, 0.13f, 0.55f);

        private class RoomView {
            public RoomMesh Mesh;
            public ClimateLabel Label;
        }

        private readonly SurvivalUiConfig _config;
        private readonly ClimateScale _scale;
        private readonly IFogOfWarService _fog;
        private readonly Func<Room, float> _getValue;
        private readonly Func<float, string> _getText;
        private readonly Func<Comfort, float, bool> _isGood;
        private readonly Room _outdoors;
        private readonly List<(Room Room, RectInt Area, RectInt Storey)> _rooms;
        private readonly Dictionary<Room, RoomView> _views = new();
        private readonly GameObject _root;
        private readonly SpriteRenderer _dimming;
        private bool _isFar;

        public ClimateLens(string name, SurvivalUiConfig config, ClimateScale scale, IRoomService rooms, IFogOfWarService fog, RectInt map, Func<Room, float> getValue, Func<float, string> getText,
            Func<Comfort, float, bool> isGood) {
            _config = config;
            _scale = scale;
            _fog = fog;
            _getValue = getValue;
            _getText = getText;
            _isGood = isGood;
            _outdoors = rooms.Outdoors;
            _rooms = rooms.Rooms.Where(r => r.Cells.Count > 0).Select(r => (r, GetArea(r.Cells), GetStorey(r))).ToList();
            _root = new GameObject(name);
            _root.SetActive(false);
            _dimming = CreateDimming(map);
        }

        public void SetActive(bool isActive) {
            _root.SetActive(isActive);
            if (isActive) {
                Refresh();
            }
        }

        public void SetFar(bool isFar) {
            if (_isFar != isFar) {
                _isFar = isFar;
                if (_root.activeSelf) {
                    Refresh();
                }
            }
        }

        public void Refresh() {
            Color outdoor = _scale.GetColor(_getValue(_outdoors));
            _dimming.color = new Color(Mathf.Lerp(Dimming.r, outdoor.r, OutdoorTint), Mathf.Lerp(Dimming.g, outdoor.g, OutdoorTint), Mathf.Lerp(Dimming.b, outdoor.b, OutdoorTint), Dimming.a);
            RectInt screen = GetScreen();
            foreach ((Room room, RectInt area, RectInt storey) in _rooms) {
                if (!area.Overlaps(screen)) {
                    continue;
                }

                if (_isFar || _fog.IsCovered(storey)) {
                    if (_views.TryGetValue(room, out RoomView hidden)) {
                        SetShown(hidden, false);
                    }
                } else {
                    RefreshRoom(room);
                }
            }
        }

        private void RefreshRoom(Room room) {
            if (!_views.TryGetValue(room, out RoomView view)) {
                if (!room.Cells.Any(_fog.IsOpened)) {
                    return;
                }

                _views[room] = view = new RoomView {
                    Mesh = new RoomMesh(_root.transform, _config.LensMaterial, RoomOrder), Label = new ClimateLabel(_root.transform, _config, LabelOrder)
                };
            }

            if (view.Mesh.SetCells(room.Cells, _fog.IsOpened)) {
                view.Label.Place(view.Mesh.Center, view.Mesh.Count);
            }

            SetShown(view, true);
            float value = Mathf.Round(_getValue(room));
            Color color = _scale.GetColor(value);
            color.a = RoomAlpha;
            view.Mesh.Paint(color);
            view.Label.Show(_getText(value), _isGood(Comfort.Get(Race.Plants), value), _isGood(Comfort.Get(Race.Robots), value));
        }

        private static void SetShown(RoomView view, bool isShown) {
            view.Mesh.SetActive(isShown);
            view.Label.SetActive(isShown);
        }

        private SpriteRenderer CreateDimming(RectInt map) {
            // За краем карты трава продолжается
            const int beyond = 80;
            SpriteRenderer dimming = new GameObject("Dimming").AddComponent<SpriteRenderer>();
            dimming.transform.SetParent(_root.transform, false);
            dimming.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.zero, 1f, 0, SpriteMeshType.FullRect);
            dimming.sharedMaterial = _config.LensMaterial;
            dimming.sortingOrder = DimmingOrder;
            dimming.transform.position = new Vector3(map.xMin - beyond, map.yMin - beyond);
            dimming.transform.localScale = new Vector3(map.width + 2 * beyond, map.height + 2 * beyond, 1f);
            return dimming;
        }

        private static RectInt GetArea(IEnumerable<Vector2Int> cells) {
            Vector2Int min = cells.Aggregate(Vector2Int.Min), max = cells.Aggregate(Vector2Int.Max);
            return new RectInt(min, max - min + Vector2Int.one);
        }

        private static RectInt GetStorey(Room room) => new(room.House.Position + Vector2Int.up * (room.Storey * Storeys.MapOffset), room.House.Plan.Size);

        private static RectInt GetScreen() {
            Camera camera = Camera.main;
            Vector2 half = new(camera!.orthographicSize * camera.aspect + 1f, camera.orthographicSize + 1f);
            return new RectInt(Vector2Int.FloorToInt((Vector2)camera.transform.position - half), Vector2Int.CeilToInt(half * 2f));
        }
    }
}
