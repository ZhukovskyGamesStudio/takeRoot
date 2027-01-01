using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Где идут тела обезумевших. Двигает их хост, а сам сетевой объект знает только, где появился
    public class GiantBodies : IUpdatable {
        private const string BodiesKey = "giant bodies";
        private const float Pixel = 1f / 32f;

        private readonly Dictionary<AI.Zombie, RemoteWalk> _walks = new();

        public GiantBodies(ISharingService sharing, IUpdateService update, INetworkService network) {
            sharing.Share(BodiesKey, Write, Read, RemoteWalk.Interval);
            if (!network.IsHost) {
                update.Register(this);
            }
        }

        private static void Write(SharedWriter writer) {
            List<AI.Zombie> bodies = ActiveObjects<AI.Zombie>.All.Where(z => z.IsSpawned).ToList();
            writer.Write((byte)bodies.Count);
            foreach (AI.Zombie body in bodies) {
                writer.WriteReference(body);
                writer.WriteRounded(body.transform.position.x, Pixel);
                writer.WriteRounded(body.transform.position.y, Pixel);
                writer.Write(body.transform.localScale.x < 0f);
            }
        }

        private void Read(SharedReader reader) {
            int count = reader.ReadByte();
            for (int i = 0; i < count; i++) {
                AI.Zombie body = reader.ReadReference<AI.Zombie>();
                Vector2 position = new(reader.ReadRounded(Pixel), reader.ReadRounded(Pixel));
                bool isMirrored = reader.ReadBoolean();
                if (body == null) {
                    continue;
                }

                if (!_walks.TryGetValue(body, out RemoteWalk walk)) {
                    _walks[body] = walk = new RemoteWalk(body.transform.position);
                }

                walk.GoTo(position);
                Vector3 scale = body.transform.localScale;
                body.transform.localScale = new Vector3(Mathf.Abs(scale.x) * (isMirrored ? -1f : 1f), scale.y, scale.z);
            }
        }

        public void Update() {
            foreach (AI.Zombie gone in _walks.Keys.Where(b => b == null).ToList()) {
                _walks.Remove(gone);
            }

            foreach ((AI.Zombie body, RemoteWalk walk) in _walks) {
                Vector2 position = walk.Position;
                body.transform.position = new Vector3(position.x, position.y, body.transform.position.z);
            }
        }

        public void Dispose() { }
    }
}
