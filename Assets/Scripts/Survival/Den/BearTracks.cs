using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Следы: по ним видно, где ходит медведь, ещё до встречи с ним
    public class BearTracks {
        private const int MaxTracks = 160, OrderOnGround = -40;
        private const float StepLength = 1.6f, HalfWidth = 0.25f;

        private readonly DenConfig _config;
        private readonly GiantMap _map;
        private readonly Transform _root;
        private readonly Queue<SpriteRenderer> _tracks = new();
        private Vector2 _last;
        private bool _isLeftPaw;

        public BearTracks(DenConfig config, GiantMap map) {
            _config = config;
            _map = map;
            _root = new GameObject("BearTracks").transform;
        }

        public void Follow(Vector2 position) {
            if (_config.Track == null || Vector2.Distance(position, _last) < StepLength) {
                return;
            }

            Vector2 direction = (position - _last).normalized;
            _last = position;
            if (!_map.IsOutdoors(Vector2Int.RoundToInt(position))) {
                return;
            }

            _isLeftPaw = !_isLeftPaw;
            SpriteRenderer track = GetFree();
            track.transform.position = position + new Vector2(-direction.y, direction.x) * (_isLeftPaw ? HalfWidth : -HalfWidth);
            // Пиксели не поворачиваем: след либо вдоль экрана, либо поперёк, отдельным рисунком
            bool isSideways = Mathf.Abs(direction.x) > Mathf.Abs(direction.y);
            track.sprite = isSideways ? _config.SideTrack : _config.Track;
            track.flipX = isSideways ? direction.x < 0f : _isLeftPaw;
            track.flipY = !isSideways && direction.y < 0f;
        }

        // Старый след пропадает, когда нужен новый
        private SpriteRenderer GetFree() {
            SpriteRenderer track;
            if (_tracks.Count >= MaxTracks) {
                track = _tracks.Dequeue();
            } else {
                GameObject body = new("Track");
                body.transform.SetParent(_root, false);
                track = body.AddComponent<SpriteRenderer>();
                track.sharedMaterial = _config.Material;
                track.sortingOrder = OrderOnGround;
            }

            _tracks.Enqueue(track);
            return track;
        }
    }
}
