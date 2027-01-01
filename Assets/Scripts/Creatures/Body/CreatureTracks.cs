using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Следы: по ним видно, где ходит зверь, ещё до встречи с ним
    public class CreatureTracks {
        private const string StepKey = "creature step";
        private const int MaxTracks = 240, OrderOnGround = -40;
        private const float StepLength = 1.6f, HalfWidth = 0.25f, PairGap = 0.55f;

        private readonly List<CreatureConfig> _configs;
        private readonly CreatureGround _ground;
        private readonly ISharingService _sharing;
        private readonly Transform _root;
        private readonly Queue<SpriteRenderer> _tracks = new();
        private readonly Dictionary<Creature, (Vector2 place, bool isLeftPaw)> _steps = new();

        public CreatureTracks(List<CreatureConfig> configs, CreatureGround ground, ISharingService sharing) {
            _configs = configs;
            _ground = ground;
            _sharing = sharing;
            _sharing.Listen(StepKey, r => Step(_configs[r.ReadByte()], r.ReadPosition(), r.ReadPosition(), r.ReadBoolean()));
            _sharing.CatchUp("creature tracks", WriteTracks, ReadTracks);
            _root = new GameObject("CreatureTracks").transform;
        }

        private void WriteTracks(SharedWriter writer) {
            writer.Write(_tracks.Count);
            foreach (SpriteRenderer track in _tracks) {
                int config = FindConfig(track.sprite);
                writer.Write((Vector2)track.transform.position);
                writer.Write((byte)config);
                writer.Write(track.sprite == _configs[config].SideTrack);
                writer.Write(track.flipX);
                writer.Write(track.flipY);
            }
        }

        private void ReadTracks(SharedReader reader) {
            for (int i = reader.ReadInt32(); i > 0; i--) {
                SpriteRenderer track = GetFree();
                track.transform.position = reader.ReadPosition();
                CreatureConfig config = _configs[reader.ReadByte()];
                track.sprite = reader.ReadBoolean() ? config.SideTrack : config.Track;
                track.sharedMaterial = config.Material;
                track.flipX = reader.ReadBoolean();
                track.flipY = reader.ReadBoolean();
            }
        }

        private int FindConfig(Sprite track) => _configs.FindIndex(c => c.Track == track || c.SideTrack == track);

        public void Follow(Creature creature) {
            if (creature.Config.Track == null) {
                return;
            }

            Vector2 position = creature.Position;
            if (!_steps.TryGetValue(creature, out (Vector2 place, bool isLeftPaw) last)) {
                last = (position, false);
                _steps[creature] = last;
            }

            if (Vector2.Distance(position, last.place) < StepLength) {
                return;
            }

            Vector2 direction = (position - last.place).normalized;
            bool isLeftPaw = !last.isLeftPaw;
            _steps[creature] = (position, isLeftPaw);
            Step(creature.Config, position, direction, isLeftPaw);
            _sharing.Tell(StepKey, w => {
                w.Write((byte)_configs.IndexOf(creature.Config));
                w.Write(position);
                w.Write(direction);
                w.Write(isLeftPaw);
            });
        }

        private void Step(CreatureConfig config, Vector2 position, Vector2 direction, bool isLeftPaw) {
            // Задняя лапа ступает сразу за передней: следы идут парами
            Vector2 aside = new Vector2(-direction.y, direction.x) * (isLeftPaw ? HalfWidth : -HalfWidth);
            Put(config, position + aside, direction, isLeftPaw);
            Put(config, position + aside - direction * PairGap, direction, isLeftPaw);
        }

        private void Put(CreatureConfig config, Vector2 place, Vector2 direction, bool isLeftPaw) {
            if (!_ground.CanLeaveTrack(place)) {
                return;
            }

            SpriteRenderer track = GetFree();
            track.transform.position = place;
            track.sharedMaterial = config.Material;
            // Пиксели не поворачиваем: след либо вдоль экрана, либо поперёк, отдельным рисунком
            bool isSideways = Mathf.Abs(direction.x) > Mathf.Abs(direction.y);
            track.sprite = isSideways ? config.SideTrack : config.Track;
            track.flipX = isSideways ? direction.x < 0f : isLeftPaw;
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
                track.sortingOrder = OrderOnGround;
            }

            _tracks.Enqueue(track);
            return track;
        }
    }
}
