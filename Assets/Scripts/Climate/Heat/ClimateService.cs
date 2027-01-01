using System;
using System.Collections.Generic;
using System.Linq;
using LevelGeneration;
using UnityEngine;

namespace Survival {
    // Воздух во всех комнатах района. Каждая тянется к равновесию со всем, что её касается, поэтому расчёт не разваливается
    // при любом шаге времени, а комнаты считаются порциями. Считает хост. Второй игрок получает воздух всех комнат и всё,
    // что их греет, а двери, занавески и батареи у него свои, поэтому и причины он раскладывает сам
    public class ClimateService : IClimateService, IUpdatable {
        // За сколько игровых часов обходятся все комнаты. Одна секунда на обычной скорости
        private const float CycleHours = 1f / 30f;
        private const int SettlingSteps = 250;
        private const float SettlingHours = 0.7f;

        // Воздух одной комнаты занимает три байта: комнат в районе тысячи
        private const float SharingInterval = 1f, TemperatureStep = 0.05f, HumidityStep = 0.5f, SourceStep = 0.05f;

        private readonly ClimateConfig _config;
        private readonly IWeatherService _weather;
        private readonly IRoomService _rooms;
        private readonly IGridService _grid;
        private readonly IInhabitantsService _settlers;
        private readonly ILightingService _lighting;
        private readonly IUpdateService _updateService;
        private readonly IPlayerService _player;

        private readonly Dictionary<Room, RoomClimate> _climates = new();
        private readonly List<RoomClimate> _all = new();
        private readonly List<ClimateLink> _doors = new();
        private readonly Dictionary<Vector2Int, ClimateLink> _openings = new();
        private readonly List<RoomClimate> _withSources = new();
        private readonly List<IClimateSource> _outdoorSources = new();
        private readonly ClimateReasons _reasons;

        private float _hours, _left;
        private int _next;
        private bool _areDoorsOutdated = true;

        public event Action Updated;

        public ClimateService(ClimateConfig config, IWeatherService weather, IRoomService rooms, IGridService grid, IInhabitantsService settlers,
            ILightingService lighting, IUpdateService updateService, DistrictUtilities utilities, IPlayerService player,
            ISharingService sharing) {
            _config = config;
            _weather = weather;
            _rooms = rooms;
            _grid = grid;
            _settlers = settlers;
            _lighting = lighting;
            _updateService = updateService;
            _player = player;
            _reasons = new ClimateReasons(this, config, weather);
            foreach (Room room in rooms.Rooms) {
                _climates[room] = new RoomClimate(room) { OwnHumidity = GetOwnHumidity(room) };
            }

            _all.AddRange(_climates.Values);
            AddLinks();
            if (utilities != null) {
                AddRadiators(utilities);
            }

            if (_player.IsHost) {
                Settle();
                _weather.Jumped += Settle;
            }

            sharing.Share("climate sources", WriteSources, ReadSources, SharingInterval);
            sharing.Share("climate", WriteAir, ReadAir, SharingInterval);
            _grid.OnObstaclesChanged += OnObstaclesChanged;
            _updateService.Register(this);
        }

        public float GetTemperature(Room room) => _climates.TryGetValue(room, out RoomClimate climate) ? climate.Temperature : _weather.OutdoorTemperature;
        public float GetHumidity(Room room) => _climates.TryGetValue(room, out RoomClimate climate) ? climate.Humidity : _weather.OutdoorHumidity;

        public float GetTemperature(Vector2Int cell) {
            Room room = _rooms.Get(cell);
            float near = 0f;
            foreach (IClimateSource source in GetSources(room)) {
                near += source.Heat * _config.NearHeat * GetNearness(source, cell);
            }

            return GetTemperature(room) + near;
        }

        public float GetHumidity(Vector2Int cell) {
            Room room = _rooms.Get(cell);
            float near = 0f;
            foreach (IClimateSource source in GetSources(room)) {
                near += source.Moisture * GetNearness(source, cell);
            }

            return Mathf.Clamp(GetHumidity(room) + near, 0f, 100f);
        }

        public float GetLight(Vector2Int cell) {
            Room room = _rooms.Get(cell);
            float light = Mathf.Max(_lighting.GetDaylight(cell) * _weather.Sunlight, _lighting.GetLampLight(cell) * _config.LampLight);
            foreach (IClimateSource source in GetSources(room)) {
                // Над лампой светло шире, чем тепло у печки
                light = Mathf.Max(light, source.Light * Mathf.Clamp01(1.5f - (source.Cell - cell).magnitude / _config.NearRadius));
            }

            return Mathf.Clamp01(light);
        }

        public float GetLight(Room room) {
            if (room.IsOutdoors) {
                return _weather.Sunlight;
            }

            float sum = 0f;
            foreach (Vector2Int cell in room.Cells) {
                sum += GetLight(cell);
            }

            return sum / room.Cells.Count;
        }

        public void GetReasons(Room room, List<ClimateReason> reasons) => _reasons.GetHeat(_climates.GetValueOrDefault(room), reasons);

        public void GetHumidityReasons(Room room, List<ClimateReason> reasons) => _reasons.GetMoisture(_climates.GetValueOrDefault(room), reasons);

        public void Invalidate(Vector2Int cell) {
            _areDoorsOutdated = true;
        }

        public void SetInsulation(Vector2Int cell, float insulation) {
            if (_openings.TryGetValue(cell, out ClimateLink link)) {
                link.Insulation = Mathf.Clamp01(insulation);
            }
        }

        public void Update() {
            if (!_player.IsHost) {
                UpdateDoors();
                return;
            }

            float passed = _weather.HoursPassed;
            _hours += passed;
            _left += passed;
            if (_next >= _all.Count && _left >= CycleHours) {
                StartCycle();
            }

            int last = _next + Mathf.Max(1, Mathf.CeilToInt(_all.Count * passed / CycleHours));
            for (; _next < Mathf.Min(last, _all.Count); _next++) {
                Step(_all[_next], _hours - _all[_next].Time);
            }
        }

        public void Dispose() {
            _grid.OnObstaclesChanged -= OnObstaclesChanged;
            _weather.Jumped -= Settle;
            _updateService.Unregister(this);
        }

        // Температура по ту сторону
        public float GetTemperatureBeyond(ClimateLink link, Room room) {
            Room beyond = link.Room == room ? link.Other : link.Room;
            return beyond == null ? _config.GroundTemperature : GetTemperature(beyond);
        }

        public float GetVaporBeyond(ClimateLink link, Room room) {
            Room beyond = link.Room == room ? link.Other : link.Room;
            return _climates.TryGetValue(beyond, out RoomClimate climate) ? climate.Vapor : AirVapor.GetVapor(_weather.OutdoorHumidity, _weather.OutdoorTemperature);
        }

        public float GetRadiatorTemperature() {
            return _config.RadiatorTarget + Mathf.Max(0f, _config.RadiatorTarget - _weather.OutdoorTemperature) * _config.RadiatorPerDegree;
        }

        // Летом город батареи не топит
        public bool IsWorking(Radiator radiator) => _weather.Season.Value != Season.Summer && radiator.IsWorking;

        // Одно место для расчёта и причин: какой была бы комната, если бы ничего вокруг не менялось
        public (float target, float speed) GetHeatBalance(RoomClimate climate) {
            float sum = 0f, conductance = 0f;
            foreach (ClimateLink link in climate.Links) {
                float heat = link.CurrentHeat;
                sum += heat * GetTemperatureBeyond(link, climate.Room);
                conductance += heat;
            }

            foreach (Radiator radiator in climate.Radiators) {
                if (IsWorking(radiator)) {
                    sum += _config.RadiatorPower * GetRadiatorTemperature();
                    conductance += _config.RadiatorPower;
                }
            }

            const float cellsPerHeat = 100f;
            foreach (IClimateSource source in climate.Sources) {
                sum += source.Heat * cellsPerHeat;
            }

            sum += climate.Robots * _config.RobotHeat * cellsPerHeat + GetSunHeat(climate);
            if (_weather.Weather.Value == WeatherType.ReversedSnow) {
                sum += _config.ReversedSnowHeat * conductance;
            }

            return conductance > 0f ? (sum / conductance, conductance / climate.Size) : (_config.GroundTemperature, 0.1f);
        }

        public float GetSunHeat(RoomClimate climate) => climate.WindowCells * _config.SunInWindow * _weather.Sunlight;

        public (float target, float speed) GetVaporBalance(RoomClimate climate) {
            float walls = _config.MoistureInWalls * climate.Size, sum = walls * AirVapor.GetVapor(climate.OwnHumidity, climate.Temperature), conductance = walls;
            foreach (ClimateLink link in climate.Links) {
                float moisture = link.CurrentMoisture;
                if (moisture > 0f) {
                    sum += moisture * GetVaporBeyond(link, climate.Room);
                    conductance += moisture;
                }
            }

            sum += GetMoisture(climate) * AirVapor.GetFull(climate.Temperature);
            return (Mathf.Max(0f, sum / conductance), conductance / climate.Size);
        }

        // Проценты влажности в час для комнаты в 100 клеток, помноженные на них
        private float GetMoisture(RoomClimate climate) {
            float moisture = climate.Plants * _config.PlantMoisture;
            foreach (IClimateSource source in climate.Sources) {
                moisture += source.Moisture;
            }

            foreach (Radiator radiator in climate.Radiators) {
                if (IsWorking(radiator)) {
                    moisture -= _config.RadiatorDrying;
                }
            }

            return moisture;
        }

        private void Step(RoomClimate climate, float hours) {
            climate.Time = _hours;
            (float temperature, float speed) = GetHeatBalance(climate);
            climate.Temperature = Mathf.Lerp(temperature, climate.Temperature, Mathf.Exp(-speed * hours));
            (float vapor, float vaporSpeed) = GetVaporBalance(climate);
            // Лишняя вода оседает на стенах
            climate.Vapor = Mathf.Min(Mathf.Lerp(vapor, climate.Vapor, Mathf.Exp(-vaporSpeed * hours)), AirVapor.GetFull(climate.Temperature));
        }

        private void StartCycle() {
            _next = 0;
            _left = 0f;
            FindSources();
            UpdateDoors();
            Updated?.Invoke();
        }

        // Время перемотали: комнаты сразу такие, будто погода стояла давно
        private void Settle() {
            _hours = 0f;
            UpdateDoors();
            foreach (RoomClimate climate in _all) {
                climate.Time = 0f;
                climate.Temperature = _weather.OutdoorTemperature;
                climate.Vapor = AirVapor.GetVapor(climate.OwnHumidity, climate.Temperature);
            }

            for (int i = 0; i < SettlingSteps; i++) {
                foreach (RoomClimate climate in _all) {
                    Step(climate, SettlingHours);
                }
            }
        }

        private void FindSources() {
            ForgetSources();
            foreach (IClimateSource source in ActiveObjects<IClimateSource>.All) {
                AddSource(source);
            }

            foreach (IInhabitant settler in _settlers.GetInhabitants()) {
                if (settler.IsDead || !_climates.TryGetValue(_rooms.Get(settler.PosOnGrid), out RoomClimate climate)) {
                    continue;
                }

                climate.Robots += settler.Race == Race.Robots ? 1 : 0;
                climate.Plants += settler.Race == Race.Plants ? 1 : 0;
                _withSources.Add(climate);
            }
        }

        private void ForgetSources() {
            foreach (RoomClimate climate in _withSources) {
                climate.Sources.Clear();
                climate.Robots = climate.Plants = 0;
            }

            _withSources.Clear();
            _outdoorSources.Clear();
        }

        private void AddSource(IClimateSource source) {
            if (_climates.TryGetValue(_rooms.Get(source.Cell), out RoomClimate climate)) {
                climate.Sources.Add(source);
                _withSources.Add(climate);
            } else {
                _outdoorSources.Add(source);
            }
        }

        private void WriteAir(SharedWriter writer) {
            foreach (RoomClimate climate in _all) {
                writer.Write((short)Mathf.RoundToInt(climate.Temperature / TemperatureStep));
                writer.Write((byte)Mathf.RoundToInt(climate.Humidity / HumidityStep));
            }
        }

        private void ReadAir(SharedReader reader) {
            foreach (RoomClimate climate in _all) {
                climate.Temperature = reader.ReadInt16() * TemperatureStep;
                climate.Vapor = AirVapor.GetVapor(reader.ReadByte() * HumidityStep, climate.Temperature);
            }

            Updated?.Invoke();
        }

        // Выключенный прибор ничего не меняет, и знать о нём незачем
        private void WriteSources(SharedWriter writer) {
            List<IClimateSource> sources = ActiveObjects<IClimateSource>.All.Where(s => s.Heat != 0f || s.Moisture != 0f || s.Light != 0f).ToList();
            writer.Write((short)sources.Count);
            foreach (IClimateSource source in sources) {
                writer.Write(source.Cell);
                writer.WriteRounded(source.Heat, SourceStep);
                writer.WriteRounded(source.Moisture, SourceStep);
                writer.WriteRounded(source.Light, SourceStep);
                writer.Write((source as INamedClimateSource)?.NameKey ?? string.Empty);
            }

            List<RoomClimate> inhabited = _all.Where(c => c.Robots + c.Plants > 0).ToList();
            writer.Write((short)inhabited.Count);
            foreach (RoomClimate climate in inhabited) {
                writer.Write((short)climate.Room.Id);
                writer.Write((byte)climate.Robots);
                writer.Write((byte)climate.Plants);
            }
        }

        private void ReadSources(SharedReader reader) {
            ForgetSources();
            for (int count = reader.ReadInt16(); count > 0; count--) {
                PointSource source = new() { Cell = reader.ReadCell(), Heat = reader.ReadRounded(SourceStep), Moisture = reader.ReadRounded(SourceStep), Light = reader.ReadRounded(SourceStep) };
                string nameKey = reader.ReadString();
                AddSource(nameKey.Length == 0 ? source : new NamedPointSource { Cell = source.Cell, Heat = source.Heat, Moisture = source.Moisture, Light = source.Light, NameKey = nameKey });
            }

            for (int count = reader.ReadInt16(); count > 0; count--) {
                // Номера комнат идут с единицы подряд
                RoomClimate climate = _climates[_rooms.Rooms[reader.ReadInt16() - 1]];
                climate.Robots = reader.ReadByte();
                climate.Plants = reader.ReadByte();
                _withSources.Add(climate);
            }
        }

        private void UpdateDoors() {
            if (!_areDoorsOutdated) {
                return;
            }

            _areDoorsOutdated = false;
            foreach (ClimateLink door in _doors) {
                door.IsClosed = false;
                foreach (Vector2Int cell in door.Cells) {
                    door.IsClosed |= _grid.IsOccupiedPos(cell.x, cell.y);
                }
            }
        }

        private void AddLinks() {
            foreach (ClimateLink link in ClimateLinksFinder.Find(_config, _rooms)) {
                foreach (Room room in new[] { link.Room, link.Other }.Where(r => r is { IsOutdoors: false }).Distinct()) {
                    _climates[room].Links.Add(link);
                    _climates[room].WindowCells += link.Kind == ClimateLinkKind.Window ? link.Cells.Count : 0;
                }

                foreach (Vector2Int cell in link.Cells) {
                    _openings[cell] = link;
                }

                if (link.Kind == ClimateLinkKind.Passage) {
                    _doors.Add(link);
                }
            }
        }

        private void AddRadiators(DistrictUtilities utilities) {
            foreach (PlacedHouse house in _rooms.Rooms.Select(r => r.House).Distinct()) {
                foreach (Radiator radiator in RadiatorsFinder.Find(house, utilities)) {
                    if (_climates.TryGetValue(_rooms.Get(radiator.Cell), out RoomClimate climate)) {
                        climate.Radiators.Add(radiator);
                    }
                }
            }
        }

        private float GetOwnHumidity(Room room) {
            return room.Storey < 0 ? _config.BasementHumidity : room.Type is RoomType.Bathroom or RoomType.Toilet or RoomType.Laundry ? _config.WetRoomHumidity : _config.RoomHumidity;
        }

        private IReadOnlyList<IClimateSource> GetSources(Room room) => _climates.TryGetValue(room, out RoomClimate climate) ? climate.Sources : _outdoorSources;

        private float GetNearness(IClimateSource source, Vector2Int cell) => Mathf.Clamp01(1f - (source.Cell - cell).magnitude / _config.NearRadius);

        private void OnObstaclesChanged() {
            _areDoorsOutdated = true;
        }
    }
}
