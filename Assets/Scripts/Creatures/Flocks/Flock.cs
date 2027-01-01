using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Стая: держатся вожака, вместе пугаются и вместе перебираются. Одиночка — стая из одного
    public class Flock {
        private const int Tries = 8;

        private readonly List<CreatureMind> _members = new();

        // Кто куда встаёт, чтобы не садились друг на друга
        private readonly Dictionary<CreatureMind, Vector2Int> _places = new();

        public CreatureConfig Config { get; }

        // Своё место: вокруг него стая бродит
        public Vector2 Anchor { get; set; }
        public IReadOnlyList<CreatureMind> Members => _members;
        public CreatureMind Leader => _members[0];

        public Flock(CreatureConfig config, Vector2 anchor) {
            Config = config;
            Anchor = anchor;
        }

        public void Add(CreatureMind member) {
            _members.Add(member);
            _places[member] = member.Cell;
        }

        public void Remove(CreatureMind member) {
            _members.Remove(member);
            _places.Remove(member);
        }

        // Место среди своих, где ещё никто не стоит. member == null — ещё не пришёл
        public Vector2Int? PickPlace(CreaturePlaces places, Vector2 middle, CreatureMind member, bool canBeAtEdge = false) {
            for (int i = 0; i < Tries; i++) {
                if (places.PickAround(middle, Config.FlockSpread, member?.Walker.Avoided, 0f, canBeAtEdge) is { } place && !IsTaken(place, member)) {
                    if (member != null) {
                        _places[member] = place;
                    }

                    return place;
                }
            }

            return null;
        }

        private bool IsTaken(Vector2Int place, CreatureMind member, bool canBeAtEdge = false) {
            foreach (CreatureMind other in _members) {
                if (other != member && (IsOver(_places[other], place) || other == Leader && IsOver(other.Cell, place))) {
                    return true;
                }
            }

            return false;
        }

        // Тела легли бы друг на друга
        private bool IsOver(Vector2Int a, Vector2Int b) => Mathf.Abs(a.y - b.y) <= 1 && Mathf.Abs(a.x - b.x) < Mathf.Max(1f, Config.ClickArea.width * 0.8f);

        // Испугался один — сорвались все
        public void Alarm(Vector2 danger) {
            foreach (CreatureMind member in _members) {
                member.Scare(danger);
            }
        }
    }
}
