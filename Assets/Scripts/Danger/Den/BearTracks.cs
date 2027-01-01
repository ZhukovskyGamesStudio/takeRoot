using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Следы: по ним видно, где ходит медведь, ещё до встречи с ним
    public class BearTracks {
        private const string StepKey = "bear step";
        private const int MaxTracks = 240, OrderOnGround = -40;
        private const float StepLength = 1.6f, HalfWidth = 0.25f, PairGap = 0.55f;

        private readonly DenConfig _config;
        private readonly BearGround _ground;
        private readonly ISharingService _sharing;
        private readonly Transform _root;
        private readonly Queue<SpriteRenderer> _tracks = new();
        private Vector2 _last;
        private bool _isLeftPaw;

        public BearTracks(DenConfig config, BearGround ground, ISharingService sharing) {
            _config = config;
            _ground = ground;
            _sharing = sharing;
            _sharing.Listen(StepKey, r => Step(r.ReadPosition(), r.ReadPosition(), r.ReadBoolean()));
            _sharing.CatchUp("bear tracks", WriteTracks, ReadTracks);
            _root = new GameObject("BearTracks").transform;
        }

        private void WriteTracks(SharedWriter writer) {
            writer.Write(_tracks.Count);
            foreach (SpriteRenderer track in _tracks) {
                writer.Write((Vector2)track.transform.position);
                writer.Write(track.sprite == _config.SideTrack);
                writer.Write(track.flipX);
                writer.Write(track.flipY);
            }
        }

        private void ReadTracks(SharedReader reader) {
            for (int i = reader.ReadInt32(); i > 0; i--) {
                SpriteRenderer track = GetFree();
                track.transform.position = reader.ReadPosition();
                track.sprite = reader.ReadBoolean() ? _config.SideTrack : _config.Track;
                track.flipX = reader.ReadBoolean();
                track.flipY = reader.ReadBoolean();
            }
        }

        public void Follow(Vector2 position) {
            if (_config.Track == null || Vector2.Distance(position, _last) < StepLength) {
                return;
            }

            Vector2 direction = (position - _last).normalized;
            _last = position;
            Step(position, direction, !_isLeftPaw);
            _sharing.Tell(StepKey, w => {
                w.Write(position);
                w.Write(direction);
                w.Write(_isLeftPaw);
            });
        }

        private void Step(Vector2 position, Vector2 direction, bool isLeftPaw) {
            _isLeftPaw = isLeftPaw;
            // Задняя лапа ступает сразу за передней: следы идут парами
            Vector2 aside = new Vector2(-direction.y, direction.x) * (_isLeftPaw ? HalfWidth : -HalfWidth);
            Put(position + aside, direction);
            Put(position + aside - direction * PairGap, direction);
        }

        private void Put(Vector2 place, Vector2 direction) {
            if (!_ground.CanLeaveTrack(place)) {
                return;
            }

            SpriteRenderer track = GetFree();
            track.transform.position = place;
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
