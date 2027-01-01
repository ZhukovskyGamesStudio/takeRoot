using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Что существа замечают: движение на виду и окна, где горит свет и кто-то есть
    public class CreatureSenses {
        private const float DarkEnough = 0.35f, LampsInterval = 2f;

        private readonly GiantMap _map;
        private readonly CreaturePlaces _places;
        private readonly IRoomService _rooms;
        private readonly IWeatherService _weather;
        private readonly List<Vector2Int> _litPlaces = new();
        private readonly HashSet<Room> _litRooms = new();
        private readonly Dictionary<AI.Settler, float> _sparedUntil = new();
        private float _nextLamps;

        public CreatureSenses(GiantMap map, CreaturePlaces places, IRoomService rooms, IWeatherService weather) {
            _map = map;
            _places = places;
            _rooms = rooms;
            _weather = weather;
        }

        // Ближайший, кого видно: тихо сидящего в темноте не замечают, даже проходя мимо
        public AI.Settler FindVisible(Vector2Int from, CreatureConfig config, float limit = float.MaxValue) {
            AI.Settler nearest = null;
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (!IsNoticeable(settler)) {
                    continue;
                }

                Vector2Int cell = settler.PosOnGrid;
                float distance = Vector2Int.Distance(cell, from);
                if (distance < limit && distance < GetSight(settler, cell, config) && _map.CanSee(from, cell)) {
                    nearest = settler;
                    limit = distance;
                }
            }

            return nearest;
        }

        // На других этажах никого не видно, а только что битого пока не трогают
        public bool IsNoticeable(AI.Settler settler) {
            return settler.Mover != null && !settler.Data.Dead && Storeys.GetStorey(settler.PosOnGrid.y) == 0 && !(_sparedUntil.TryGetValue(settler, out float until) && Time.time < until);
        }

        public void Spare(AI.Settler settler, float seconds) => _sparedUntil[settler] = Time.time + seconds;

        private float GetSight(AI.Settler settler, Vector2Int cell, CreatureConfig config) {
            Room room = _rooms.Get(cell);
            float light = _litRooms.Contains(room) ? 1f : _weather.Sunlight * (room.IsOutdoors ? 1f : 0.5f);
            if (settler.Mover.IsMoving) {
                return Mathf.Lerp(config.SightInDark, config.SightInLight, light);
            }

            return light < DarkEnough ? config.StillInDark : Mathf.Lerp(config.StillInDark, config.StillInLight, light);
        }

        // Ближайшее светящееся окно, место снаружи
        public Vector2Int? FindLamp(Vector2 from, float radius) {
            FindLitRooms();
            Vector2Int? nearest = null;
            foreach (Vector2Int place in _litPlaces) {
                float distance = Vector2.Distance(place, from);
                if (distance < radius) {
                    nearest = place;
                    radius = distance;
                }
            }

            return nearest;
        }

        private void FindLitRooms() {
            if (Time.time < _nextLamps) {
                return;
            }

            _nextLamps = Time.time + LampsInterval;
            _litPlaces.Clear();
            _litRooms.Clear();
            // Днём горящая лампа незаметна
            if (_weather.Sunlight > DarkEnough) {
                return;
            }

            HashSet<Room> occupied = new();
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (Storeys.GetStorey(settler.PosOnGrid.y) == 0) {
                    occupied.Add(_rooms.Get(settler.PosOnGrid));
                }
            }

            foreach (LightSource source in ActiveObjects<LightSource>.All) {
                Vector2Int cell = Vector2Int.RoundToInt(source.Origin);
                Room room = _rooms.Get(cell);
                if (!room.IsOutdoors && occupied.Contains(room) && _litRooms.Add(room) && _places.FindOutside(cell, null, 12) is { } outside) {
                    _litPlaces.Add(outside);
                }
            }
        }
    }
}
