using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Survival {
    // Вся грязь города. Пачкает и убирает хост, второй игрок получает изменившиеся квадраты. Начальную оба делают сами из плана
    public class FilthService : IFilthService, IUpdatable {
        private const string OrderKey = "order cleaning";
        private const float ShareInterval = 0.3f, MarksInterval = 0.5f, LitterChance = 0.6f;

        // Больше за раз не обвести: на общем виде помещается меньше
        private const int MaxOrderSide = 200;

        private readonly FilthConfig _config;
        private readonly IPlayerService _player;
        private readonly IInhabitantsService _inhabitants;
        private readonly IRoomService _rooms;
        private readonly IWeatherService _weather;
        private readonly IFogOfWarService _fog;
        private readonly ISharingService _sharing;
        private readonly IUpdateService _update;
        private readonly PavedGround _paved;
        private readonly Dictionary<Vector2Int, FilthChunk> _chunks = new();
        private readonly List<FilthChunk> _changed = new();
        private readonly Dictionary<Room, int> _amounts = new();
        private readonly HashSet<Vector2Int> _ordered = new(), _marked = new(), _hinted = new();

        // Проёмы: комнатой они не считаются, но пол в них есть
        private readonly HashSet<Vector2Int> _doorways = new();
        private readonly Dictionary<IInhabitant, FilthFeet> _feet = new();
        private readonly FilthView _view;
        private readonly CleaningMarks _marks, _hint;
        private bool _areMarksOutdated;
        private float _nextMarksTime;
        private RectInt? _hintArea;

        public IReadOnlyCollection<Vector2Int> Ordered => _ordered;

        public FilthService(FilthConfig config, DistrictPlan plan, IPlayerService player, IInhabitantsService inhabitants, IRoomService rooms, IWeatherService weather, IFogOfWarService fog,
            ISharingService sharing, IUpdateService update) {
            _config = config;
            _player = player;
            _inhabitants = inhabitants;
            _rooms = rooms;
            _weather = weather;
            _fog = fog;
            _sharing = sharing;
            _update = update;
            _paved = new PavedGround(plan);
            if (plan != null) {
                FindDoorways(plan);
                new FilthSeed(config, plan, rooms, (cell, level, kind) => Set(cell, level, kind, Race.None)).Sow();
                foreach (FilthChunk chunk in _chunks.Values) {
                    chunk.IsChanged = false;
                }

                _changed.Clear();
            }

            _view = new FilthView(config, _chunks);
            _marks = new CleaningMarks(config, "CleaningMarks", 1f);
            _hint = new CleaningMarks(config, "CleaningHint", 0.6f);
            sharing.ShareEach("filth", () => _changed, (w, c) => w.Write(c.Number), (w, c) => c.Write(w), r => GetChunk(r.ReadCell()), (r, c) => c.Read(r, OnChanged), ShareInterval);
            sharing.Answer(OrderKey, OnAsked);
            _update.Register(this);
        }

        private void FindDoorways(DistrictPlan plan) {
            foreach (PlacedHouse house in plan.Houses) {
                int storey = 0;
                foreach (HousePlan part in house.Plan.AllStoreys) {
                    AddDoorways(house, part, storey++);
                }

                if (house.Plan.Basement != null) {
                    AddDoorways(house, house.Plan.Basement, Storeys.Basement);
                }
            }
        }

        private void AddDoorways(PlacedHouse house, HousePlan plan, int storey) {
            Vector2Int shift = house.Position + Vector2Int.up * (storey * Storeys.MapOffset);
            _doorways.UnionWith(plan.Passages.SelectMany(p => p.Area.GetCells()).Select(c => c + shift));
        }

        public void Update() {
            if (_player.IsHost) {
                foreach (IInhabitant inhabitant in _inhabitants.GetInhabitants()) {
                    if (!_feet.TryGetValue(inhabitant, out FilthFeet feet)) {
                        _feet[inhabitant] = feet = new FilthFeet();
                    }

                    Walk(feet, Vector2Int.RoundToInt(inhabitant.Position));
                }
            }

            _view.Update();
            if (_areMarksOutdated || _ordered.Count > 0 && Time.unscaledTime >= _nextMarksTime) {
                UpdateMarks();
            }
        }

        // Приказ второго игрока под своим туманом не виден. Разведанное меняется и само, поэтому время от времени заново
        private void UpdateMarks() {
            _areMarksOutdated = false;
            _nextMarksTime = Time.unscaledTime + MarksInterval;
            _marked.Clear();
            foreach (Vector2Int cell in _ordered) {
                if (_fog.IsExplored(_player.MyRace.Value, cell)) {
                    _marked.Add(cell);
                }
            }

            _marks.Show(_marked);
        }

        public float GetCleanliness(Room room) {
            return room.IsOutdoors ? 1f : 1f - Mathf.Clamp01(_amounts.GetValueOrDefault(room) / (room.Cells.Count * _config.FilthyAverage));
        }

        public int GetLevel(Vector2Int cell) => _chunks.TryGetValue(FilthChunk.GetNumber(cell), out FilthChunk chunk) ? chunk.GetLevel(cell) : 0;
        public Race GetOrder(Vector2Int cell) => _chunks.TryGetValue(FilthChunk.GetNumber(cell), out FilthChunk chunk) ? chunk.GetOrder(cell) : Race.None;

        public void Walk(FilthFeet feet, Vector2Int cell, FilthKind kind = FilthKind.Dirt, float untidiness = 1f) {
            if (feet.Cell == cell) {
                return;
            }

            feet.Cell = cell;
            if (_rooms.Get(cell).IsOutdoors) {
                feet.Dirt = Mathf.MoveTowards(feet.Dirt, GetDirtOutside(cell), 0.5f);
                return;
            }

            if (Random.value < feet.Dirt * _config.DropChance * untidiness) {
                Add(cell, 1, kind);
                feet.Dirt *= _config.LeftAfterDrop;
            } else if (kind == FilthKind.Prints && Random.value < _config.AnimalMess * untidiness) {
                Add(cell, 1, kind);
            }

            feet.Dirt *= _config.LeftAfterStep;
        }

        // В дождь и в тающий снег липнет больше, мёрзлая земля не пачкает вовсе
        private float GetDirtOutside(Vector2Int cell) {
            bool isFrozen = _weather.OutdoorTemperature < 0f;
            float bonus = isFrozen ? _weather.SnowCover * _config.SlushBonus - 0.5f : _weather.Wetness * _config.WetBonus + _weather.SnowCover * _config.SlushBonus;
            return (_paved.Contains(cell) ? _config.FromPavement : _config.FromSoil) * (1f + bonus);
        }

        public void AddLitter(IEnumerable<Vector2Int> cells) {
            foreach (Vector2Int cell in cells) {
                if (Random.value < LitterChance) {
                    Add(cell, Random.Range(1, FilthChunk.MaxLevel), FilthKind.Litter);
                }
            }
        }

        private void Add(Vector2Int cell, int amount, FilthKind kind) {
            Room room = _rooms.Get(cell);
            if (room.IsOutdoors || _config.EarthRooms.Contains(room.Plan.Type) || !room.Cells.Contains(cell) && !_doorways.Contains(cell)) {
                return;
            }

            int level = GetLevel(cell);
            FilthKind shown = level > 1 ? GetChunk(FilthChunk.GetNumber(cell)).GetKind(cell) : kind;
            Set(cell, Mathf.Min(level + amount, FilthChunk.MaxLevel), shown, GetOrder(cell));
        }

        public void Clean(Vector2Int cell) {
            int level = GetLevel(cell);
            if (level > 0) {
                Set(cell, level - 1, GetChunk(FilthChunk.GetNumber(cell)).GetKind(cell), GetOrder(cell));
            }
        }

        private void Set(Vector2Int cell, int level, FilthKind kind, Race order) {
            FilthChunk chunk = GetChunk(FilthChunk.GetNumber(cell));
            OnChanged(cell, chunk.Set(cell, level, kind, order));
            if (!chunk.IsChanged) {
                chunk.IsChanged = true;
                _changed.Add(chunk);
            }
        }

        private void OnChanged(Vector2Int cell, int difference) {
            if (difference != 0) {
                Room room = _rooms.Get(cell);
                _amounts[room] = _amounts.GetValueOrDefault(room) + difference;
            }

            _areMarksOutdated |= GetOrder(cell) != Race.None ? _ordered.Add(cell) : _ordered.Remove(cell);
        }

        private FilthChunk GetChunk(Vector2Int number) {
            if (!_chunks.TryGetValue(number, out FilthChunk chunk)) {
                _chunks[number] = chunk = new FilthChunk(number);
            }

            return chunk;
        }

        public void Order(RectInt area, bool isOrdered) {
            if (area.GetCells().Any(c => CanOrder(c, _player.MyRace.Value, isOrdered))) {
                _sharing.Ask(OrderKey, writer => {
                    writer.Write(area.min);
                    writer.Write(area.size);
                    writer.Write(isOrdered);
                });
            }
        }

        private void OnAsked(Race race, SharedReader reader) {
            Vector2Int min = reader.ReadCell(), size = Vector2Int.Min(reader.ReadCell(), Vector2Int.one * MaxOrderSide);
            bool isOrdered = reader.ReadBoolean();
            foreach (Vector2Int cell in new RectInt(min, size).GetCells()) {
                if (CanOrder(cell, race, isOrdered)) {
                    Set(cell, GetLevel(cell), GetChunk(FilthChunk.GetNumber(cell)).GetKind(cell), isOrdered ? race : Race.None);
                }
            }
        }

        // Чего не видно под туманом, того и не приказать. Отменить можно и чужое
        private bool CanOrder(Vector2Int cell, Race race, bool isOrdered) => GetLevel(cell) > 0 && GetOrder(cell) == Race.None == isOrdered && _fog.IsExplored(race, cell);

        public void ShowHint(RectInt? area) {
            if (area == null && _hintArea == null) {
                return;
            }

            _hintArea = area;
            _hinted.Clear();
            if (area is { } rect) {
                _hinted.UnionWith(rect.GetCells().Where(c => CanOrder(c, _player.MyRace.Value, true)));
            }

            _hint.Show(_hinted);
        }

        public void Dispose() => _update.Unregister(this);
    }
}
