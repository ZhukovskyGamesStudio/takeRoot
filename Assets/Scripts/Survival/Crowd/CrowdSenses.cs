using System.Collections.Generic;
using UnityEngine;

namespace Survival {
    // Что замечают обезумевшие: движение на виду, недавний шум и окна, где горит свет и кто-то есть
    public class CrowdSenses {
        private const float NoiseMemory = 6f, StillBonus = 0.4f, DarkEnough = 0.35f, TouchDistance = 1.5f, LampsInterval = 2f;

        private readonly CrowdConfig _config;
        private readonly GiantMap _map;
        private readonly IRoomService _rooms;
        private readonly IWeatherService _weather;
        private readonly IWoundService _wounds;
        private readonly IMoodService _mood;
        private readonly DoorBreaker _doors;
        private readonly DangerNews _news;
        private readonly List<(Noise noise, float time)> _noises = new();
        private readonly List<Vector2Int> _litPlaces = new();
        private readonly HashSet<Room> _litRooms = new();
        private readonly Dictionary<AI.Settler, float> _sparedUntil = new();
        private float _nextLamps;

        public int Hurts { get; private set; }

        public CrowdSenses(CrowdConfig config, GiantMap map, IRoomService rooms, IWeatherService weather, IWoundService wounds, IMoodService mood, DoorBreaker doors, DangerNews news) {
            _config = config;
            _map = map;
            _rooms = rooms;
            _weather = weather;
            _wounds = wounds;
            _mood = mood;
            _doors = doors;
            _news = news;
        }

        public void Hear(Noise noise) {
            _noises.RemoveAll(n => Time.time - n.time > NoiseMemory);
            _noises.Add((noise, Time.time));
        }

        public AI.Settler FindVisible(Vector2Int from) {
            AI.Settler nearest = null;
            float nearestDistance = float.MaxValue;
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (settler.Mover == null || settler.Data.Dead || IsSpared(settler)) {
                    continue;
                }

                Vector2Int cell = settler.PosOnGrid;
                float distance = Vector2Int.Distance(cell, from);
                if (distance < nearestDistance && distance < GetSight(settler, cell) && _map.CanSee(from, cell)) {
                    nearest = settler;
                    nearestDistance = distance;
                }
            }

            return nearest;
        }

        public bool IsSpared(AI.Settler settler) => _sparedUntil.TryGetValue(settler, out float until) && Time.time < until;

        // Тихо сидящего в темноте не увидят, даже проходя мимо
        private float GetSight(AI.Settler settler, Vector2Int cell) {
            float light = _litRooms.Contains(_rooms.Get(cell)) ? 1f : _weather.Sunlight * (_rooms.Get(cell).IsOutdoors ? 1f : 0.5f);
            if (settler.Mover.IsMoving) {
                return Mathf.Lerp(_config.SightInDark, _config.SightInLight, light);
            }

            return light < DarkEnough ? TouchDistance : Mathf.Lerp(_config.SightInDark, _config.SightInLight, light) * StillBonus;
        }

        // Куда тянет: место снаружи дома
        public Vector2Int? FindLure(Vector2 from) {
            FindLitRooms();
            foreach ((Noise noise, float time) in _noises) {
                if (Time.time - time < NoiseMemory && Vector2.Distance(noise.Cell, from) < noise.Loudness) {
                    return FindOutside(noise.Cell);
                }
            }

            Vector2Int? nearest = null;
            float nearestDistance = _config.LampRadius;
            foreach (Vector2Int place in _litPlaces) {
                float distance = Vector2.Distance(place, from);
                if (distance < nearestDistance) {
                    nearest = place;
                    nearestDistance = distance;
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
                if (!room.IsOutdoors && occupied.Contains(room) && _litRooms.Add(room) && FindOutside(cell) is { } outside) {
                    _litPlaces.Add(outside);
                }
            }
        }

        private Vector2Int? FindOutside(Vector2Int cell) {
            for (int radius = 0; radius <= 12; radius++) {
                for (int x = -radius; x <= radius; x++) {
                    int y = radius - Mathf.Abs(x);
                    if (IsRoomy(cell + new Vector2Int(x, -y))) {
                        return cell + new Vector2Int(x, -y);
                    }

                    if (IsRoomy(cell + new Vector2Int(x, y))) {
                        return cell + new Vector2Int(x, y);
                    }
                }
            }

            return null;

            bool IsRoomy(Vector2Int place) => _map.IsOutdoors(place);
        }

        public void Hurt(AI.Settler settler, float wound) {
            Hurts++;
            _sparedUntil[settler] = Time.time + _config.SpareSeconds;
            _wounds.Wound(settler, wound, "схватил великан");
        }

        public void Knock(Vector2 position, float radius, float chance) {
            foreach (AI.Settler settler in ActiveObjects<AI.Settler>.All) {
                if (Vector2.Distance(settler.PosOnGrid, position) < radius * 2f) {
                    _mood.Remember(settler, "кто-то стучал в дверь", -4f, 8f);
                }
            }

            if (Random.value < chance && _doors.TryBreak(position, radius)) {
                _news.TellAt(position, "Занавесьте проём или переселитесь глубже в дом", NotificationType.Warning, "Великан выломал дверь. Проём теперь открыт для всех");
            }
        }
    }
}
