using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Стая: держатся вожака, вместе пугаются и вместе перебираются. Одиночка — стая из одного
    public class Flock {
        private readonly List<CreatureMind> _members = new();

        public CreatureConfig Config { get; }

        // Своё место: вокруг него стая бродит
        public Vector2 Anchor { get; set; }
        public IReadOnlyList<CreatureMind> Members => _members;
        public CreatureMind Leader => _members[0];

        public Flock(CreatureConfig config, Vector2 anchor) {
            Config = config;
            Anchor = anchor;
        }

        public void Add(CreatureMind member) => _members.Add(member);
        public void Remove(CreatureMind member) => _members.Remove(member);

        // Испугался один — сорвались все
        public void Alarm(Vector2 danger) {
            foreach (CreatureMind member in _members) {
                member.Scare(danger);
            }
        }
    }
}
