using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Survival {
    // Существа у второго игрока: кто есть, где и чем занят
    public static class CreatureSharing {
        private const string AliveKey = "creatures alive", CreaturesKey = "creatures", LeapKey = "creature leap", HitKey = "creature hit", TrapsKey = "traps";
        private const float Pixel = 1f / 32f;

        public static void Share(ISharingService sharing, CreatureService creatures) {
            sharing.ShareEach(CreaturesKey, () => creatures.Creatures, WriteId, Write, r => creatures.GetOrCreate(r.ReadUInt16(), (CreatureKind)r.ReadByte()), Read, RemoteWalk.Interval);
            sharing.Share(AliveKey, w => WriteAlive(w, creatures.Creatures), r => creatures.KeepOnly(ReadAlive(r)), RemoteWalk.Interval);
            sharing.ShareEach(TrapsKey, () => ActiveObjects<Trap>.All, (w, t) => w.WriteReference(t), (w, t) => w.Write(t.IsSet), r => r.ReadReference<Trap>(), ReadTrap, RemoteWalk.Interval);
            sharing.Listen(LeapKey, r => creatures.Find(r.ReadUInt16())?.Echo.Leap(r.ReadPosition()));
            sharing.Listen(HitKey, r => creatures.Find(r.ReadUInt16())?.Echo.Hit(r.ReadPosition(), r.ReadPosition()));
        }

        private static void WriteId(SharedWriter writer, Creature creature) {
            writer.Write((ushort)creature.Number);
            writer.Write((byte)creature.Config.Kind);
        }

        private static void Write(SharedWriter writer, Creature creature) {
            writer.WriteRounded(creature.Position.x, Pixel);
            writer.WriteRounded(creature.Position.y, Pixel);
            writer.Write((byte)creature.State);
            writer.Write(creature.IsMoving);
            writer.Write(creature.IsLookingRight);
        }

        private static void Read(SharedReader reader, Creature creature) {
            Vector2 position = new(reader.ReadRounded(Pixel), reader.ReadRounded(Pixel));
            creature.State = (CreatureState)reader.ReadByte();
            creature.IsMoving = reader.ReadBoolean();
            creature.IsLookingRight = reader.ReadBoolean();
            creature.Echo.Follow(position);
        }

        private static void ReadTrap(SharedReader reader, Trap trap) {
            if (!reader.ReadBoolean() && trap.IsSet) {
                trap.Spring();
            }
        }

        private static void WriteAlive(SharedWriter writer, IReadOnlyList<Creature> creatures) {
            writer.Write((byte)creatures.Count);
            foreach (Creature creature in creatures) {
                writer.Write((ushort)creature.Number);
            }
        }

        private static HashSet<int> ReadAlive(SharedReader reader) => Enumerable.Range(0, reader.ReadByte()).Select(_ => (int)reader.ReadUInt16()).ToHashSet();

        public static void TellLeap(this ISharingService sharing, Creature creature, Vector2 place) {
            sharing.Tell(LeapKey, w => {
                w.Write((ushort)creature.Number);
                w.Write(place);
            });
        }

        public static void TellHit(this ISharingService sharing, Creature creature, Vector2 victim) {
            sharing.Tell(HitKey, w => {
                w.Write((ushort)creature.Number);
                w.Write(creature.Position);
                w.Write(victim);
            });
        }
    }
}
